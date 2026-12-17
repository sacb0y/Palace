using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

public sealed class SmoothPreviewViewTests
{
    [Fact]
    public void Seed_OnUnsizedPanel_DoesNotEstablish_ThenFirstRealSizeFits()
    {
        var view = new SmoothPreviewView();
        Assert.False(view.TrySeedFit(0f, 0f, 1280, 850));
        Assert.False(view.Established);
        Assert.True(view.PendingFrame);
        Assert.Equal(1f, view.Zoom);

        Assert.True(view.TrySeedFit(1600f, 900f, 1280, 850));
        Assert.True(view.Established);
        Assert.False(view.PendingFrame);
        var fit = SmoothViewportArmPolicy.FitCentered(1600f, 900f, 1280, 850);
        Assert.Equal(fit.Zoom, view.Zoom, 4);
        Assert.Equal(fit.Tx, view.Tx, 3);
        Assert.Equal(fit.Ty, view.Ty, 3);
        Assert.NotEqual(1f, view.Zoom);
    }

    [Fact]
    public void Seed_OnFirstRealSize_CoverUsesCoverZoom()
    {
        var view = new SmoothPreviewView();
        Assert.False(view.TrySeedCover(1f, 1f, 4000, 3000));
        Assert.False(view.Established);

        Assert.True(view.TrySeedCover(1600f, 900f, 4000, 3000));
        var cover = SmoothViewportArmPolicy.CoverCentered(1600f, 900f, 4000, 3000);
        Assert.Equal(cover.Zoom, view.Zoom, 4);
        Assert.Equal(cover.Tx, view.Tx, 3);
        Assert.Equal(cover.Ty, view.Ty, 3);
        Assert.Equal(1600f, view.PanelDevW);
        Assert.Equal(900f, view.PanelDevH);
    }

    [Fact]
    public void CoverThenResize_KeepsImageCentered()
    {
        var view = new SmoothPreviewView();
        Assert.True(view.TrySeedCover(1600f, 900f, 4000, 3000));
        view.Resize(1200f, 800f, 4000, 3000);
        var after = view.ImagePointUnderPanelCenter();
        Assert.InRange(after.X, 1996f, 2004f);
        Assert.InRange(after.Y, 1496f, 1504f);
        Assert.Equal(1200f, view.PanelDevW);
        Assert.Equal(800f, view.PanelDevH);
        var shrunk = SmoothViewportArmPolicy.CoverCentered(1200f, 800f, 4000, 3000);
        Assert.Equal(shrunk.Zoom, view.Zoom, 4);
        Assert.Equal(shrunk.Tx, view.Tx, 3);
        Assert.Equal(shrunk.Ty, view.Ty, 3);
    }

    [Fact]
    public void Fill_GrowAndShrink_KeepsCoverForTheNewSize()
    {
        var view = new SmoothPreviewView();
        Assert.True(view.TrySeedCover(1600f, 900f, 4000, 3000));
        Assert.Equal(SmoothPreviewScaleMode.Fill, view.ScaleMode);
        view.Resize(2000f, 1100f, 4000, 3000);
        var grown = SmoothViewportArmPolicy.CoverCentered(2000f, 1100f, 4000, 3000);
        Assert.Equal(grown.Zoom, view.Zoom, 4);
        Assert.Equal(SmoothPreviewScaleMode.Fill, view.ScaleMode);
        view.Resize(1200f, 800f, 4000, 3000);
        var shrunk = SmoothViewportArmPolicy.CoverCentered(1200f, 800f, 4000, 3000);
        Assert.Equal(shrunk.Zoom, view.Zoom, 4);
        Assert.Equal(shrunk.Tx, view.Tx, 3);
        Assert.Equal(shrunk.Ty, view.Ty, 3);
    }

