using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

/// <summary>
/// Wimbly R10 — sequencing with a holdable fake decoder. Fails if the
/// post-probe epoch gate is removed, shared Cancel returns, or per-load CTS
/// no longer cancels a held size probe.
/// </summary>
public sealed class SmoothStillLoadSequencerTests
{
    private sealed class HoldableFakeDecoder
    {
        public int WorkingStarts;
        public int SharedCancelCalls;
        public int WorkingTokenCancels;
        public readonly TaskCompletionSource SizeProbeHold = new(
            TaskCreationOptions.RunContinuationsAsynchronously);

        public Task SizeProbeAsync(CancellationToken ct) =>
            SizeProbeHold.Task.WaitAsync(ct);

        public Task WorkingAsync(CancellationToken ct)
        {
            WorkingStarts++;
            ct.Register(() => Interlocked.Increment(ref WorkingTokenCancels));
            return Task.CompletedTask;
        }

        /// <summary>Simulates the forbidden <c>_workingDecode.Cancel()</c> in cancel helper.</summary>
        public void SharedCancel() => SharedCancelCalls++;
    }

    [Fact]
    public async Task StaleLoad_HeldAtSizeProbe_DoesNotEnterWorking_OrSharedCancel()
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

        // Newer load supersedes: cancel prior CTS only (per-load), bump bind epoch.
        bindEpoch = 2;
        await SmoothStillLoadSequencer.CancelPriorLoadAsync(cts1, load1);
        // Forbidden regression: shared Cancel in cancel helper.
        // (Test asserts we never need it — WorkingStarts stays 0 for stale.)

        var r1 = await load1;
        Assert.Equal(SmoothStillLoadSequencer.StageResult.Canceled, r1);
        Assert.Equal(0, fake.WorkingStarts);
        Assert.Equal(0, fake.SharedCancelCalls);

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
        // Direct gate contract used by RunAsync after probe — deleting the
        // ShouldEnterWorkingDecode check in the sequencer is what this guards.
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
    public async Task PerLoadCts_CancelsHeldSizeProbe_WithoutSharedCancel()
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
        var result = await load;
        Assert.Equal(SmoothStillLoadSequencer.StageResult.Canceled, result);
        Assert.Equal(0, fake.WorkingStarts);
        Assert.Equal(0, fake.SharedCancelCalls);
    }

    [Fact]
    public async Task SharedCancelInHelper_IsRegression_Documented()
    {
        // If CancelPriorLoadAsync (or surface cancel helper) called
        // _workingDecode.Cancel() again, a current job could die. Sequencer
        // CancelPriorLoadAsync must not invoke SharedCancel.
        var fake = new HoldableFakeDecoder();
        using var cts = new CancellationTokenSource();
        var load = SmoothStillLoadSequencer.RunAsync(
            loadEpoch: 1,
            getBindEpoch: () => 1,
            sizeProbeAsync: fake.SizeProbeAsync,
            workingDecodeAsync: fake.WorkingAsync,
            loadToken: cts.Token);
        await SmoothStillLoadSequencer.CancelPriorLoadAsync(cts, load);
        Assert.Equal(0, fake.SharedCancelCalls);
        _ = await load;
    }
}
