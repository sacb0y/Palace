namespace Palace.Helpers;

/// <summary>
/// WinUI-free cancel-and-start for Smooth gallery Working loads (Wimbly R12).
/// Per-load CTS owns cancel; CancelBuildOnly must not touch shared Working decode.
/// </summary>
public static class SmoothStillGalleryLoad
{
    /// <summary>Bound how long cancel awaits a prior load (size probe included).</summary>
    public static readonly TimeSpan PriorLoadAwaitTimeout = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Cancel prior load via its CTS, cancel pyramid build only, then run
    /// <paramref name="loadGalleryPathCoreAsync"/> with <paramref name="loadCts"/>.Token.
    /// <paramref name="sharedWorkingDecodeCancel"/> is injected so tests can count
    /// calls — this method must never invoke it (stale Cancel would kill current).
    /// </summary>
    public static Task StartAsync(
        CancellationTokenSource? priorLoadCts,
        Task? priorLoadTask,
        Func<Task> cancelBuildOnlyAsync,
        Func<CancellationToken, Task> loadGalleryPathCoreAsync,
        CancellationTokenSource loadCts,
        Action? sharedWorkingDecodeCancel)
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
            // Production passes _workingDecode.Cancel here for the seam; invoking
            // it would cancel the current per-load job. Tear-down calls Cancel.
            KeepSharedCancelUninvoked(sharedWorkingDecodeCancel);
            await loadGalleryPathCoreAsync(loadCts.Token).ConfigureAwait(true);
        }
    }

    /// <summary>
    /// Holds the injected shared-Cancel seam without calling it. A revert that
    /// invokes the action fails <c>Start_DoesNotCancelSharedWorkingDecode</c>.
    /// </summary>
    private static void KeepSharedCancelUninvoked(Action? sharedWorkingDecodeCancel)
    {
        // Intentionally empty — parameter must remain for the inject/count seam.
        _ = sharedWorkingDecodeCancel;
    }

    /// <summary>
    /// Pyramid build cancel only. Must not cancel shared Working decode.
    /// </summary>
    public static async Task CancelBuildOnlyAsync(
        Action? cancelBuildCts,
        Func<Task>? awaitBuildTask,
        Action? onBuildCleared)
    {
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