    [Fact]
    public void Fit_GrowAndShrink_RefitsTheNewSize()
    {
        var view = new SmoothPreviewView();
        Assert.True(view.TrySeedFit(1600f, 900f, 4000, 3000));
        view.Resize(2000f, 1100f, 4000, 3000);
        var grown = SmoothViewportArmPolicy.FitCentered(2000f, 1100f, 4000, 3000);
        Assert.Equal(grown.Zoom, view.Zoom, 4);
        Assert.Equal(SmoothPreviewScaleMode.Fit, view.ScaleMode);
        view.Resize(1200f, 800f, 4000, 3000);
        var shrunk = SmoothViewportArmPolicy.FitCentered(1200f, 800f, 4000, 3000);
        Assert.Equal(shrunk.Zoom, view.Zoom, 4);
        Assert.Equal(shrunk.Tx, view.Tx, 3);
    }

    [Fact]
    public void Actual_GrowAndShrink_KeepsActualZoom()
    {
        var view = new SmoothPreviewView();
        Assert.True(view.TrySeedFit(1600f, 900f, 4000, 3000));
        Assert.True(view.TryActual(1600f, 900f));
        view.Resize(2000f, 1100f, 4000, 3000);
        Assert.Equal(SmoothZoomHud.ActualZoom, view.Zoom, 4);
        Assert.Equal(SmoothPreviewScaleMode.Actual, view.ScaleMode);
        view.Resize(1200f, 800f, 4000, 3000);
        Assert.Equal(SmoothZoomHud.ActualZoom, view.Zoom, 4);
        var after = view.ImagePointUnderPanelCenter();
        Assert.InRange(after.X, 1996f, 2004f);
        Assert.InRange(after.Y, 1496f, 1504f);
    }

    [Fact]
    public void Fit_ArmedResize_UsesArmedSize_NotPreviewSize()
    {
        var preview = SmoothArmPreview.OrientedSizeForResize(
            viewportArmed: false,
            previewWidth: 2048,
            previewHeight: 1360,
            armedWidth: 12200,
            armedHeight: 8100);
        Assert.Equal((2048, 1360), preview);

        var armed = SmoothArmPreview.OrientedSizeForResize(
            viewportArmed: true,
            previewWidth: 2048,
            previewHeight: 1360,
            armedWidth: 12200,
            armedHeight: 8100);
        Assert.Equal((12200, 8100), armed);

        var view = new SmoothPreviewView();
        Assert.True(view.TrySeedFit(1280f, 840f, armed.Width, armed.Height));
        view.Resize(520f, 400f, armed.Width, armed.Height);
        var fit = SmoothViewportArmPolicy.FitCentered(520f, 400f, armed.Width, armed.Height);
        var previewFit = SmoothViewportArmPolicy.FitCentered(520f, 400f, preview.Width, preview.Height);
        Assert.Equal(fit.Zoom, view.Zoom, 5);
        Assert.NotEqual(previewFit.Zoom, view.Zoom);
        Assert.True(armed.Width * view.Zoom <= 520.5f);
        Assert.True(armed.Height * view.Zoom <= 400.5f);
    }

    [Fact]
    public void Fit_ArmTime_SmallOpen_UsesPresenterOrientedSize()
    {
        var largeZoom = SmoothViewportArmPolicy.FitCentered(1280f, 840f, 12200, 8100).Zoom;
        var presenterFit = SmoothViewportArmPolicy.FitCentered(520f, 400f, 12200, 8100).Zoom;
        var previewFit = SmoothViewportArmPolicy.FitCentered(520f, 400f, 2048, 1360).Zoom;
        Assert.NotEqual(largeZoom, presenterFit);
        Assert.NotEqual(previewFit, presenterFit);
        Assert.True(SmoothArmPreview.ArmFitIsStale(
            largeZoom, 520f, 400f, 1280f, 840f, 12200, 8100));
        Assert.False(SmoothArmPreview.ArmFitIsStale(
            presenterFit, 520f, 400f, 520f, 400f, 12200, 8100));

        var chosen = SmoothArmPreview.OrientedSizeForResize(
            viewportArmed: true,
            previewWidth: 2048,
            previewHeight: 1360,
            armedWidth: 12200,
            armedHeight: 8100);
        Assert.Equal((12200, 8100), chosen);
        var applied = SmoothViewportArmPolicy.FitCentered(520f, 400f, chosen.Width, chosen.Height).Zoom;
        Assert.Equal(presenterFit, applied, 5);
        Assert.True(chosen.Width * applied <= 520.5f);
        Assert.True(chosen.Height * applied <= 400.5f);
    }

