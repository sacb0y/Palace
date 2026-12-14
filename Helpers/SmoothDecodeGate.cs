namespace Palace.Helpers;

/// <summary>
/// Serializes Working decodes. Wait is bounded and observes cancellation so a
/// hung decode cannot wedge every later still, and a canceled waiter does not
/// hold the gate.
/// </summary>
public sealed class SmoothDecodeGate
{
    public static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(10);

    private readonly SemaphoreSlim _gate = new(1, 1);

    public Task<bool> WaitAsync(CancellationToken ct) =>
        _gate.WaitAsync(WaitTimeout, ct);

    public void Release() => _gate.Release();
}
