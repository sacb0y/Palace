namespace Palace.Helpers;

/// <summary>
/// WinUI-free Working-load sequencing for Smooth first-open / paging.
/// Per-load CTS covers size probe; epoch gate before working decode; prior
/// load is canceled via its CTS only — never a shared <c>Cancel()</c> that
/// can kill the current job (Wimbly R9–R12).
/// </summary>
public static class SmoothStillLoadSequencer
{
    public enum StageResult
    {
        Completed = 0,
        StaleAfterProbe = 1,
        Canceled = 2,
        Failed = 3,
        StaleAfterDecode = 4,
    }

    /// <summary>
    /// Run one load: size probe → gate → working decode under <paramref name="loadToken"/>.
    /// Callers on the UI dispatcher should not rely on thread hops — no
    /// <c>ConfigureAwait(false)</c> (R11).
    /// </summary>
    public static async Task<StageResult> RunAsync(
        int loadEpoch,
        Func<int> getBindEpoch,
        Func<CancellationToken, Task> sizeProbeAsync,
        Func<CancellationToken, Task> workingDecodeAsync,
        CancellationToken loadToken)
    {
        ArgumentNullException.ThrowIfNull(getBindEpoch);
        ArgumentNullException.ThrowIfNull(sizeProbeAsync);
        ArgumentNullException.ThrowIfNull(workingDecodeAsync);

        try
        {
            await sizeProbeAsync(loadToken);
        }
        catch (OperationCanceledException)
        {
            return StageResult.Canceled;
        }

        if (!SmoothStillLoadGate.ShouldEnterWorkingDecode(loadEpoch, getBindEpoch())
            || loadToken.IsCancellationRequested)
        {
            return StageResult.StaleAfterProbe;
        }

        try
        {
            await workingDecodeAsync(loadToken);
        }
        catch (OperationCanceledException)
        {
            return StageResult.Canceled;
        }

        if (!SmoothStillLoadGate.ShouldEnterWorkingDecode(loadEpoch, getBindEpoch()))
        {
            return StageResult.StaleAfterDecode;
        }

        return StageResult.Completed;
    }

    /// <summary>
    /// Cancel prior load CTS and await it (size probe included). Does <b>not</b>
    /// call a shared working-decode Cancel. When <paramref name="awaitTimeout"/>
    /// is positive, a hung prior (probe ignoring token) cannot block forever.
    /// </summary>
    public static async Task CancelPriorLoadAsync(
        CancellationTokenSource? priorCts,
        Task? priorTask,
        TimeSpan awaitTimeout = default)
    {
        priorCts?.Cancel();
        if (priorTask is not null && !priorTask.IsCompleted)
        {
            try
            {
                if (awaitTimeout > TimeSpan.Zero)
                {
                    await priorTask.WaitAsync(awaitTimeout);
                }
                else
                {
                    await priorTask;
                }
            }
            catch
            {
                // canceled / faulted / timed out
            }
        }
    }
}