    [Fact]
    public void Fit_ArmTime_ResizeHelper_SelectsPresenterSizeWhenArmed()
    {
        var chosen = SmoothArmPreview.OrientedSizeForResize(
            viewportArmed: true,
            previewWidth: 2048,
            previewHeight: 1360,
            armedWidth: 12200,
            armedHeight: 8100);
        Assert.Equal(12200, chosen.Width);
        Assert.Equal(8100, chosen.Height);
        var zoom = SmoothViewportArmPolicy.FitCentered(640f, 420f, chosen.Width, chosen.Height).Zoom;
        var ignored = SmoothViewportArmPolicy.FitCentered(640f, 420f, 2048, 1360).Zoom;
        Assert.NotEqual(ignored, zoom);
        Assert.True(chosen.Width * zoom <= 640.5f);
        Assert.True(chosen.Height * zoom <= 420.5f);
        Assert.True(SmoothArmPreview.ArmFitIsStale(
            ignored, 640f, 420f, 640f, 420f, chosen.Width, chosen.Height));
    }

    [Fact]
    public void ArmFit_RecordedPanelSizeChange_IsStaleWhenZoomAlreadyFits()
    {
        const float panelW = 640f;
        const float panelH = 420f;
        var fit = SmoothViewportArmPolicy.FitCentered(panelW, panelH, 12200, 8100).Zoom;

        Assert.True(SmoothArmPreview.ArmFitIsStale(
            fit, panelW, panelH, recordedPanelW: 1280f, recordedPanelH: panelH, 12200, 8100));
        Assert.True(SmoothArmPreview.ArmFitIsStale(
            fit, panelW, panelH, recordedPanelW: panelW, recordedPanelH: 840f, 12200, 8100));
        Assert.False(SmoothArmPreview.ArmFitIsStale(
            fit, panelW, panelH, recordedPanelW: panelW, recordedPanelH: panelH, 12200, 8100));
    }

    [Fact]
    public void ArmFit_UnsizedPanel_IsNotStale()
    {
        Assert.False(SmoothArmPreview.ArmFitIsStale(
            currentZoom: 1f,
            panelW: 1f,
            panelH: 400f,
            recordedPanelW: 1280f,
            recordedPanelH: 840f,
            orientedW: 12200,
            orientedH: 8100));
        Assert.False(SmoothArmPreview.ArmFitIsStale(
            currentZoom: 1f,
            panelW: 520f,
            panelH: 1f,
            recordedPanelW: 1280f,
            recordedPanelH: 840f,
            orientedW: 12200,
            orientedH: 8100));
        Assert.True(SmoothArmPreview.ArmFitIsStale(
            currentZoom: 1f,
            panelW: 520f,
            panelH: 400f,
            recordedPanelW: 1280f,
            recordedPanelH: 840f,
            orientedW: 12200,
            orientedH: 8100));
    }

