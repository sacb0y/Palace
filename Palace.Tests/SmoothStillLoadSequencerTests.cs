using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

/// <summary>
/// Wimbly R10–R12 — sequencing + cancel-and-start seam. Timeouts around
/// CancelPriorLoadAsync itself; production StartAsync wires cts.Token into
/// load core / size probe; shared Working Cancel must stay at zero on start.
/// </summary>
public sealed class SmoothStillLoadSequencerTests
{
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(2);

    private sealed class HoldableFakeDecoder
    {
        public int WorkingStarts;
        public int SharedCancels;
        public readonly TaskCompletionSource SizeProbeHold = new(
            TaskCreationOptions.RunContinuationsAsynchronously);

        public Task SizeProbeAsync(CancellationToken ct) =>
            SizeProbeHold.Task.WaitAsync(ct);

        public Task WorkingAsync(CancellationToken ct)
        {
            WorkingStarts++;
            return Task.CompletedTask;
        }

        public void Cancel() => SharedCancels++;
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
        await SmoothStillLoadSequencer.CancelPriorLoadAsync(cts1, load1, TestTimeout)
            .WaitAsync(TestTimeout);

        var r1 = await load1.WaitAsync(TestTimeout);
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

        // Timeout around CancelPriorLoadAsync itself — hung cancel fails here.
        await SmoothStillLoadSequencer.CancelPriorLoadAsync(cts, load, TestTimeout)
            .WaitAsync(TestTimeout);
        var result = await load.WaitAsync(TestTimeout);
        Assert.Equal(SmoothStillLoadSequencer.StageResult.Canceled, result);
        Assert.Equal(0, fake.WorkingStarts);
    }

    [Fact]
    public async Task Start_PassesLoadCtsToken_IntoCoreAndSizeProbe()
    {
        // Production wiring: StartAsync → loadGalleryPathCoreAsync(cts.Token) →
        // sequencer size probe observes that same token (not a test-only lambda).
        var enteredCore = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var probeHold = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken? coreToken = null;
        CancellationToken? probeToken = null;

        using var loadCts = new CancellationTokenSource();
        var expectedLoadToken = loadCts.Token;
        var load = SmoothStillGalleryLoad.StartAsync(
            priorLoadCts: null,
            priorLoadTask: null,
            cancelBuildOnlyAsync: () => Task.CompletedTask,
            loadGalleryPathCoreAsync: async ct =>
            {
                coreToken = ct;
                enteredCore.TrySetResult();
                var stage = await SmoothStillLoadSequencer.RunAsync(
                    loadEpoch: 1,
                    getBindEpoch: () => 1,
                    sizeProbeAsync: async token =>
                    {
                        probeToken = token;
                        await probeHold.Task.WaitAsync(token);
                    },
                    workingDecodeAsync: _ => Task.CompletedTask,
                    loadToken: ct);
                Assert.Equal(SmoothStillLoadSequencer.StageResult.Canceled, stage);
            },
            loadCts,
            sharedWorkingDecodeCancel: null);

        await enteredCore.Task.WaitAsync(TestTimeout);
        Assert.True(coreToken.HasValue);
        Assert.Equal(expectedLoadToken, coreToken.Value);

        // Second start cancels prior via production CancelPriorLoadAsync seam
        // (disposes prior CTS — compare against captured token, not loadCts.Token).
        using var loadCts2 = new CancellationTokenSource();
        var load2 = SmoothStillGalleryLoad.StartAsync(
            priorLoadCts: loadCts,
            priorLoadTask: load,
            cancelBuildOnlyAsync: () => Task.CompletedTask,
            loadGalleryPathCoreAsync: _ => Task.CompletedTask,
            loadCts2,
            sharedWorkingDecodeCancel: null);

        await load.WaitAsync(TestTimeout);
        await load2.WaitAsync(TestTimeout);
        Assert.True(probeToken.HasValue);
        Assert.Equal(expectedLoadToken, probeToken.Value);
    }

    [Fact]
    public async Task Start_DoesNotCancelSharedWorkingDecode()
    {
        var fake = new HoldableFakeDecoder();
        var priorHold = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using var priorCts = new CancellationTokenSource();
        var priorTask = SmoothStillLoadSequencer.RunAsync(
            loadEpoch: 1,
            getBindEpoch: () => 1,
            sizeProbeAsync: ct => priorHold.Task.WaitAsync(ct),
            workingDecodeAsync: fake.WorkingAsync,
            loadToken: priorCts.Token);

        using var loadCts = new CancellationTokenSource();
        var started = SmoothStillGalleryLoad.StartAsync(
            priorLoadCts: priorCts,
            priorLoadTask: priorTask,
            cancelBuildOnlyAsync: () => SmoothStillGalleryLoad.CancelBuildOnlyAsync(
                cancelBuildCts: null,
                awaitBuildTask: null,
                onBuildCleared: null),
            loadGalleryPathCoreAsync: _ => Task.CompletedTask,
            loadCts,
            sharedWorkingDecodeCancel: fake.Cancel);

        await started.WaitAsync(TestTimeout);
        await priorTask.WaitAsync(TestTimeout);
        Assert.Equal(0, fake.SharedCancels);
        Assert.Equal(0, fake.WorkingStarts);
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
