using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

public sealed class ReviewRejectQueueTests
{
    [Fact]
    public async Task Enqueue_AdvancesSessionBeforeMoveFinishes()
    {
        var session = new ReviewSession(["a", "b"]);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var queue = new ReviewRejectQueue();
        queue.EnsurePump(async job =>
        {
            started.TrySetResult();
            await release.Task;
            session.TryAssignRejectBatch(job.AssetId, "batch-a");
            return new ReviewRejectQueue.MoveOutcome(true, "batch-a", "moved");
        });

        var dest = Path.Combine("shots", ReviewReject.FolderName);
        queue.Enqueue("a", Path.Combine("shots", "a.jpg"), dest, "shots", "proj", session);
        Assert.True(session.TryDecide(ReviewDecision.Reject));
        Assert.Equal("b", session.CurrentId);
        Assert.True(session.CanDecide);

        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(session.TryPeekUndo(out var pending));
        Assert.Null(pending.MoveBatchId);

        release.TrySetResult();
        await queue.DrainAsync();
        Assert.True(session.TryPeekUndo(out var done));
        Assert.Equal("batch-a", done.MoveBatchId);
    }

    [Fact]
    public async Task Pump_SerializesFifo()
    {
        var order = new List<string>();
        var firstHold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var queue = new ReviewRejectQueue();
        queue.EnsurePump(async job =>
        {
            order.Add("start-" + job.AssetId);
            if (job.AssetId == "a")
            {
                firstStarted.TrySetResult();
                await firstHold.Task;
            }

            order.Add("end-" + job.AssetId);
            return new ReviewRejectQueue.MoveOutcome(true, "batch-" + job.AssetId, "moved");
        });

        var dest = Path.Combine("shots", ReviewReject.FolderName);
        queue.Enqueue("a", Path.Combine("shots", "a.jpg"), dest, "shots");
        queue.Enqueue("b", Path.Combine("shots", "b.jpg"), dest, "shots");
        await firstStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(["start-a"], order);
        firstHold.TrySetResult();
        await queue.DrainAsync();
        Assert.Equal(["start-a", "end-a", "start-b", "end-b"], order);
    }

    [Fact]
    public async Task Undo_QueuedReject_CancelsWithoutRunning()
    {
        var ran = 0;
        var hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var queue = new ReviewRejectQueue();
        queue.EnsurePump(async job =>
        {
            Interlocked.Increment(ref ran);
            if (job.AssetId == "a")
            {
                started.TrySetResult();
                await hold.Task;
            }

            return new ReviewRejectQueue.MoveOutcome(true, "batch-" + job.AssetId, "moved");
        });

        var dest = Path.Combine("shots", ReviewReject.FolderName);
        queue.Enqueue("a", Path.Combine("shots", "a.jpg"), dest, "shots");
        queue.Enqueue("b", Path.Combine("shots", "b.jpg"), dest, "shots");
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        var prep = await queue.PrepareUndoAsync("b");
        Assert.Equal(ReviewRejectQueue.UndoPrepKind.CancelledQueued, prep.Kind);
        hold.TrySetResult();
        await queue.DrainAsync();
        Assert.Equal(1, ran);
        Assert.Null(queue.FindLatest("b"));
    }

    [Fact]
    public async Task Undo_InFlightReject_WaitsThenReturnsBatch()
    {
        var hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var queue = new ReviewRejectQueue();
        queue.EnsurePump(async job =>
        {
            started.TrySetResult();
            await hold.Task;
            return new ReviewRejectQueue.MoveOutcome(true, "batch-a", "moved");
        });

        var dest = Path.Combine("shots", ReviewReject.FolderName);
        queue.Enqueue("a", Path.Combine("shots", "a.jpg"), dest, "shots");
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        var undo = queue.PrepareUndoAsync("a");
        Assert.False(undo.IsCompleted);
        hold.TrySetResult();
        var prep = await undo;
        Assert.Equal(ReviewRejectQueue.UndoPrepKind.ReadyToUndoDisk, prep.Kind);
        Assert.Equal("batch-a", prep.MoveBatchId);
    }

    [Fact]
    public async Task Undo_CompletedReject_ReturnsBatchImmediately()
    {
        var queue = new ReviewRejectQueue();
        queue.EnsurePump(job =>
            Task.FromResult(new ReviewRejectQueue.MoveOutcome(true, "batch-a", "moved")));

        var dest = Path.Combine("shots", ReviewReject.FolderName);
        queue.Enqueue("a", Path.Combine("shots", "a.jpg"), dest, "shots");
        await queue.DrainAsync();
        var prep = await queue.PrepareUndoAsync("a");
        Assert.Equal(ReviewRejectQueue.UndoPrepKind.ReadyToUndoDisk, prep.Kind);
        Assert.Equal("batch-a", prep.MoveBatchId);
    }

    [Fact]
    public async Task Drain_WaitsForPendingMoves()
    {
        var hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finished = 0;
        var queue = new ReviewRejectQueue();
        queue.EnsurePump(async job =>
        {
            started.TrySetResult();
            await hold.Task;
            Interlocked.Increment(ref finished);
            return new ReviewRejectQueue.MoveOutcome(true, "batch-" + job.AssetId, "moved");
        });

        var dest = Path.Combine("shots", ReviewReject.FolderName);
        queue.Enqueue("a", Path.Combine("shots", "a.jpg"), dest, "shots");
        queue.Enqueue("b", Path.Combine("shots", "b.jpg"), dest, "shots");
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(queue.HasUnfinished);
        var drain = queue.DrainAsync();
        Assert.False(drain.IsCompleted);
        hold.TrySetResult();
        await drain;
        Assert.Equal(2, finished);
        Assert.False(queue.HasUnfinished);
    }

    [Fact]
    public async Task Failure_MarksJobFailed_UndoNeedsNoDisk()
    {
        var queue = new ReviewRejectQueue();
        queue.EnsurePump(_ =>
            Task.FromResult(new ReviewRejectQueue.MoveOutcome(false, null, "disk locked")));

        var dest = Path.Combine("shots", ReviewReject.FolderName);
        var job = queue.Enqueue("a", Path.Combine("shots", "a.jpg"), dest, "shots");
        await queue.DrainAsync();
        Assert.Equal(ReviewRejectQueue.JobState.Failed, job.State);
        Assert.Equal("disk locked", job.Message);

        var prep = await queue.PrepareUndoAsync("a");
        Assert.Equal(ReviewRejectQueue.UndoPrepKind.FailedNoDisk, prep.Kind);
        Assert.Null(prep.MoveBatchId);
    }
}
