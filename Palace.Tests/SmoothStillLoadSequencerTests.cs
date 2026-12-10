using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

/// <summary>
/// Wimbly R10–R13 — sequencing, cancel-build decoder object, Core→Decode
/// token path via <see cref="SmoothStillFileDecode"/>.
/// </summary>
public sealed class SmoothStillLoadSequencerTests
{
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(2);

    private sealed class HoldableFakeDecoder : ISmoothWorkingDecodeCancel
    {
        public int WorkingStarts;
        public int CancelCount;
        public readonly TaskCompletionSource SizeProbeHold = new(
            TaskCreationOptions.RunContinuationsAsynchronously);

        public Task SizeProbeAsync(CancellationToken ct) =>
            SizeProbeHold.Task.WaitAsync(ct);

        public Task WorkingAsync(CancellationToken ct)
        {
            WorkingStarts++;
            return Task.CompletedTask;
        }

        public void Cancel() => CancelCount++;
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

        await SmoothStillLoadSequencer.CancelPriorLoadAsync(cts, load, TestTimeout)
            .WaitAsync(TestTimeout);
        var result = await load.WaitAsync(TestTimeout);
        Assert.Equal(SmoothStillLoadSequencer.StageResult.Canceled, result);
        Assert.Equal(0, fake.WorkingStarts);
    }

    [Fact]
    public async Task CoreToDecodeFileSource_PassesLoadToken_IntoSizeProbeAndDecode()
    {
        // Production: StartAsync → LoadGalleryPathCoreAsync(ct) →
        // DecodeFileSourceAsync → SmoothStillFileDecode.RunStagesAsync(loadToken).
        var enteredCore = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var probeHold = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken? coreToken = null;
        CancellationToken? probeToken = null;
        CancellationToken? decodeToken = null;

        using var loadCts = new CancellationTokenSource();
        var expected = loadCts.Token;
        var load = SmoothStillGalleryLoad.StartAsync(
            priorLoadCts: null,
            priorLoadTask: null,
            cancelBuildOnlyAsync: () => Task.CompletedTask,
            loadGalleryPathCoreAsync: async ct =>
            {
                // LoadGalleryPathCoreAsync(epoch, loadToken) body:
                coreToken = ct;
                enteredCore.TrySetResult();
                var stage = await SmoothStillFileDecode.RunStagesAsync(
                    loadEpoch: 1,
                    getBindEpoch: () => 1,
                    sizeProbeAsync: async token =>
                    {
                        // TryGetSizeAndOrientationAsync(path, token)
                        probeToken = token;
                        await probeHold.Task.WaitAsync(token);
                    },
                    workingDecodeAsync: async token =>
                    {
                        // DecodeFileStripAsync / DecodePathAsync(..., token)
                        decodeToken = token;
                        await Task.CompletedTask;
                    },
                    loadToken: ct);
                Assert.Equal(SmoothStillLoadSequencer.StageResult.Canceled, stage);
            },
            loadCts);

        await enteredCore.Task.WaitAsync(TestTimeout);
        Assert.Equal(expected, coreToken);

        using var loadCts2 = new CancellationTokenSource();
        var load2 = SmoothStillGalleryLoad.StartAsync(
            priorLoadCts: loadCts,
            priorLoadTask: load,
            cancelBuildOnlyAsync: () => Task.CompletedTask,
            loadGalleryPathCoreAsync: _ => Task.CompletedTask,
            loadCts2);

        await load.WaitAsync(TestTimeout);
        await load2.WaitAsync(TestTimeout);
        Assert.Equal(expected, probeToken);
        Assert.Null(decodeToken); // canceled at probe — never entered working
    }

    [Fact]
    public async Task CancelBuildOnly_SameDecoder_CancelCountStaysZeroOnStart()
    {
        // Production CancelBuildOnlyAsync receives the same _workingDecode object.
        // Calling Cancel() there must fail this test.
        var decoder = new HoldableFakeDecoder();
        var priorHold = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using var priorCts = new CancellationTokenSource();
        var priorTask = SmoothStillLoadSequencer.RunAsync(
            loadEpoch: 1,
            getBindEpoch: () => 1,
            sizeProbeAsync: ct => priorHold.Task.WaitAsync(ct),
            workingDecodeAsync: decoder.WorkingAsync,
            loadToken: priorCts.Token);

        using var loadCts = new CancellationTokenSource();
        var started = SmoothStillGalleryLoad.StartAsync(
            priorLoadCts: priorCts,
            priorLoadTask: priorTask,
            cancelBuildOnlyAsync: () => SmoothStillGalleryLoad.CancelBuildOnlyAsync(
                workingDecode: decoder,
                cancelBuildCts: null,
                awaitBuildTask: null,
                onBuildCleared: null),
            loadGalleryPathCoreAsync: _ => Task.CompletedTask,
            loadCts);

        await started.WaitAsync(TestTimeout);
        await priorTask.WaitAsync(TestTimeout);
        Assert.Equal(0, decoder.CancelCount);
        Assert.Equal(0, decoder.WorkingStarts);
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
                bindEpoch = 2;
                return Task.CompletedTask;
            },
            loadToken: cts.Token);
        Assert.Equal(
            SmoothStillLoadSequencer.StageResult.StaleAfterDecode,
            await resultTask);
    }
}
