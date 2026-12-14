using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

public sealed class SmoothDecodeGateTests
{
    [Fact]
    public async Task Release_LetsTheNextWaiterEnter()
    {
        var gate = new SmoothDecodeGate();
        Assert.True(await gate.WaitAsync(CancellationToken.None));
        gate.Release();
        Assert.True(await gate.WaitAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(2)));
        gate.Release();
    }

    [Fact]
    public async Task Wait_HonorsCancellation_AndDoesNotHoldTheGate()
    {
        var gate = new SmoothDecodeGate();
        Assert.True(await gate.WaitAsync(CancellationToken.None));
        using var cts = new CancellationTokenSource();
        var waiting = gate.WaitAsync(cts.Token);
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
        gate.Release();
        Assert.True(await gate.WaitAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(2)));
        gate.Release();
    }

    [Fact]
    public void GateTimeout_OnlyWhenHolderIsCancelledAndOverdue()
    {
        Assert.Equal(
            TimeSpan.FromMilliseconds(SmoothArmingWatchdog.StallMs),
            SmoothDecodeGate.WaitTimeout);
        Assert.False(SmoothDecodeGate.HolderIsStale(
            held: true,
            holderCancelled: false,
            holderElapsedMs: 18_000));
        Assert.False(SmoothDecodeGate.HolderIsStale(
            held: true,
            holderCancelled: true,
            holderElapsedMs: SmoothArmingWatchdog.StallMs - 1));
        Assert.True(SmoothDecodeGate.HolderIsStale(
            held: true,
            holderCancelled: true,
            holderElapsedMs: SmoothArmingWatchdog.StallMs));
        Assert.False(SmoothDecodeGate.HolderIsStale(
            held: false,
            holderCancelled: true,
            holderElapsedMs: SmoothArmingWatchdog.StallMs));
    }

    [Fact]
    public async Task HealthyHolder_IsNotTimedOutWhileStillRunning()
    {
        var gate = new SmoothDecodeGate();
        using var holder = new CancellationTokenSource();
        Assert.True(await gate.WaitAsync(holder.Token));
        var waiting = gate.WaitAsync(CancellationToken.None);
        var finishedEarly = await Task.WhenAny(waiting, Task.Delay(400));
        Assert.NotSame(waiting, finishedEarly);
        gate.Release();
        Assert.True(await waiting.WaitAsync(TimeSpan.FromSeconds(2)));
        gate.Release();
    }

    [Fact]
    public void HungDecode_StopsSuppressingWatchdogAfterStall()
    {
        Assert.True(SmoothArmingWatchdog.DecodeSuppressesWatchdog(true, 1000));
        Assert.False(SmoothArmingWatchdog.DecodeSuppressesWatchdog(
            true,
            SmoothArmingWatchdog.StallMs));
        Assert.False(SmoothArmingWatchdog.DecodeSuppressesWatchdog(false, 0));
    }
}
