namespace Palace.Helpers;

/// <summary>
/// WinUI-free Working-load sequencing for Smooth first-open / paging.
/// Per-load CTS covers size probe; epoch gate before working decode; prior
/// load is canceled via its CTS only — never a shared <c>Cancel()</c> that
/// can kill the current job (Wimbly R9/R10).
/// </summary>
public static class SmoothStillLoadSequencer
{
    public enum StageResult
    {
        Completed = 0,
        StaleAfterProbe = 1,
        Canceled = 2,
        Failed = 3,
    }

    /// <summary>
    /// Run one load: size probe → gate → working decode under <paramref name="loadToken"/>.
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
            await sizeProbeAsync(loadToken).ConfigureAwait(false);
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
            await workingDecodeAsync(loadToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return StageResult.Canceled;
        }

        if (!SmoothStillLoadGate.ShouldEnterWorkingDecode(loadEpoch, getBindEpoch()))
        {
            return StageResult.StaleAfterProbe;
        }

        return StageResult.Completed;
    }

    /// <summary>
    /// Cancel prior load CTS and await it (size probe included). Does <b>not</b>
    /// call a shared working-decode Cancel — that would kill the current job.
    /// </summary>
    public static async Task CancelPriorLoadAsync(
        CancellationTokenSource? priorCts,
        Task? priorTask)
    {
        priorCts?.Cancel();
        if (priorTask is not null && !priorTask.IsCompleted)
        {
            try
            {
                await priorTask.ConfigureAwait(false);
            }
            catch
            {
                // canceled / faulted
            }
        }
    }
}
