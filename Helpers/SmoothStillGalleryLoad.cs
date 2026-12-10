namespace Palace.Helpers;

/// <summary>
/// Shared Working-decode Cancel surface for CancelBuildOnly (must not call it).
/// </summary>
public interface ISmoothWorkingDecodeCancel
{
    void Cancel();
}

/// <summary>
/// WinUI-free cancel-and-start for Smooth gallery Working loads (Wimbly R12/R13).
/// Per-load CTS owns cancel; CancelBuildOnly must not touch shared Working decode.
/// </summary>
public static class SmoothStillGalleryLoad
{
    /// <summary>Bound how long cancel awaits a prior load (size probe included).</summary>
    public static readonly TimeSpan PriorLoadAwaitTimeout = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Cancel prior load via its CTS, cancel pyramid build only, then run
    /// <paramref name="loadGalleryPathCoreAsync"/> with <paramref name="loadCts"/>.Token.
    /// </summary>
    public static Task StartAsync(
        CancellationTokenSource? priorLoadCts,
        Task? priorLoadTask,
        Func<Task> cancelBuildOnlyAsync,
        Func<CancellationToken, Task> loadGalleryPathCoreAsync,
        CancellationTokenSource loadCts)
    {
        ArgumentNullException.ThrowIfNull(cancelBuildOnlyAsync);
        ArgumentNullException.ThrowIfNull(loadGalleryPathCoreAsync);
        ArgumentNullException.ThrowIfNull(loadCts);

        return RunAsync();

        async Task RunAsync()
        {
            await SmoothStillLoadSequencer.CancelPriorLoadAsync(
                    priorLoadCts,
                    priorLoadTask,
                    PriorLoadAwaitTimeout)
                .ConfigureAwait(true);
            priorLoadCts?.Dispose();
            await cancelBuildOnlyAsync().ConfigureAwait(true);
            await loadGalleryPathCoreAsync(loadCts.Token).ConfigureAwait(true);
        }
    }

    /// <summary>
    /// Pyramid build cancel only. <paramref name="workingDecode"/> is the same
    /// shared decoder the surface holds — must not call <c>Cancel()</c> here
    /// (stale build-cancel would kill the current per-load job).
    /// </summary>
    public static async Task CancelBuildOnlyAsync(
        ISmoothWorkingDecodeCancel? workingDecode,
        Action? cancelBuildCts,
        Func<Task>? awaitBuildTask,
        Action? onBuildCleared)
    {
        // workingDecode is intentionally in the signature so production and tests
        // share one object; do not Cancel it on this path.
        _ = workingDecode;
        cancelBuildCts?.Invoke();
        if (awaitBuildTask is not null)
        {
            try
            {
                await awaitBuildTask().ConfigureAwait(true);
            }
            catch
            {
                // cancelled / faulted
            }
        }

        onBuildCleared?.Invoke();
    }
}
