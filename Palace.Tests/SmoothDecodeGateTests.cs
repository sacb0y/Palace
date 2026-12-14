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
    public async Task Wait_TimesOutWhenTheHolderNeverReleases()
    {
        Assert.Equal(TimeSpan.FromSeconds(10), SmoothDecodeGate.WaitTimeout);
        var gate = new SmoothDecodeGate();
        Assert.True(await gate.WaitAsync(CancellationToken.None));
        var started = DateTime.UtcNow;
        var entered = await gate.WaitAsync(CancellationToken.None);
        Assert.False(entered);
        Assert.True(DateTime.UtcNow - started >= TimeSpan.FromSeconds(9));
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
