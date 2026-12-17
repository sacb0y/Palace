namespace Palace.Helpers;

/// <summary>
/// Serializes Working decodes. A waiter gives up only when the holder has
/// been cancelled and has stayed overdue for the decode-stall window.
/// Give-up is measured from cancellation, not from when the gate was acquired.
/// </summary>
public sealed class SmoothDecodeGate
{
    public const int DecodeStallMs = 60_000;

    public static readonly TimeSpan WaitTimeout = TimeSpan.FromMilliseconds(DecodeStallMs);

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly int _decodeStallMs;
    private CancellationToken _holderToken;
    private long _holderCancelledAt;
    private bool _holderCancelSeen;
    private volatile bool _held;

    public SmoothDecodeGate()
        : this(DecodeStallMs)
    {
    }

    public SmoothDecodeGate(int decodeStallMs)
    {
        _decodeStallMs = decodeStallMs > 0 ? decodeStallMs : DecodeStallMs;
    }

    public static bool HolderIsStale(
        bool held,
        bool holderCancelled,
        double cancelledElapsedMs,
        int decodeStallMs = DecodeStallMs) =>
        held && holderCancelled && cancelledElapsedMs >= decodeStallMs;

    public async Task<bool> WaitAsync(CancellationToken ct)
    {
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            if (await _gate.WaitAsync(TimeSpan.FromMilliseconds(50), ct).ConfigureAwait(false))
            {
                _holderToken = ct;
                _holderCancelSeen = false;
                _holderCancelledAt = 0;
                _held = true;
                return true;
            }

            if (_held && _holderToken.IsCancellationRequested)
            {
                if (!_holderCancelSeen)
                {
                    _holderCancelSeen = true;
                    _holderCancelledAt = System.Diagnostics.Stopwatch.GetTimestamp();
                }

                var cancelledMs = (System.Diagnostics.Stopwatch.GetTimestamp() - _holderCancelledAt) * 1000.0
                    / System.Diagnostics.Stopwatch.Frequency;
                if (HolderIsStale(_held, true, cancelledMs, _decodeStallMs))
                {
                    return false;
                }
            }
        }
    }

    public void Release()
    {
        _held = false;
        _holderCancelSeen = false;
        _gate.Release();
    }
}
