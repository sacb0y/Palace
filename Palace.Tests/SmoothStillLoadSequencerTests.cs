using System.Text.RegularExpressions;
using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

/// <summary>
/// Wimbly R10–R14 — sequencing + source-scan guards for CancelBuildOnly /
/// loadToken wiring (no discarded production seams).
/// </summary>
public sealed class SmoothStillLoadSequencerTests
{
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(2);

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

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Palace.csproj")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName
            ?? throw new DirectoryNotFoundException("Palace.csproj not found above the test output");
    }

    private static string SmoothStillSurfaceSource() =>
        File.ReadAllText(Path.Combine(RepoRoot(), "Controls", "SmoothStillSurface.xaml.cs"));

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
    public void CancelBuildOnlyAsync_Source_DoesNotCancelWorkingDecode()
    {
        var cs = SmoothStillSurfaceSource();
        var match = Regex.Match(
            cs,
            @"private Task CancelBuildOnlyAsync\(\)\s*\{(?<body>.*?)\n    \}",
            RegexOptions.Singleline);
        Assert.True(match.Success, "CancelBuildOnlyAsync method not found");
        var body = match.Groups["body"].Value;
        Assert.False(
            Regex.IsMatch(body, @"_workingDecode\s*\??\s*\.\s*Cancel\s*\("),
            "CancelBuildOnlyAsync must not call _workingDecode.Cancel()");
    }

    [Fact]
    public void DecodeFileSource_Source_PassesCtAndLoadToken()
    {
        var cs = SmoothStillSurfaceSource();
        Assert.Contains(
            "LoadGalleryPathCoreAsync(epoch, loadToken)",
            cs,
            StringComparison.Ordinal);
        Assert.Contains(
            "TryGetSizeAndOrientationAsync(path, ct)",
            cs,
            StringComparison.Ordinal);
        Assert.Contains(
            "DecodeFileStripAsync(\n                                workingDecode, path, ct)",
            cs,
            StringComparison.Ordinal);
        Assert.Contains(
            "DecodePathAsync(\n                    path,\n                    SmoothSourceLoad.LoaderForPath(path),\n                    ct)",
            cs,
            StringComparison.Ordinal);
        Assert.Contains(
            "SmoothStillLoadSequencer.RunAsync(",
            cs,
            StringComparison.Ordinal);
        Assert.DoesNotContain("SmoothStillFileDecode", cs, StringComparison.Ordinal);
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
