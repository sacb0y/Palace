using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

public sealed class SmoothArmPreviewTests
{
    [Fact]
    public void PreviewTransform_MapsFullResZoomIntoPreviewTexels()
    {
        // 3072×2048 full-res, 384×256 preview → 8× texel cover. zoom 2.4 (240%).
        var (sx, sy, tx, ty) = SmoothArmPreview.PreviewTransform(
            zoom: 2.4f,
            tx: 120f,
            ty: 40f,
            dpiScaleX: 1f,
            dpiScaleY: 1f,
            fullResWidth: 3072,
            fullResHeight: 2048,
            previewWidth: 384,
            previewHeight: 256);

        Assert.Equal(2.4f * 8f, sx, 3);
        Assert.Equal(2.4f * 8f, sy, 3);
        Assert.Equal(120f, tx, 3);
        Assert.Equal(40f, ty, 3);
    }

    [Fact]
    public void PreviewTransform_DpiDividesDevicePanIntoDips()
    {
        var (_, _, tx, ty) = SmoothArmPreview.PreviewTransform(
            zoom: 1f,
            tx: 150f,
            ty: 75f,
            dpiScaleX: 1.5f,
            dpiScaleY: 1.5f,
            fullResWidth: 1000,
            fullResHeight: 800,
            previewWidth: 250,
            previewHeight: 200);

        Assert.Equal(100f, tx, 3);
        Assert.Equal(50f, ty, 3);
    }

    [Fact]
    public void Indicator_WaitsShowDelay_AndHonorsMinVisible()
    {
        Assert.False(SmoothArmPreview.ShouldRevealIndicator(399, smoothReady: false, failed: false));
        Assert.True(SmoothArmPreview.ShouldRevealIndicator(400, smoothReady: false, failed: false));
        Assert.False(SmoothArmPreview.ShouldRevealIndicator(800, smoothReady: true, failed: false));
        Assert.False(SmoothArmPreview.ShouldRevealIndicator(800, smoothReady: false, failed: true));

        Assert.False(SmoothArmPreview.MayStartCrossfade(indicatorShown: true, indicatorShownForMs: 50, smoothReady: true));
        Assert.True(SmoothArmPreview.MayStartCrossfade(indicatorShown: true, indicatorShownForMs: 400, smoothReady: true));
        Assert.True(SmoothArmPreview.MayStartCrossfade(indicatorShown: false, indicatorShownForMs: 0, smoothReady: true));
        Assert.False(SmoothArmPreview.MayStartCrossfade(indicatorShown: false, indicatorShownForMs: 0, smoothReady: false));
    }

    [Fact]
    public void Crossfade_IsInstantCutBudgetWhenAnimationsOff()
    {
        Assert.Equal(220, SmoothArmPreview.CrossfadeDurationMs(animationsEnabled: true));
        Assert.Equal(80, SmoothArmPreview.CrossfadeDurationMs(animationsEnabled: false));
    }

    [Fact]
    public void ToolbarPercent_OnlyWhilePreviewAndNotFit()
    {
        Assert.False(SmoothArmPreview.ShowToolbarZoomPercent(previewInteractive: true, zoom: 0.14f, fitZoom: 0.14f));
        Assert.True(SmoothArmPreview.ShowToolbarZoomPercent(previewInteractive: true, zoom: 2.4f, fitZoom: 0.14f));
        Assert.False(SmoothArmPreview.ShowToolbarZoomPercent(previewInteractive: false, zoom: 2.4f, fitZoom: 0.14f));
        Assert.Equal("240%", SmoothArmPreview.ToolbarZoomPercent(2.4f));
    }

    [Fact]
    public void Swap_KeepsPreviewViewWhenEstablished()
    {
        Assert.False(SmoothArmPreview.ShouldReapplyOpeningScale(previewViewEstablished: true));
        Assert.True(SmoothArmPreview.ShouldReapplyOpeningScale(previewViewEstablished: false));
    }

    [Fact]
    public void ResolveFullResSize_NeverUsesPreviewPixelsAsFullRes()
    {
        var (w, h) = SmoothArmPreview.ResolveFullResSize(
            storedW: 1,
            storedH: 1,
            catalogW: null,
            catalogH: null,
            previewW: 384,
            previewH: 256);
        Assert.NotEqual(384, w);
        Assert.NotEqual(256, h);
        Assert.Equal(SmoothArmPreview.AspectStandInLongEdge, w);
        Assert.Equal(Math.Max(1, (int)MathF.Round(SmoothArmPreview.AspectStandInLongEdge / (384f / 256f))), h);

        var catalog = SmoothArmPreview.ResolveFullResSize(1, 1, 3072, 2048, 384, 256);
        Assert.Equal((3072, 2048), catalog);

        var stored = SmoothArmPreview.ResolveFullResSize(4000, 3000, 3072, 2048, 384, 256);
        Assert.Equal((4000, 3000), stored);
    }

