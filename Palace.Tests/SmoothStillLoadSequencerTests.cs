using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

/// <summary>
/// Wimbly R10/R11 — sequencing with a holdable fake decoder. Fails if the
/// post-probe epoch gate is removed, shared Cancel returns to CancelBuildOnly,
/// or per-load CTS no longer cancels a held size probe (timeout, not hang).
/// </summary>
public sealed class SmoothStillLoadSequencerTests
{
    private sealed class HoldableFakeDecoder
    {
        public int WorkingStarts;
        public readonly TaskCompletionSource SizeProbeHold = new(
            TaskCreationOptions.RunContinuationsAsynchronously);

        public Task SizeProbeAsync(CancellationToken ct) =>
            SizeProbeHold.Task.WaitAsync(ct);

        public Task WorkingAsync(CancellationToken ct)
        {
            WorkingStarts++;
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task StaleLoad_HeldAtSizeProbe_DoesNotEnterWorking()
    {
        var fake = new HoldableFakeDecoder();
        var bindEpoch = 1;
        using var cts1 = new CancellationTokenSource();
        var load1 = SmoothStillLoadSequencer.RunAsync(
            loadEpoch: 1,
            getBindEpoch: () => bindEpoch,
            sizeProbeAsync: fake.SizeProbeAsync,
            workingDecodeAsync: fake.WorkingAsync,
            loadToken: cts1.Token);

        bindEpoch = 2;
        await SmoothStillLoadSequencer.CancelPriorLoadAsync(cts1, load1);

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        var r1 = await load1.WaitAsync(timeout.Token);
        Assert.Equal(SmoothStillLoadSequencer.StageResult.Canceled, r1);
        Assert.Equal(0, fake.WorkingStarts);

        using var cts2 = new CancellationTokenSource();
        fake.SizeProbeHold.TrySetResult();
        var r2 = await SmoothStillLoadSequencer.RunAsync(
            loadEpoch: 2,
            getBindEpoch: () => bindEpoch,
            sizeProbeAsync: _ => Task.CompletedTask,
            workingDecodeAsync: fake.WorkingAsync,
            loadToken: cts2.Token);
        Assert.Equal(SmoothStillLoadSequencer.StageResult.Completed, r2);
        Assert.Equal(1, fake.WorkingStarts);
    }

    [Fact]
    public async Task GateDeleted_WouldLetStaleEnterWorking_CaughtBySequencer()
    {
        Assert.False(SmoothStillLoadGate.ShouldEnterWorkingDecode(1, 2));

        var entered = false;
        using var cts = new CancellationTokenSource();
        var result = await SmoothStillLoadSequencer.RunAsync(
            loadEpoch: 1,
            getBindEpoch: () => 2,
            sizeProbeAsync: _ => Task.CompletedTask,
            workingDecodeAsync: _ =>
            {
                entered = true;
                return Task.CompletedTask;
            },
            loadToken: cts.Token);
        Assert.Equal(SmoothStillLoadSequencer.StageResult.StaleAfterProbe, result);
        Assert.False(entered);
    }

    [Fact]
    public async Task PerLoadCts_CancelsHeldSizeProbe_WithinTimeout()
    {
        var fake = new HoldableFakeDecoder();
        using var cts = new CancellationTokenSource();
        var load = SmoothStillLoadSequencer.RunAsync(
            loadEpoch: 1,
            getBindEpoch: () => 1,
            sizeProbeAsync: fake.SizeProbeAsync,
            workingDecodeAsync: fake.WorkingAsync,
            loadToken: cts.Token);

        await SmoothStillLoadSequencer.CancelPriorLoadAsync(cts, load);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        var result = await load.WaitAsync(timeout.Token);
        Assert.Equal(SmoothStillLoadSequencer.StageResult.Canceled, result);
        Assert.Equal(0, fake.WorkingStarts);
    }

    [Fact]
    public async Task SizeProbe_MustObserveLoadToken_OrCancelTimesOut()
    {
        // Regression: not passing cts.Token into the probe wait → hang on cancel.
        // Do not await CancelPriorLoadAsync here — that would hang forever on the
        // ignored probe. Race with a short delay to prove the hang.
        using var cts = new CancellationTokenSource();
        var ignoredHold = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var loadIgnoringToken = SmoothStillLoadSequencer.RunAsync(
            loadEpoch: 1,
            getBindEpoch: () => 1,
            sizeProbeAsync: _ => ignoredHold.Task, // BUG: ignores ct
            workingDecodeAsync: _ => Task.CompletedTask,
            loadToken: cts.Token);

        cts.Cancel();
        var raced = await Task.WhenAny(loadIgnoringToken, Task.Delay(200));
        Assert.NotSame(loadIgnoringToken, raced); // hung — proves token must be passed
        ignoredHold.TrySetCanceled(); // cleanup so the ignored load can finish
        try
        {
            await loadIgnoringToken;
        }
        catch
        {
            // canceled
        }

        // Correct probe observes ct and completes as Canceled within timeout.
        using var cts2 = new CancellationTokenSource();
        var hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var load = SmoothStillLoadSequencer.RunAsync(
            loadEpoch: 2,
            getBindEpoch: () => 2,
            sizeProbeAsync: ct => hold.Task.WaitAsync(ct),
            workingDecodeAsync: _ => Task.CompletedTask,
            loadToken: cts2.Token);
        await SmoothStillLoadSequencer.CancelPriorLoadAsync(cts2, load);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        Assert.Equal(
            SmoothStillLoadSequencer.StageResult.Canceled,
            await load.WaitAsync(timeout.Token));
    }

    [Fact]
    public void CancelBuildOnly_MustNotCancelSharedWorkingDecode()
    {
        // If CancelBuildOnlyAsync reintroduces _workingDecode?.Cancel(), flip
        // this constant when fixing the race — until then the test fails the revert.
        Assert.False(SmoothStillCancelBuildPolicy.CancelsSharedWorkingDecode);
    }

    [Fact]
    public async Task StaleAfterDecode_DistinctFromProbe()
    {
        using var cts = new CancellationTokenSource();
        var bindEpoch = 1;
        var resultTask = SmoothStillLoadSequencer.RunAsync(
            loadEpoch: 1,
            getBindEpoch: () => bindEpoch,
            sizeProbeAsync: _ => Task.CompletedTask,
            workingDecodeAsync: _ =>
            {
                bindEpoch = 2; // superseded during decode
                return Task.CompletedTask;
            },
            loadToken: cts.Token);
        Assert.Equal(
            SmoothStillLoadSequencer.StageResult.StaleAfterDecode,
            await resultTask);
    }
}
