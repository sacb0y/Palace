using Microsoft.Data.Sqlite;
using Palace.Data;
using Palace.Helpers;
using Palace.Models;
using Palace.Services;
using Xunit;

namespace Palace.Tests;

/// <summary>
/// Review reject queue driving real <see cref="FileOpService"/> moves.
/// </summary>
public sealed class ReviewRejectQueueFileOpTests : IAsyncLifetime
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "palace-review-reject-q-" + Guid.NewGuid().ToString("N"));
    private PalaceDb _db = null!;
    private CatalogService _catalog = null!;
    private FileOpService _ops = null!;
    private string _projectId = "";
    private SourceFolder _root = null!;

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(_dir);
        _db = new PalaceDb(Path.Combine(_dir, "catalog", "palace.db"));
        _catalog = new CatalogService(_db);
        _projectId = (await _catalog.GetProjectsAsync())[0].Id;
        var path = Path.Combine(_dir, "A");
        Directory.CreateDirectory(path);
        _root = new SourceFolder { Id = PalaceDb.NewId(), Path = path, ProjectId = _projectId };
        await _catalog.UpsertSourceFolderAsync(_root);
        _ops = new FileOpService(_catalog, () => new Scope());
    }

    public Task DisposeAsync()
    {
        _db.Dispose();
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        return Task.CompletedTask;
    }

    private sealed class Scope : IDisposable
    {
        public void Dispose() { }
    }

    private async Task<Asset> AddAssetAsync(string name)
    {
        var path = Path.Combine(_root.Path, name);
        await File.WriteAllTextAsync(path, name);
        var asset = new Asset
        {
            Id = PalaceDb.NewId(),
            SourceFolderId = _root.Id,
            Path = path,
            FileName = name,
            Kind = AssetKind.Image,
            DateAdded = PalaceDb.NowIso()
        };
        await _catalog.UpsertAssetAsync(asset, "");
        return (await _catalog.GetAssetByIdAsync(asset.Id))!;
    }

    [Fact]
    public async Task FifoMoves_CreateRejectedOnce_ThenUndoLast()
    {
        var a = await AddAssetAsync("a.png");
        var b = await AddAssetAsync("b.png");
        var session = new ReviewSession([a.Id, b.Id]);
        var dest = ReviewReject.DestinationDir(a.Path)!;
        var parent = ReviewReject.ParentDir(a.Path)!;
        var creates = 0;

        var queue = new ReviewRejectQueue();
        queue.EnsurePump(async job =>
        {
            string? absorb = null;
            if (!Directory.Exists(job.DestDir))
            {
                var created = await _ops.CreateFolderAsync(job.ParentDir, ReviewReject.FolderName, job.ProjectId);
                if (!created.Ok)
                {
                    return new ReviewRejectQueue.MoveOutcome(false, null, created.Message);
                }

                absorb = created.Path;
                Interlocked.Increment(ref creates);
            }

            var assets = await _catalog.GetAssetsByIdsAsync([job.AssetId]);
            var moved = await _ops.MoveAssetsAsync(assets, job.DestDir, job.ProjectId, absorbCreatedFolder: absorb);
            if (moved.Ok && moved.Moves.Count > 0)
            {
                job.Session?.TryAssignRejectBatch(job.AssetId, moved.BatchId);
                return new ReviewRejectQueue.MoveOutcome(true, moved.BatchId, moved.Message);
            }

            return new ReviewRejectQueue.MoveOutcome(false, moved.BatchId, moved.Message);
        });

        Assert.True(session.TryDecide(ReviewDecision.Reject));
        queue.Enqueue(a.Id, a.Path, dest, parent, _projectId, session);
        Assert.Equal(b.Id, session.CurrentId);

        Assert.True(session.TryDecide(ReviewDecision.Reject));
        queue.Enqueue(b.Id, b.Path, dest, parent, _projectId, session);
        Assert.True(session.IsComplete);

        await queue.DrainAsync();
        Assert.Equal(1, creates);
        Assert.True(File.Exists(Path.Combine(dest, "a.png")));
        Assert.True(File.Exists(Path.Combine(dest, "b.png")));
        Assert.True(session.TryPeekUndo(out var last));
        Assert.Equal(b.Id, last.AssetId);
        Assert.False(string.IsNullOrWhiteSpace(last.MoveBatchId));

        var undoB = await _ops.UndoBatchAsync(_projectId, last.MoveBatchId!);
        Assert.True(undoB.Ok, undoB.Message);
        Assert.True(session.TryCommitUndo());
        Assert.Equal(b.Id, session.CurrentId);
        Assert.True(File.Exists(b.Path));
    }
}