    [Fact]
    public void Actual_KeepsPanAcrossResize()
    {
        var view = new SmoothPreviewView();
        Assert.True(view.TrySeedFit(1600f, 900f, 4000, 3000));
        Assert.True(view.TryActual(1600f, 900f));
        view.Tx -= 80f;
        view.Ty -= 40f;
        var before = view.ImagePointUnderPanelCenter();
        view.Resize(2000f, 1100f, 4000, 3000);
        var after = view.ImagePointUnderPanelCenter();
        Assert.Equal(SmoothPreviewScaleMode.Actual, view.ScaleMode);
        Assert.Equal(SmoothZoomHud.ActualZoom, view.Zoom, 4);
        Assert.Equal(before.X, after.X, 2);
        Assert.Equal(before.Y, after.Y, 2);
        var centered = new SmoothPreviewView();
        Assert.True(centered.TrySeedFit(1600f, 900f, 4000, 3000));
        Assert.True(centered.TryActual(1600f, 900f));
        Assert.NotEqual(centered.Tx, view.Tx);
    }

    [Fact]
    public void CustomZoomEqualToCover_StaysCustomAcrossResize()
    {
        var view = new SmoothPreviewView();
        Assert.True(view.TrySeedCover(1600f, 900f, 4000, 3000));
        var coverZoom = view.Zoom;
        view.MarkCustom();
        view.Zoom = coverZoom;
        view.TargetZoom = coverZoom;
        view.Resize(2000f, 1100f, 4000, 3000);
        Assert.Equal(SmoothPreviewScaleMode.Custom, view.ScaleMode);
        Assert.Equal(coverZoom, view.Zoom, 4);
        var grownCover = SmoothViewportArmPolicy.CoverCentered(2000f, 1100f, 4000, 3000);
        Assert.NotEqual(grownCover.Zoom, view.Zoom);
    }

    [Fact]
    public void FillRestoredAtDifferentSize_UsesCoverForTheCurrentPanel()
    {
        var view = new SmoothPreviewView();
        var saved = SmoothViewportArmPolicy.CoverCentered(1600f, 900f, 4000, 3000);
        Assert.True(view.TryRestore(
            saved.Zoom,
            saved.Tx,
            saved.Ty,
            2000f,
            1100f,
            SmoothPreviewScaleMode.Fill,
            4000,
            3000));
        var current = SmoothViewportArmPolicy.CoverCentered(2000f, 1100f, 4000, 3000);
        Assert.Equal(SmoothPreviewScaleMode.Fill, view.ScaleMode);
        Assert.Equal(current.Zoom, view.Zoom, 4);
        Assert.Equal(current.Tx, view.Tx, 3);
        Assert.Equal(current.Ty, view.Ty, 3);
        view.Resize(1200f, 800f, 4000, 3000);
        var shrunk = SmoothViewportArmPolicy.CoverCentered(1200f, 800f, 4000, 3000);
        Assert.Equal(shrunk.Zoom, view.Zoom, 4);
    }

    [Fact]
    public void CoverGrow_KeepsFill_ThenShrinkKeepsFill()
    {
        var view = new SmoothPreviewView();
        Assert.True(view.TrySeedCover(1600f, 900f, 4000, 3000));
        view.Resize(2000f, 1100f, 4000, 3000);
        var grown = SmoothViewportArmPolicy.CoverCentered(2000f, 1100f, 4000, 3000);
        var grownFit = SmoothViewportArmPolicy.FitCentered(2000f, 1100f, 4000, 3000);
        Assert.Equal(grown.Zoom, view.Zoom, 4);
        Assert.NotEqual(grownFit.Zoom, view.Zoom);
        Assert.Equal(grown.Tx, view.Tx, 3);
        Assert.Equal(grown.Ty, view.Ty, 3);

        view.Resize(1600f, 900f, 4000, 3000);
        var back = SmoothViewportArmPolicy.CoverCentered(1600f, 900f, 4000, 3000);
        Assert.Equal(back.Zoom, view.Zoom, 4);
        Assert.Equal(back.Tx, view.Tx, 3);
        Assert.Equal(back.Ty, view.Ty, 3);
    }

