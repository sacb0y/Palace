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
            TimeSpan.FromMilliseconds(SmoothDecodeGate.DecodeStallMs),
            SmoothDecodeGate.WaitTimeout);
        Assert.Equal(60_000, SmoothDecodeGate.DecodeStallMs);
        Assert.False(SmoothDecodeGate.HolderIsStale(
            held: true,
            holderCancelled: false,
            cancelledElapsedMs: 18_000));
        Assert.False(SmoothDecodeGate.HolderIsStale(
            held: true,
            holderCancelled: true,
            cancelledElapsedMs: SmoothDecodeGate.DecodeStallMs - 1));
        Assert.True(SmoothDecodeGate.HolderIsStale(
            held: true,
            holderCancelled: true,
            cancelledElapsedMs: SmoothDecodeGate.DecodeStallMs));
        Assert.False(SmoothDecodeGate.HolderIsStale(
            held: false,
            holderCancelled: true,
            cancelledElapsedMs: SmoothDecodeGate.DecodeStallMs));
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
    public void HolderIsStale_HealthyHolderPastTwentySeconds_IsNotStale()
    {
        Assert.False(SmoothDecodeGate.HolderIsStale(
            held: true,
            holderCancelled: false,
            cancelledElapsedMs: 20_000));
        Assert.False(SmoothDecodeGate.HolderIsStale(
            held: true,
            holderCancelled: false,
            cancelledElapsedMs: 25_000));
    }

    [Fact]
    public async Task CancelledHolder_WithinDecodeStall_IsNotGivenUp()
    {
        var gate = new SmoothDecodeGate(decodeStallMs: 400);
        using var holder = new CancellationTokenSource();
        Assert.True(await gate.WaitAsync(holder.Token));
        holder.Cancel();
        var waiting = gate.WaitAsync(CancellationToken.None);
        var finishedEarly = await Task.WhenAny(waiting, Task.Delay(150));
        Assert.NotSame(waiting, finishedEarly);
        gate.Release();
        Assert.True(await waiting.WaitAsync(TimeSpan.FromSeconds(2)));
        gate.Release();
    }

    [Fact]
    public async Task CancelledHolder_PastDecodeStall_WaitReturnsFalse()
    {
        var gate = new SmoothDecodeGate(decodeStallMs: 250);
        using var holder = new CancellationTokenSource();
        Assert.True(await gate.WaitAsync(holder.Token));
        holder.Cancel();
        var entered = await gate.WaitAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(3));
        Assert.False(entered);
        gate.Release();
    }

    [Fact]
    public void HolderIsStale_UncancelledHolder_AtSixtyAndOneTwentySeconds_IsNotStale()
    {
        Assert.False(SmoothDecodeGate.HolderIsStale(
            held: true,
            holderCancelled: false,
            cancelledElapsedMs: 60_000));
        Assert.False(SmoothDecodeGate.HolderIsStale(
            held: true,
            holderCancelled: false,
            cancelledElapsedMs: 120_000));
    }

    [Fact]
    public async Task UncancelledHolder_IsNotGivenUpByWaitLoop()
    {
        var gate = new SmoothDecodeGate(decodeStallMs: 200);
        using var holder = new CancellationTokenSource();
        Assert.True(await gate.WaitAsync(holder.Token));
        var waiting = gate.WaitAsync(CancellationToken.None);
        var finishedEarly = await Task.WhenAny(waiting, Task.Delay(450));
        Assert.NotSame(waiting, finishedEarly);
        Assert.False(waiting.IsCompleted);
        gate.Release();
        Assert.True(await waiting.WaitAsync(TimeSpan.FromSeconds(2)));
        gate.Release();
    }

    [Fact]
    public async Task GiveUp_IsMeasuredFromCancel_NotFromAcquire()
    {
        var gate = new SmoothDecodeGate(decodeStallMs: 300);
        using var holder = new CancellationTokenSource();
        Assert.True(await gate.WaitAsync(holder.Token));
        await Task.Delay(400);
        holder.Cancel();
        var waiting = gate.WaitAsync(CancellationToken.None);
        var finishedEarly = await Task.WhenAny(waiting, Task.Delay(120));
        Assert.NotSame(waiting, finishedEarly);
        Assert.False(waiting.IsCompleted);
        gate.Release();
        Assert.True(await waiting.WaitAsync(TimeSpan.FromSeconds(2)));
        gate.Release();
    }

    [Fact]
    public async Task NewHolder_AfterStaleCancelledHolder_IsNotGivenUpImmediately()
    {
        var gate = new SmoothDecodeGate(decodeStallMs: 250);
        using var stale = new CancellationTokenSource();
        Assert.True(await gate.WaitAsync(stale.Token));
        stale.Cancel();
        Assert.False(await gate.WaitAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(3)));
        gate.Release();

        using var next = new CancellationTokenSource();
        Assert.True(await gate.WaitAsync(next.Token));
        next.Cancel();
        var waiting = gate.WaitAsync(CancellationToken.None);
        var finishedEarly = await Task.WhenAny(waiting, Task.Delay(80));
        Assert.NotSame(waiting, finishedEarly);
        Assert.False(waiting.IsCompleted);
        gate.Release();
        Assert.True(await waiting.WaitAsync(TimeSpan.FromSeconds(2)));
        gate.Release();
    }

    [Fact]
    public void HungDecode_StopsSuppressingWatchdogAfterStall()
    {
        Assert.True(SmoothArmingWatchdog.DecodeSuppressesWatchdog(true, 1000));
        Assert.True(SmoothArmingWatchdog.DecodeSuppressesWatchdog(true, 25_000));
        Assert.False(SmoothArmingWatchdog.DecodeSuppressesWatchdog(
            true,
            SmoothArmingWatchdog.DecodeStallMs));
        Assert.False(SmoothArmingWatchdog.DecodeSuppressesWatchdog(false, 0));
    }
}