    [Fact]
    public void StageChrome_PendingRevealCountsAsNotArmed()
    {
        var pending = SmoothArmPreview.ResolveStageChrome(
            debugMode: false,
            viewportArmed: true,
            pendingArmReveal: true,
            crossfadeActive: false,
            previewFailed: false,
            hasPreviewSource: true,
            showsArmPreview: true);
        Assert.Equal(0f, pending.HostOpacity);
        Assert.False(pending.ShowHud);
        Assert.True(pending.ShowPreview);

        var armed = SmoothArmPreview.ResolveStageChrome(
            debugMode: false,
            viewportArmed: true,
            pendingArmReveal: false,
            crossfadeActive: false,
            previewFailed: false,
            hasPreviewSource: true,
            showsArmPreview: true);
        Assert.Equal(1f, armed.HostOpacity);
        Assert.True(armed.ShowHud);
        Assert.False(armed.ShowPreview);
    }

    [Fact]
    public void RouteLoadFailure_HostFailuresGoLegacy_WatchdogGetsPill()
    {
        Assert.Equal(
            SmoothArmPreview.LoadFailureRoute.LegacyFallback,
            SmoothArmPreview.RouteLoadFailure(
                "gpu_unavailable",
                debugMode: false,
                galleryBound: true,
                alreadyRaisedThisEpoch: false,
                viewportArmed: true,
                hasPreviewSource: true,
                showsArmPreview: true));

        Assert.Equal(
            SmoothArmPreview.LoadFailureRoute.LegacyFallback,
            SmoothArmPreview.RouteLoadFailure(
                "decode:null",
                debugMode: false,
                galleryBound: true,
                alreadyRaisedThisEpoch: false,
                viewportArmed: false,
                hasPreviewSource: true,
                showsArmPreview: true));

        Assert.Equal(
            SmoothArmPreview.LoadFailureRoute.LegacyFallback,
            SmoothArmPreview.RouteLoadFailure(
                "host_start_exhausted",
                debugMode: false,
                galleryBound: true,
                alreadyRaisedThisEpoch: false,
                viewportArmed: false,
                hasPreviewSource: false,
                showsArmPreview: false));

        Assert.Equal(
            SmoothArmPreview.LoadFailureRoute.PreviewRetryPill,
            SmoothArmPreview.RouteLoadFailure(
                "watchdog",
                debugMode: false,
                galleryBound: true,
                alreadyRaisedThisEpoch: false,
                viewportArmed: false,
                hasPreviewSource: true,
                showsArmPreview: true));

        // Pill never over a black/armed stage.
        Assert.Equal(
            SmoothArmPreview.LoadFailureRoute.LegacyFallback,
            SmoothArmPreview.RouteLoadFailure(
                "watchdog",
                debugMode: false,
                galleryBound: true,
                alreadyRaisedThisEpoch: false,
                viewportArmed: true,
                hasPreviewSource: true,
                showsArmPreview: true));

        Assert.Equal(
            SmoothArmPreview.LoadFailureRoute.Dedup,
            SmoothArmPreview.RouteLoadFailure(
                "gpu_unavailable",
                debugMode: false,
                galleryBound: true,
                alreadyRaisedThisEpoch: true,
                viewportArmed: false,
                hasPreviewSource: false,
                showsArmPreview: false));
    }

    [Fact]
    public void OnScreenRects_MatchAtSwap_WhenFullResKnown()
    {
        const float zoom = 0.25f;
        const float tx = 40f;
        const float ty = 60f;
        const float dpi = 1.5f;
        const int fullW = 3072;
        const int fullH = 2048;
        const int previewW = 384;
        const int previewH = 256;

        var preview = SmoothArmPreview.PreviewOnScreenRect(
            zoom, tx, ty, dpi, dpi, fullW, fullH, previewW, previewH);
        var armed = SmoothArmPreview.ArmedOnScreenRect(
            zoom, tx, ty, dpi, dpi, fullW, fullH);
        Assert.True(SmoothArmPreview.OnScreenRectsEqual(preview, armed));
    }
}
