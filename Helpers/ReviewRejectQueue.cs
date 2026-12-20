namespace Palace.Helpers;

/// <summary>
/// Serialized FIFO queue for Review Reject disk moves. The session advances as
/// soon as a job is enqueued; the pump runs one move at a time so concurrent
/// rejects never race on <c>_rejected</c> creation or catalog/file ops.
/// WinUI-free for Palace.Tests.
/// </summary>
public sealed class ReviewRejectQueue
{
    public enum JobState
    {
        Queued = 0,
        Running = 1,
        Succeeded = 2,
        Failed = 3,
        Cancelled = 4
    }

    public readonly record struct MoveOutcome(bool Ok, string? BatchId, string Message);

    public sealed class Job
    {
        internal Job(
            long sequence,
            string assetId,
            string path,
            string destDir,
            string parentDir,
            string projectId,
            ReviewSession? session)
        {
            Sequence = sequence;
            AssetId = assetId;
            Path = path;
            DestDir = destDir;
            ParentDir = parentDir;
            ProjectId = projectId;
            Session = session;
            Done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        public long Sequence { get; }

        public string AssetId { get; }

        public string Path { get; }

        public string DestDir { get; }

        public string ParentDir { get; }

        public string ProjectId { get; }

        public ReviewSession? Session { get; }

        public JobState State { get; internal set; } = JobState.Queued;

        public string? MoveBatchId { get; internal set; }

        public string? Message { get; internal set; }

        internal TaskCompletionSource Done { get; }

        public Task Completion => Done.Task;
    }

    public enum UndoPrepKind
    {
        NotFound = 0,
        CancelledQueued = 1,
        ReadyToUndoDisk = 2,
        FailedNoDisk = 3
    }

    public readonly record struct UndoPrep(UndoPrepKind Kind, string? MoveBatchId, string? Message);

    private readonly object _gate = new();
    private readonly List<Job> _jobs = [];
    private readonly Queue<Job> _pending = new();
    private Func<Job, Task<MoveOutcome>>? _execute;
    private long _sequence;
    private bool _pumpRunning;

    public bool HasUnfinished
    {
        get
        {
            lock (_gate)
            {
                return _jobs.Exists(j => j.State is JobState.Queued or JobState.Running);
            }
        }
    }

    public Job Enqueue(
        string assetId,
        string path,
        string destDir,
        string parentDir,
        string projectId = "",
        ReviewSession? session = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(assetId);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentException.ThrowIfNullOrWhiteSpace(destDir);
        ArgumentException.ThrowIfNullOrWhiteSpace(parentDir);

        Job job;
        lock (_gate)
        {
            job = new Job(++_sequence, assetId, path, destDir, parentDir, projectId, session);
            _jobs.Add(job);
            _pending.Enqueue(job);
        }

        KickPump();
        return job;
    }

    /// <summary>
    /// Bind the move executor and start the pump if needed. Safe to call more
    /// than once; later calls replace the executor for jobs that have not started.
    /// </summary>
    public void EnsurePump(Func<Job, Task<MoveOutcome>> execute)
    {
        ArgumentNullException.ThrowIfNull(execute);
        lock (_gate)
        {
            _execute = execute;
        }

        KickPump();
    }

