namespace Palace.Helpers;

/// <summary>
/// WinUI-free cancel-and-start for Smooth gallery Working loads (Wimbly R12–R14).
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
            // Cancel the prior load, but do not wait for it to unwind before the new one starts.
            priorLoadCts?.Cancel();
            var prior = priorLoadTask;
            _ = Task.Run(async () =>
            {
                try
                {
                    if (prior is not null)
                    {
                        await prior.ConfigureAwait(false);
                    }
                }
                catch
                {
                    // cancelled / faulted
                }

                priorLoadCts?.Dispose();
            });
            await cancelBuildOnlyAsync().ConfigureAwait(true);
            await loadGalleryPathCoreAsync(loadCts.Token).ConfigureAwait(true);
        }
    }

    /// <summary>
    /// Pyramid build cancel only. Must not call shared Working-decode Cancel
    /// (stale build-cancel would kill the current per-load job).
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
