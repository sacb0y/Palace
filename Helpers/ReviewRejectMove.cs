using Palace.Models;
using Palace.Services;

namespace Palace.Helpers;

/// <summary>
/// Disk/catalog side of one Review Reject: create sibling <c>_rejected</c> if
/// needed, then move the asset. WinUI-free so Palace.Tests drives the same path
/// as <c>LibraryViewModel.ExecuteReviewRejectMoveAsync</c>.
/// </summary>
public static class ReviewRejectMove
{
    public readonly record struct Result(
        bool Ok,
        string? BatchId,
        string Message,
        IReadOnlyList<FileOpMove> Moves,
        string? DestinationDir,
        bool CreatedFolder);

    public static async Task<Result> ExecuteAsync(
        FileOpService fileOps,
        CatalogService catalog,
        string assetId,
        string destDir,
        string parentDir,
        string projectId)
    {
        string? absorb = null;
        var createdFolder = false;
        if (!Directory.Exists(destDir))
        {
            var created = await fileOps.CreateFolderAsync(
                parentDir,
                ReviewReject.FolderName,
                projectId);
            if (!created.Ok || string.IsNullOrWhiteSpace(created.Path))
            {
                if (!Directory.Exists(destDir))
                {
                    return new Result(false, null, created.Message, [], destDir, false);
                }
            }
            else
            {
                absorb = created.Path;
                createdFolder = true;
            }
        }

        FileOpResult moved;
        try
        {
            var assets = await catalog.GetAssetsByIdsAsync([assetId]);
            moved = await fileOps.MoveAssetsAsync(
                assets,
                destDir,
                projectId,
                absorbCreatedFolder: absorb);
        }
        catch (Exception ex)
        {
            return new Result(false, null, ex.Message, [], destDir, createdFolder);
        }

        var ok = moved.Ok && moved.Moves.Count > 0 && !string.IsNullOrWhiteSpace(moved.BatchId);
        return new Result(ok, moved.BatchId, moved.Message, moved.Moves, moved.Path ?? destDir, createdFolder);
    }
}