    [Fact]
    public void FitGrow_RefitsToTheNewPanel()
    {
        var view = new SmoothPreviewView();
        Assert.True(view.TrySeedFit(1600f, 900f, 4000, 3000));
        view.Resize(2000f, 1100f, 4000, 3000);
        var grown = SmoothViewportArmPolicy.FitCentered(2000f, 1100f, 4000, 3000);
        Assert.Equal(grown.Zoom, view.Zoom, 4);
        Assert.Equal(grown.Tx, view.Tx, 3);
        Assert.Equal(grown.Ty, view.Ty, 3);
    }

    [Fact]
    public void PendingView_NeedsOpeningSeed_UntilSeeded()
    {
        var view = new SmoothPreviewView();
        Assert.False(view.TrySeedCover(0f, 0f, 4000, 3000));
        Assert.True(view.NeedsOpeningSeed);
        Assert.True(view.TrySeedCover(1600f, 900f, 4000, 3000));
        Assert.False(view.NeedsOpeningSeed);
    }

    [Fact]
    public void Restore_AtUnsizedPanel_StaysUnset_ThenSizedRestoreRecordsPanel()
    {
        var view = new SmoothPreviewView();
        Assert.False(view.TryRestore(2.4f, 10f, 20f, 0f, 0f));
        Assert.False(view.Established);
        Assert.Equal(1f, view.PanelDevW);
        Assert.Equal(1f, view.PanelDevH);

        Assert.True(view.TryRestore(2.4f, 10f, 20f, 1600f, 900f));
        Assert.True(view.Established);
        Assert.Equal(2.4f, view.Zoom);
        Assert.Equal(1600f, view.PanelDevW);
        Assert.Equal(900f, view.PanelDevH);
        Assert.True(view.ShouldShowPreview);
    }

    [Fact]
    public void Reset_ClearsPendingFrame()
    {
        var view = new SmoothPreviewView();
        Assert.False(view.TrySeedFit(0f, 0f, 1280, 850));
        Assert.True(view.PendingFrame);
        Assert.False(view.ShouldShowPreview);
        view.Reset();
        Assert.False(view.PendingFrame);
        Assert.False(view.Established);
        Assert.False(view.ShouldShowPreview);
    }

    [Fact]
    public void Preview_HiddenWhileFramePending()
    {
        var view = new SmoothPreviewView();
        Assert.False(view.TrySeedCover(0f, 0f, 4000, 3000));
        Assert.True(view.PendingFrame);
        Assert.False(view.ShouldShowPreview);
        Assert.True(view.TrySeedCover(1600f, 900f, 4000, 3000));
        Assert.True(view.ShouldShowPreview);
    }

    [Fact]
    public void ActualThenResize_KeepsImageCentered()
    {
        var view = new SmoothPreviewView();
        Assert.True(view.TrySeedFit(1600f, 900f, 4000, 3000));
        Assert.True(view.TryActual(1600f, 900f));
        Assert.Equal(SmoothZoomHud.ActualZoom, view.Zoom, 4);
        Assert.Equal(1600f, view.PanelDevW);
        Assert.Equal(900f, view.PanelDevH);
        view.Resize(1400f, 1000f, 4000, 3000);
        var after = view.ImagePointUnderPanelCenter();
        Assert.Equal(SmoothZoomHud.ActualZoom, view.Zoom, 4);
        Assert.InRange(after.X, 1996f, 2004f);
        Assert.InRange(after.Y, 1496f, 1504f);
    }

    [Fact]
    public void Actual_OnUnsizedPanel_DoesNotEstablishOrRecordPanel()
    {
        var view = new SmoothPreviewView();
        Assert.True(view.TrySeedFit(1600f, 900f, 4000, 3000));
        Assert.False(view.TryActual(0f, 0f));
        Assert.False(view.Established);
        Assert.True(view.PendingFrame);
        Assert.False(view.ShouldShowPreview);
        Assert.Equal(1600f, view.PanelDevW);
        Assert.Equal(900f, view.PanelDevH);
    }
}
