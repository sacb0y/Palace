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

    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void InterimFit_OrientedExif_MatchesFinalFitRect(int orientation)
    {
        const float panelW = 1600f;
        const float panelH = 900f;
        var oriented = SmoothArmPreview.OrientedPreviewSize(
            layoutW: 12000,
            layoutH: 8000,
            storageW: 12000,
            storageH: 8000,
            orientation: orientation);
        Assert.Equal((8000, 12000), oriented);

        var interim = SmoothArmPreview.FitDestinationRect(panelW, panelH, oriented.Width, oriented.Height);
        var finalFit = SmoothViewportArmPolicy.FitCentered(panelW, panelH, 8000, 12000);
        Assert.Equal(finalFit.Tx, interim.Left, 3);
        Assert.Equal(finalFit.Ty, interim.Top, 3);
        Assert.Equal(8000 * finalFit.Zoom, interim.Width, 3);
        Assert.Equal(12000 * finalFit.Zoom, interim.Height, 3);
        Assert.Equal(panelW * 0.5f, interim.Left + interim.Width * 0.5f, 1);
        Assert.Equal(panelH * 0.5f, interim.Top + interim.Height * 0.5f, 1);
    }

    [Fact]
    public void Letterbox_KeepsPreviewAspectAndCentersInFitRect()
    {
        const float panelW = 1600f;
        const float panelH = 900f;
        var fit = SmoothViewportArmPolicy.FitCentered(panelW, panelH, 8000, 12000);
        var placed = SmoothArmPreview.PreviewLetterboxTransform(
            fit.Zoom,
            fit.Tx,
            fit.Ty,
            1f,
            1f,
            8000,
            12000,
            previewW: 400,
            previewH: 200);
        Assert.Equal(placed.ScaleX, placed.ScaleY, 4);
        var drawW = 400 * placed.ScaleX;
        var drawH = 200 * placed.ScaleY;
        Assert.Equal(2f, drawW / drawH, 3);
        var destW = 8000 * fit.Zoom;
        var destH = 12000 * fit.Zoom;
        Assert.True(drawW <= destW + 0.5f);
        Assert.True(drawH <= destH + 0.5f);
        Assert.Equal(fit.Tx + (destW - drawW) * 0.5f, placed.TranslateXDip, 2);
        Assert.Equal(fit.Ty + (destH - drawH) * 0.5f, placed.TranslateYDip, 2);
    }

    [Fact]
    public void UnknownOrientation_AlignsLayoutToUprightPreviewAspect()
    {
        var sized = SmoothArmPreview.OrientedPreviewSize(
            layoutW: 12000,
            layoutH: 8000,
            storageW: 0,
            storageH: 0,
            orientation: 1);
        Assert.Equal((12000, 8000), sized);
        var aligned = SmoothArmPreview.AlignFullResToPreviewAspect(
            sized.Width, sized.Height, previewW: 800, previewH: 1200);
        Assert.Equal((8000, 12000), aligned);
        var interim = SmoothArmPreview.FitDestinationRect(1600f, 900f, aligned.Width, aligned.Height);
        var finalFit = SmoothViewportArmPolicy.FitCentered(1600f, 900f, 8000, 12000);
        Assert.Equal(finalFit.Tx, interim.Left, 3);
        Assert.Equal(finalFit.Ty, interim.Top, 3);
        Assert.Equal(8000 * finalFit.Zoom, interim.Width, 3);
        Assert.Equal(12000 * finalFit.Zoom, interim.Height, 3);
    }

    [Fact]
    public void FillAndActual_CanSeedWithoutPresenter_AndHostStartReseedsUntilEstablished()
    {
        Assert.True(SmoothArmPreview.CanApplyOpeningScaleWithoutPresenter(showsArmPreview: true));
        Assert.False(SmoothArmPreview.CanApplyOpeningScaleWithoutPresenter(showsArmPreview: false));
        Assert.True(SmoothArmPreview.ShouldReseedOpeningOnHostStart(previewVisible: true, previewViewEstablished: false));
        Assert.False(SmoothArmPreview.ShouldReseedOpeningOnHostStart(previewVisible: true, previewViewEstablished: true));

        var fit = SmoothViewportArmPolicy.FitCentered(1600f, 900f, 4000, 3000);
        var fill = SmoothViewportArmPolicy.CoverCentered(1600f, 900f, 4000, 3000);
        Assert.NotEqual(fit.Zoom, fill.Zoom);
        Assert.Equal(1f, SmoothZoomHud.ActualZoom);
        Assert.NotEqual(SmoothZoomHud.ActualZoom, fit.Zoom);
    }

    [Fact]
    public void Fill_WithMissingPresenter_DoesNotSkipWhilePreviewShows()
    {
        Assert.False(SmoothArmPreview.ShouldSkipCoverZoom(
            presenterExists: false,
            viewportArmed: false,
            showsArmPreview: true));
        Assert.True(SmoothArmPreview.ShouldSkipCoverZoom(
            presenterExists: true,
            viewportArmed: false,
            showsArmPreview: false));
        Assert.False(SmoothArmPreview.ShouldSkipCoverZoom(
            presenterExists: true,
            viewportArmed: true,
            showsArmPreview: false));
        Assert.True(SmoothArmPreview.ShouldDeferZoomRestore(presenterExists: false));
        Assert.False(SmoothArmPreview.ShouldDeferZoomRestore(presenterExists: true));
        Assert.Equal(1f, SmoothArmPreview.HostOpacityDuringPreviewFade());
    }

    [Fact]
    public void Preview_DrawsAboveHostDuringFade()
    {
        Assert.True(SmoothArmPreview.PreviewDrawsAboveHost(previewVisible: true, crossfadeActive: true));
        Assert.True(SmoothArmPreview.PreviewDrawsAboveHost(previewVisible: true, crossfadeActive: false));
        Assert.True(SmoothArmPreview.PreviewDrawsAboveHost(previewVisible: false, crossfadeActive: true));
        Assert.False(SmoothArmPreview.PreviewDrawsAboveHost(previewVisible: false, crossfadeActive: false));
    }

    [Fact]
    public void InterimFit_Orientation6_MatchesFinalFitRect()
    {
        const float panelW = 1600f;
        const float panelH = 900f;
        var oriented = SmoothArmPreview.OrientedPreviewSize(
            layoutW: 12000,
            layoutH: 8000,
            storageW: 12000,
            storageH: 8000,
            orientation: 6);
        Assert.Equal((8000, 12000), oriented);

        var interim = SmoothArmPreview.FitDestinationRect(panelW, panelH, oriented.Width, oriented.Height);
        var finalFit = SmoothViewportArmPolicy.FitCentered(panelW, panelH, 8000, 12000);
        Assert.Equal(finalFit.Tx, interim.Left, 3);
        Assert.Equal(finalFit.Ty, interim.Top, 3);
        Assert.Equal(8000 * finalFit.Zoom, interim.Width, 3);
        Assert.Equal(12000 * finalFit.Zoom, interim.Height, 3);

        var placed = SmoothArmPreview.PreviewLetterboxTransform(
            finalFit.Zoom,
            finalFit.Tx,
            finalFit.Ty,
            1f,
            1f,
            oriented.Width,
            oriented.Height,
            previewW: 512,
            previewH: 768);
        Assert.Equal(placed.ScaleX, placed.ScaleY, 4);
        Assert.True(placed.ScaleX > 0);
    }

    [Fact]
    public void MosaicThumb_SkippedForExifOrientations5To8()
    {
        Assert.True(SmoothArmPreview.SkipMosaicThumbForOrientation(6));
        Assert.True(SmoothArmPreview.SkipMosaicThumbForOrientation(8));
        Assert.False(SmoothArmPreview.SkipMosaicThumbForOrientation(1));
        Assert.Null(SmoothArmPreview.SelectArmPreviewThumbPath(
            null, largePreviewExists: false, @"C:\thumbs\hash.jpg", thumbExists: false));
    }

    [Fact]
    public void ArmPreviewThumb_PrefersExistingLargePreview()
    {
        Assert.Equal(
            @"C:\thumbs\pABC_lg.jpg",
            SmoothArmPreview.SelectArmPreviewThumbPath(
                @"C:\thumbs\pABC_lg.jpg",
                largePreviewExists: true,
                @"C:\thumbs\hash.jpg",
                thumbExists: true));
        Assert.Equal(
            @"C:\thumbs\hash.jpg",
            SmoothArmPreview.SelectArmPreviewThumbPath(
                @"C:\thumbs\pABC_lg.jpg",
                largePreviewExists: false,
                @"C:\thumbs\hash.jpg",
                thumbExists: true));
        Assert.Null(SmoothArmPreview.SelectArmPreviewThumbPath(
            @"C:\thumbs\pABC_lg.jpg",
            largePreviewExists: false,
            @"C:\thumbs\hash.jpg",
            thumbExists: false));
    }

    [Fact]
    public void OpeningView_DoesNotReseedAfterZoomOrPan()
    {
        Assert.True(SmoothArmPreview.ShouldSeedOpeningView(previewViewEstablished: false, userZoomedOrPanned: false));
        Assert.False(SmoothArmPreview.ShouldSeedOpeningView(previewViewEstablished: true, userZoomedOrPanned: false));
        Assert.False(SmoothArmPreview.ShouldSeedOpeningView(previewViewEstablished: false, userZoomedOrPanned: true));
        Assert.False(SmoothArmPreview.ShouldSeedOpeningView(previewViewEstablished: true, userZoomedOrPanned: true));
    }

    [Fact]
    public void LoadingPill_RevealsFromLoadStartWithoutWaitingForPreview()
    {
        Assert.False(SmoothArmPreview.ShouldRevealLoadingPill(399, smoothReady: false, failed: false));
        Assert.True(SmoothArmPreview.ShouldRevealLoadingPill(400, smoothReady: false, failed: false));
        Assert.False(SmoothArmPreview.ShouldRevealLoadingPill(800, smoothReady: true, failed: false));
        Assert.False(SmoothArmPreview.ShouldRevealLoadingPill(800, smoothReady: false, failed: true));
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
    public void MayFinishIndicatorHide_RequiresMinVisibleUnlessFading()
    {
        Assert.False(SmoothArmPreview.MayFinishIndicatorHide(
            indicatorShown: true, indicatorShownForMs: 50, smoothReady: true, fadingOut: false));
        Assert.True(SmoothArmPreview.MayFinishIndicatorHide(
            indicatorShown: true, indicatorShownForMs: 400, smoothReady: true, fadingOut: false));
        Assert.False(SmoothArmPreview.MayFinishIndicatorHide(
            indicatorShown: true, indicatorShownForMs: 400, smoothReady: false, fadingOut: false));
        Assert.False(SmoothArmPreview.MayFinishIndicatorHide(
            indicatorShown: false, indicatorShownForMs: 400, smoothReady: true, fadingOut: false));
        Assert.True(SmoothArmPreview.MayFinishIndicatorHide(
            indicatorShown: false, indicatorShownForMs: 0, smoothReady: false, fadingOut: true));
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
    public void PreArmRotate_RefitsFromRotatedOrientedSize()
    {
        Assert.True(SmoothArmPreview.ShouldRefitAtArm(previewViewEstablished: true, preArmRotated: true));
        Assert.False(SmoothArmPreview.ShouldRefitAtArm(previewViewEstablished: true, preArmRotated: false));
        Assert.True(SmoothArmPreview.ShouldRefitAtArm(previewViewEstablished: false, preArmRotated: false));

        const float panelW = 1200f;
        const float panelH = 800f;
        var unrotated = SmoothViewportArmPolicy.FitCentered(panelW, panelH, 3000, 2000);
        var rotated = SmoothViewport.ExifOrient.FromExif(
            SmoothViewport.ExifOrient.Rotate90(1, clockwise: true), 3000, 2000);
        Assert.Equal(2000, rotated.OrientedWidth);
        Assert.Equal(3000, rotated.OrientedHeight);
        var afterRotate = SmoothViewportArmPolicy.FitCentered(
            panelW, panelH, rotated.OrientedWidth, rotated.OrientedHeight);
        Assert.NotEqual(unrotated.Zoom, afterRotate.Zoom);
        Assert.True(afterRotate.Zoom < unrotated.Zoom);
        Assert.NotEqual(unrotated.Tx, afterRotate.Tx);
    }

    [Fact]
    public void ResolveFullResSize_NeverUsesPreviewPixelsAsFullRes()
    {
        var (w, h) = SmoothArmPreview.ResolveFullResSize(
            storedW: 1,
            storedH: 1,
            layoutW: null,
            layoutH: null,
            previewW: 384,
            previewH: 256);
        Assert.NotEqual(384, w);
        Assert.NotEqual(256, h);
        Assert.Equal(SmoothArmPreview.AspectStandInLongEdge, w);
        Assert.Equal(Math.Max(1, (int)MathF.Round(SmoothArmPreview.AspectStandInLongEdge / (384f / 256f))), h);

        var layout = SmoothArmPreview.ResolveFullResSize(1, 1, 3072, 2048, 384, 256);
        Assert.Equal((3072, 2048), layout);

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
            showsArmPreview: true,
            previewReady: true);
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
            showsArmPreview: true,
            previewReady: true);
        Assert.Equal(1f, armed.HostOpacity);
        Assert.True(armed.ShowHud);
        Assert.False(armed.ShowPreview);
    }

    [Fact]
    public void StageChrome_PreviewReadyForcedTrue_WouldShowPendingPreview()
    {
        var pending = SmoothArmPreview.ResolveStageChrome(
            debugMode: false,
            viewportArmed: false,
            pendingArmReveal: false,
            crossfadeActive: false,
            previewFailed: false,
            hasPreviewSource: true,
            showsArmPreview: true,
            previewReady: false);
        Assert.False(pending.ShowPreview);
    }

    [Fact]
    public void StageChrome_HidesPreviewUntilReady()
    {
        var hidden = SmoothArmPreview.ResolveStageChrome(
            debugMode: false,
            viewportArmed: false,
            pendingArmReveal: false,
            crossfadeActive: false,
            previewFailed: false,
            hasPreviewSource: true,
            showsArmPreview: true,
            previewReady: false);
        Assert.False(hidden.ShowPreview);

        var shown = SmoothArmPreview.ResolveStageChrome(
            debugMode: false,
            viewportArmed: false,
            pendingArmReveal: false,
            crossfadeActive: false,
            previewFailed: false,
            hasPreviewSource: true,
            showsArmPreview: true,
            previewReady: true);
        Assert.True(shown.ShowPreview);
    }

    [Fact]
    public void RouteLoadFailure_WatchdogWithoutReadyPreview_GoesLegacy()
    {
        var watchdog = SmoothArmPreview.ReasonForDecodeFailure("watchdog");
        Assert.Equal(
            SmoothArmPreview.LoadFailureRoute.LegacyFallback,
            SmoothArmPreview.RouteLoadFailure(
                watchdog,
                viewportArmed: false,
                hasPreviewSource: true,
                showsArmPreview: true,
                previewReady: false));
        Assert.Equal(
            SmoothArmPreview.LoadFailureRoute.PreviewRetryPill,
            SmoothArmPreview.RouteLoadFailure(
                watchdog,
                viewportArmed: false,
                hasPreviewSource: true,
                showsArmPreview: true,
                previewReady: true));
    }

    [Fact]
    public void RouteLoadFailure_UsesTypedReasonsFromDecodeAndHost()
    {
        var gpu = SmoothArmPreview.LoadFailureReason.GpuUnavailable;
        var host = SmoothArmPreview.LoadFailureReason.HostStartExhausted;
        var pool = SmoothArmPreview.LoadFailureReason.PoolPrep;
        var decodeNull = SmoothArmPreview.ReasonForDecodeFailure("decode_null");
        var decodeFatal = SmoothArmPreview.ReasonForDecodeFailure("decode_fatal");
        var pathNull = SmoothArmPreview.ReasonForDecodeFailure("path_null");
        var exception = SmoothArmPreview.ReasonForDecodeFailure("exception");
        var watchdog = SmoothArmPreview.ReasonForDecodeFailure("watchdog");

        Assert.Equal(SmoothArmPreview.LoadFailureReason.DecodeNull, decodeNull);
        Assert.Equal(SmoothArmPreview.LoadFailureReason.WatchdogTimeout, watchdog);

        foreach (var reason in new[] { gpu, host, pool, decodeNull, decodeFatal, pathNull, exception })
        {
            Assert.Equal(
                SmoothArmPreview.LoadFailureRoute.LegacyFallback,
                SmoothArmPreview.RouteLoadFailure(
                    reason,
                    viewportArmed: false,
                    hasPreviewSource: true,
                    showsArmPreview: true,
                    previewReady: true));
        }

        Assert.Equal(
            SmoothArmPreview.LoadFailureRoute.PreviewRetryPill,
            SmoothArmPreview.RouteLoadFailure(
                watchdog,
                viewportArmed: false,
                hasPreviewSource: true,
                showsArmPreview: true,
                previewReady: true));

        Assert.Equal(
            SmoothArmPreview.LoadFailureRoute.LegacyFallback,
            SmoothArmPreview.RouteLoadFailure(
                watchdog,
                viewportArmed: true,
                hasPreviewSource: true,
                showsArmPreview: true,
                previewReady: true));

        var pill = SmoothArmPreview.RouteLoadFailure(
            watchdog,
            viewportArmed: false,
            hasPreviewSource: true,
            showsArmPreview: true,
            previewReady: true);
        Assert.Equal(SmoothArmPreview.LoadFailureRoute.PreviewRetryPill, pill);

        var afterPillGpu = SmoothArmPreview.ResolveEpochFailure(
            alreadyRaisedThisEpoch: true,
            priorWasRetryPill: true,
            SmoothArmPreview.RouteLoadFailure(
                gpu,
                viewportArmed: false,
                hasPreviewSource: true,
                showsArmPreview: true,
                previewReady: true));
        Assert.Equal(SmoothArmPreview.LoadFailureRoute.LegacyFallback, afterPillGpu);

        var repeatGpu = SmoothArmPreview.ResolveEpochFailure(
            alreadyRaisedThisEpoch: true,
            priorWasRetryPill: false,
            SmoothArmPreview.RouteLoadFailure(
                gpu,
                viewportArmed: true,
                hasPreviewSource: true,
                showsArmPreview: true,
                previewReady: true));
        Assert.Equal(SmoothArmPreview.LoadFailureRoute.Dedup, repeatGpu);
    }

    [Fact]
    public void Swap_KeepsOnScreenRect_WhenFullSizeChanges()
    {
        const float zoom = 0.42f;
        const float tx = 40f;
        const float ty = 60f;
        const float dpi = 1.5f;
        const int previewW = 384;
        const int previewH = 256;
        // LayoutPixelSize / header before Working arrives.
        const int oldW = 3000;
        const int oldH = 2000;
        // Working decode native size at swap.
        const int newW = 3072;
        const int newH = 2048;

        var before = SmoothArmPreview.PreviewTransform(
            zoom, tx, ty, dpi, dpi, oldW, oldH, previewW, previewH);
        var beforeW = previewW * before.ScaleX;
        var beforeH = previewH * before.ScaleY;

        var scaled = SmoothArmPreview.ScaleZoomForFullSizeChange(zoom, oldW, newW);
        var after = SmoothArmPreview.PreviewTransform(
            scaled, tx, ty, dpi, dpi, newW, newH, previewW, previewH);
        var afterW = previewW * after.ScaleX;
        var afterH = previewH * after.ScaleY;

        Assert.Equal(beforeW, afterW, 3);
        Assert.Equal(before.TranslateXDip, after.TranslateXDip, 3);
        Assert.Equal(before.TranslateYDip, after.TranslateYDip, 3);
        // Same aspect: height stays put as well.
        Assert.Equal(beforeH, afterH, 2);
        Assert.NotEqual(zoom, scaled);
    }

    [Fact]
    public void AlignFullResToPreviewAspect_SwapsWhenAxesDisagree()
    {
        var aligned = SmoothArmPreview.AlignFullResToPreviewAspect(4000, 3000, 300, 400);
        Assert.Equal((3000, 4000), aligned);
        var same = SmoothArmPreview.AlignFullResToPreviewAspect(4000, 3000, 400, 300);
        Assert.Equal((4000, 3000), same);
    }
}
