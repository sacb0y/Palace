using System.Text.RegularExpressions;
using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

/// <summary>
/// Wimbly R10–R14 + Doktor R14 follow-ups — sequencing, StartAsync, source-scans
/// (strip comments), Cancel allow-list, settled Commit writers. No test-only seams.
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

    private static string ReadRepoFile(params string[] parts) =>
        File.ReadAllText(Path.Combine(new[] { RepoRoot() }.Concat(parts).ToArray()));

    private static string StripCSharpComments(string source)
    {
        var noBlock = Regex.Replace(
            source,
            @"/\*.*?\*/",
            " ",
            RegexOptions.Singleline);
        return Regex.Replace(noBlock, @"//.*?$", " ", RegexOptions.Multiline);
    }

    private static string SmoothStillSurfaceSource() =>
        ReadRepoFile("Controls", "SmoothStillSurface.xaml.cs");

    private static string GalleryViewModelSource() =>
        ReadRepoFile("ViewModels", "GalleryViewModel.cs");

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
        using var cts2 = new CancellationTokenSource();
        SmoothStillLoadSequencer.StageResult? r2 = null;
        await SmoothStillGalleryLoad.StartAsync(
            cts1,
            load1,
            () => Task.CompletedTask,
            async ct =>
            {
                fake.SizeProbeHold.TrySetResult();
                r2 = await SmoothStillLoadSequencer.RunAsync(
                    loadEpoch: 2,
                    getBindEpoch: () => bindEpoch,
                    sizeProbeAsync: _ => Task.CompletedTask,
                    workingDecodeAsync: fake.WorkingAsync,
                    loadToken: ct);
            },
            cts2).WaitAsync(TestTimeout);

        var r1 = await load1.WaitAsync(TestTimeout);
        Assert.Equal(SmoothStillLoadSequencer.StageResult.Canceled, r1);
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

        using var nextCts = new CancellationTokenSource();
        await SmoothStillGalleryLoad.StartAsync(
            cts,
            load,
            () => Task.CompletedTask,
            _ => Task.CompletedTask,
            nextCts).WaitAsync(TestTimeout);
        var result = await load.WaitAsync(TestTimeout);
        Assert.Equal(SmoothStillLoadSequencer.StageResult.Canceled, result);
        Assert.Equal(0, fake.WorkingStarts);
    }

    [Fact]
    public async Task StartAsync_PriorThatIgnoresToken_DoesNotBlockNewLoad()
    {
        var hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var priorCts = new CancellationTokenSource();
        var prior = hold.Task;
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var loadCts = new CancellationTokenSource();
        var load = SmoothStillGalleryLoad.StartAsync(
            priorCts,
            prior,
            () => Task.CompletedTask,
            _ =>
            {
                started.TrySetResult();
                return Task.CompletedTask;
            },
            loadCts);

        await started.Task.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.True(priorCts.IsCancellationRequested);
        Assert.False(prior.IsCompleted);
        hold.TrySetResult();
        await load.WaitAsync(TimeSpan.FromSeconds(2));
    }

    [Fact]
    public async Task StartAsync_CoreReceivesLoadCtsToken_PriorCancelled_BuildBeforeCore()
    {
        var priorHold = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using var priorCts = new CancellationTokenSource();
        var priorTask = SmoothStillLoadSequencer.RunAsync(
            loadEpoch: 1,
            getBindEpoch: () => 1,
            sizeProbeAsync: ct => priorHold.Task.WaitAsync(ct),
            workingDecodeAsync: _ => Task.CompletedTask,
            loadToken: priorCts.Token);

        var order = 0;
        var cancelBuildOrder = 0;
        var coreOrder = 0;
        CancellationToken? seenCoreToken = null;
        using var loadCts = new CancellationTokenSource();
        var expectedToken = loadCts.Token;

        var load = SmoothStillGalleryLoad.StartAsync(
            priorLoadCts: priorCts,
            priorLoadTask: priorTask,
            cancelBuildOnlyAsync: () =>
            {
                cancelBuildOrder = Interlocked.Increment(ref order);
                return Task.CompletedTask;
            },
            loadGalleryPathCoreAsync: ct =>
            {
                seenCoreToken = ct;
                coreOrder = Interlocked.Increment(ref order);
                return Task.CompletedTask;
            },
            loadCts);

        await load.WaitAsync(TestTimeout);
        await priorTask.WaitAsync(TestTimeout);

        Assert.True(priorCts.IsCancellationRequested);
        Assert.Equal(expectedToken, seenCoreToken);
        Assert.Equal(1, cancelBuildOrder);
        Assert.Equal(2, coreOrder);
    }

    [Fact]
    public void CancelBuildOnlyAsync_Source_DoesNotCancelWorkingDecode()
    {
        var cs = StripCSharpComments(SmoothStillSurfaceSource());
        var match = Regex.Match(
            cs,
            @"private Task CancelBuildOnlyAsync\(\)\s*\{(?<body>.*?)\r?\n    \}",
            RegexOptions.Singleline);
        Assert.True(match.Success, "CancelBuildOnlyAsync method not found");
        var body = match.Groups["body"].Value;
        Assert.DoesNotMatch(
            @"_workingDecode\s*!?\s*\??\s*\.\s*Cancel\s*\(",
            body);
        // Alias / helper / Volatile.Read cancel would still name the field.
        Assert.DoesNotContain("_workingDecode", body, StringComparison.Ordinal);
    }

    [Fact]
    public void WorkingDecodeCancel_OnlyInAllowedMethods()
    {
        var allowed = new HashSet<string>(StringComparer.Ordinal)
        {
            "TearDownSession",
            "HandleNeedsRecreate",
            "CancelPriorLoadAndBuildAsync",
        };

        var cs = StripCSharpComments(SmoothStillSurfaceSource());
        var hits = Regex.Matches(
            cs,
            @"_workingDecode\s*!?\s*\??\s*\.\s*(Cancel|Dispose)\s*\(");
        Assert.True(hits.Count >= 1, "expected at least one Cancel/Dispose site");

        foreach (Match hit in hits)
        {
            var before = cs[..hit.Index];
            var method = Regex.Matches(
                    before,
                    @"(?:private|internal|public|protected)\s+(?:async\s+)?(?:void|Task(?:<[^>]+>)?)\s+(\w+)\s*\(")
                .Cast<Match>()
                .LastOrDefault();
            Assert.NotNull(method);
            var name = method!.Groups[1].Value;
            Assert.True(
                allowed.Contains(name),
                $"_workingDecode.Cancel/Dispose only allowed in TearDownSession / HandleNeedsRecreate / CancelPriorLoadAndBuildAsync; found in {name}");
        }

        // No Volatile.Read(_workingDecode) cancel alias outside the allow-list scan.
        Assert.DoesNotMatch(
            @"Volatile\.Read\s*\(\s*ref\s+_workingDecode\s*\)",
            cs);
    }

    [Fact]
    public void DecodeFileSource_Source_PassesCtAndLoadToken()
    {
        // Strip comments; whitespace-tolerant so CRLF checkout still matches.
        var cs = StripCSharpComments(SmoothStillSurfaceSource());
        Assert.Matches(
            @"LoadGalleryPathCoreAsync\(\s*epoch,\s*loadToken\s*\)",
            cs);
        Assert.Matches(
            @"DecodeFileSourceAsync\(\s*[^,]+,\s*[^,]+,\s*loadToken\s*\)",
            cs);
        Assert.Matches(
            @"TryGetSizeAndOrientationAsync\(\s*path,\s*ct\s*\)",
            cs);
        Assert.Matches(
            @"DecodeFileStripAsync\(\s*workingDecode,\s*path,\s*ct\s*\)",
            cs);
        Assert.Matches(
            @"DecodePathAsync\(\s*path,\s*SmoothSourceLoad\.LoaderForPath\(\s*path\s*\),\s*ct\s*\)",
            cs);
        Assert.Matches(
            @"SmoothStillLoadSequencer\.RunAsync\s*\([\s\S]*?,\s*loadToken\s*\)",
            cs);
        Assert.DoesNotContain("SmoothStillFileDecode", cs, StringComparison.Ordinal);
    }

    [Fact]
    public void GalleryViewModel_LoadCurrentAsync_UsesSettledCommitAndChromeApply()
    {
        var cs = StripCSharpComments(GalleryViewModelSource());
        Assert.True(
            Regex.Matches(cs, @"GalleryStillSettledApply\.Commit\s*\(").Count >= 2,
            "expected >=2 GalleryStillSettledApply.Commit call sites");
        Assert.Contains("GalleryStillChromeApply.ForEmpty()", cs, StringComparison.Ordinal);
        Assert.Contains("GalleryStillChromeApply.ForItem(", cs, StringComparison.Ordinal);

        // Product writers bump StillRevision only via Commit's bump lambda (two sites).
        Assert.Equal(2, Regex.Matches(cs, @"StillRevision\+\+").Count);

        // R11 regression: setSettled must assign StillChromeSettled (not a no-op).
        Assert.Equal(
            2,
            Regex.Matches(
                    cs,
                    @"GalleryStillSettledApply\.Commit\s*\(\s*settled\s*=>\s*StillChromeSettled\s*=\s*settled")
                .Count);
    }

    [Fact]
    public void TerminalSmoothFailures_RaiseNeedLegacyFallback()
    {
        var cs = StripCSharpComments(SmoothStillSurfaceSource());
        Assert.Contains(
            "RaiseNeedLegacyFallback(dataDir, SmoothArmPreview.LoadFailureReason.PoolPrep)",
            cs,
            StringComparison.Ordinal);
        Assert.Contains("RaiseNeedLegacyFallback(dataDir, reason)", cs, StringComparison.Ordinal);
        Assert.Contains(
            "RaiseNeedLegacyFallback(CatalogStore.DataDir(), SmoothArmPreview.LoadFailureReason.GpuUnavailable)",
            cs,
            StringComparison.Ordinal);
        Assert.Contains(
            "RaiseNeedLegacyFallback(dataDir, SmoothArmPreview.LoadFailureReason.HostStartExhausted)",
            cs,
            StringComparison.Ordinal);
        Assert.Contains("DecodeFailedNeedLegacy?.Invoke(this, EventArgs.Empty)", cs, StringComparison.Ordinal);

        // Defer Invoke so timer tick / decode callers are not torn mid-method.
        var raise = Regex.Match(
            cs,
            @"private void RaiseNeedLegacyFallback\([^)]*\)\s*\{(?<body>.*?)\r?\n    \}",
            RegexOptions.Singleline);
        Assert.True(raise.Success, "RaiseNeedLegacyFallback not found");
        var body = raise.Groups["body"].Value;
        Assert.Contains("TryEnqueue", body, StringComparison.Ordinal);
        Assert.Contains("_bindEpoch", body, StringComparison.Ordinal);

        // Dedup return and epoch arm store, both before the pill branch.
        Assert.Matches(
            @"if\s*\(\s*route\s*==\s*SmoothArmPreview\.LoadFailureRoute\.Dedup\s*\)\s*\{\s*return\s*;",
            body);
        Assert.Matches(
            @"_legacyFallbackEpoch\s*=\s*epoch\s*;",
            body);
        var dedupAt = body.IndexOf("LoadFailureRoute.Dedup", StringComparison.Ordinal);
        var armAt = body.IndexOf("_legacyFallbackEpoch = epoch", StringComparison.Ordinal);
        var pillAt = body.IndexOf("ShowPreviewLoadFailure", StringComparison.Ordinal);
        Assert.True(dedupAt >= 0 && armAt > dedupAt && pillAt > armAt,
            "Dedup return and epoch arm must precede the Retry pill branch");

        var showFail = Regex.Match(
            cs,
            @"private void ShowPreviewLoadFailure\(\)\s*\{(?<body>.*?)\r?\n    \}",
            RegexOptions.Singleline);
        Assert.True(showFail.Success, "ShowPreviewLoadFailure not found");
        Assert.Matches(
            @"if\s*\(\s*_previewFailed\s*&&\s*BrdSmoothLoadError is not null\s*&&\s*BrdSmoothLoadError\.Visibility\s*==\s*Visibility\.Visible\s*\)\s*\{\s*return\s*;",
            showFail.Groups["body"].Value);

        // Dropped enqueue: conditional reset only when arm still matches this epoch.
        Assert.Matches(
            @"if\s*\(\s*_legacyFallbackEpoch\s*==\s*epoch\s*\)\s*\{\s*_legacyFallbackEpoch\s*=\s*int\.MinValue\s*;",
            body);
        Assert.DoesNotContain("_legacyFallbackRaised", cs, StringComparison.Ordinal);

        // TearDownSession clears the arm.
        var tear = Regex.Match(
            cs,
            @"private void TearDownSession\(\)\s*\{(?<body>.*?)\r?\n    \}",
            RegexOptions.Singleline);
        Assert.True(tear.Success, "TearDownSession not found");
        Assert.Contains(
            "_legacyFallbackEpoch = int.MinValue",
            tear.Groups["body"].Value,
            StringComparison.Ordinal);

        // Tick _gpuUnavailable branch must re-raise (dead GPU after dropped page).
        Assert.Matches(
            @"if\s*\(\s*_gpuUnavailable\s*\)\s*\{[^}]*RaiseNeedLegacyFallback\(\s*CatalogStore\.DataDir\(\)\s*,\s*SmoothArmPreview\.LoadFailureReason\.GpuUnavailable\s*\)",
            cs);
    }

    [Fact]
    public void DoubleTap_UsesEventPointerDeviceType()
    {
        var cs = StripCSharpComments(SmoothStillSurfaceSource());
        var dbl = Regex.Match(
            cs,
            @"private void ScpSmooth_DoubleTapped\([^)]*\)\s*\{(?<body>.*?)\r?\n    \}",
            RegexOptions.Singleline);
        Assert.True(dbl.Success, "ScpSmooth_DoubleTapped not found");
        Assert.Contains(
            "TouchGestures.IsTouchOnly(e.PointerDeviceType == PointerDeviceType.Touch)",
            dbl.Groups["body"].Value,
            StringComparison.Ordinal);
        Assert.DoesNotContain("_lastPointerDevice", cs, StringComparison.Ordinal);
    }

    [Fact]
    public void TransitionD_SettingsRowGone_AndGalleryWiresLegacyFallback()
    {
        var settings = StripCSharpComments(ReadRepoFile("Pages", "SettingsPage.xaml"));
        Assert.DoesNotContain("CardSmoothPresenter", settings, StringComparison.Ordinal);
        Assert.DoesNotContain("TglSmoothPresenter", settings, StringComparison.Ordinal);
        Assert.DoesNotContain("ViewerSmoothPresenter", settings, StringComparison.Ordinal);

        var gallery = StripCSharpComments(ReadRepoFile("GalleryWindow.xaml.cs"));
        Assert.Contains(
            "SrfSmoothStill.DecodeFailedNeedLegacy += OnSmoothDecodeFailedNeedLegacy",
            gallery,
            StringComparison.Ordinal);
        Assert.Contains(
            "SrfSmoothStill.ReviewSwipeCommitted += OnWindowStillSwipe",
            gallery,
            StringComparison.Ordinal);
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
