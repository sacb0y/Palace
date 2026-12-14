namespace Palace.Helpers;

/// <summary>
/// Serializes Working decodes. A waiter gives up only when the holder is
/// cancelled and has stayed overdue for the stall window, so a healthy long
/// decode does not send the next page to legacy. Wait observes cancellation.
/// </summary>
public sealed class SmoothDecodeGate
{
    public static readonly TimeSpan WaitTimeout = TimeSpan.FromMilliseconds(SmoothArmingWatchdog.StallMs);

    private readonly SemaphoreSlim _gate = new(1, 1);
    private CancellationToken _holderToken;
    private long _holderStarted;
    private volatile bool _held;

    public static bool HolderIsStale(bool held, bool holderCancelled, double holderElapsedMs) =>
        held && holderCancelled && holderElapsedMs >= SmoothArmingWatchdog.StallMs;

    public async Task<bool> WaitAsync(CancellationToken ct)
    {
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            if (await _gate.WaitAsync(TimeSpan.FromMilliseconds(200), ct).ConfigureAwait(false))
            {
                _holderToken = ct;
                _holderStarted = System.Diagnostics.Stopwatch.GetTimestamp();
                _held = true;
                return true;
            }

            var elapsedMs = (System.Diagnostics.Stopwatch.GetTimestamp() - _holderStarted) * 1000.0
                / System.Diagnostics.Stopwatch.Frequency;
            if (HolderIsStale(_held, _holderToken.IsCancellationRequested, elapsedMs))
            {
                return false;
            }
        }
    }

    public void Release()
    {
        _held = false;
        _gate.Release();
    }
}