    public Job? FindLatest(string assetId)
    {
        if (string.IsNullOrWhiteSpace(assetId))
        {
            return null;
        }

        lock (_gate)
        {
            for (var i = _jobs.Count - 1; i >= 0; i--)
            {
                var job = _jobs[i];
                if (string.Equals(job.AssetId, assetId, StringComparison.Ordinal)
                    && job.State != JobState.Cancelled)
                {
                    return job;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Cancel a reject that has not started. Returns false when the job is
    /// already running, finished, or missing.
    /// </summary>
    public bool TryCancelIfQueued(string assetId)
    {
        lock (_gate)
        {
            var job = FindLatestUnlocked(assetId);
            if (job is null || job.State != JobState.Queued)
            {
                return false;
            }

            job.State = JobState.Cancelled;
            job.Message = "Cancelled before the reject move started.";
            job.Done.TrySetResult();
            return true;
        }
    }

    public Task DrainAsync()
    {
        Task[] waits;
        lock (_gate)
        {
            waits = _jobs
                .Where(j => j.State is JobState.Queued or JobState.Running)
                .Select(j => j.Completion)
                .ToArray();
        }

        return waits.Length == 0 ? Task.CompletedTask : Task.WhenAll(waits);
    }

    /// <summary>
    /// Prepare Undo of a Reject: cancel if still queued, otherwise wait until
    /// that job finishes so LIFO journal order is preserved.
    /// </summary>
    public async Task<UndoPrep> PrepareUndoAsync(string assetId)
    {
        if (TryCancelIfQueued(assetId))
        {
            return new UndoPrep(UndoPrepKind.CancelledQueued, null, null);
        }

        var job = FindLatest(assetId);
        if (job is null)
        {
            return new UndoPrep(UndoPrepKind.NotFound, null, "Can't undo this reject — missing move journal.");
        }

        if (job.State is JobState.Queued or JobState.Running)
        {
            await job.Completion.ConfigureAwait(false);
        }

        return job.State switch
        {
            JobState.Succeeded when !string.IsNullOrWhiteSpace(job.MoveBatchId) =>
                new UndoPrep(UndoPrepKind.ReadyToUndoDisk, job.MoveBatchId, null),
            JobState.Succeeded =>
                new UndoPrep(UndoPrepKind.FailedNoDisk, job.MoveBatchId, job.Message),
            JobState.Failed =>
                new UndoPrep(UndoPrepKind.FailedNoDisk, job.MoveBatchId, job.Message),
            JobState.Cancelled =>
                new UndoPrep(UndoPrepKind.CancelledQueued, null, null),
            _ => new UndoPrep(UndoPrepKind.NotFound, null, "Can't undo this reject — missing move journal.")
        };
    }

    private Job? FindLatestUnlocked(string assetId)
    {
        for (var i = _jobs.Count - 1; i >= 0; i--)
        {
            var job = _jobs[i];
            if (string.Equals(job.AssetId, assetId, StringComparison.Ordinal)
                && job.State != JobState.Cancelled)
            {
                return job;
            }
        }

        return null;
    }

    private void KickPump()
    {
        lock (_gate)
        {
            if (_pumpRunning || _execute is null)
            {
                return;
            }

            _pumpRunning = true;
        }

        _ = PumpAsync();
    }

    private async Task PumpAsync()
    {
        try
        {
            while (true)
            {
                Job? job;
                Func<Job, Task<MoveOutcome>>? execute;
                lock (_gate)
                {
                    execute = _execute;
                    job = null;
                    while (_pending.Count > 0)
                    {
                        var next = _pending.Dequeue();
                        if (next.State == JobState.Cancelled)
                        {
                            continue;
                        }

                        job = next;
                        job.State = JobState.Running;
                        break;
                    }

                    if (job is null || execute is null)
                    {
                        _pumpRunning = false;
                        return;
                    }
                }

                MoveOutcome outcome;
                try
                {
                    outcome = await execute(job).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    outcome = new MoveOutcome(false, null, ex.Message);
                }

                lock (_gate)
                {
                    if (job.State == JobState.Cancelled)
                    {
                        job.Done.TrySetResult();
                        continue;
                    }

                    job.MoveBatchId = outcome.BatchId;
                    job.Message = outcome.Message;
                    job.State = outcome.Ok && !string.IsNullOrWhiteSpace(outcome.BatchId)
                        ? JobState.Succeeded
                        : JobState.Failed;
                    job.Done.TrySetResult();
                }
            }
        }
        catch
        {
            lock (_gate)
            {
                _pumpRunning = false;
            }

            throw;
        }
    }
}
