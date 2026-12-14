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
        var before = view.ImagePointUnderPanelCenter();
        view.Resize(1400f, 1000f, 4000, 3000);
        var after = view.ImagePointUnderPanelCenter();
        Assert.Equal(before.X, after.X, 2);
        Assert.Equal(before.Y, after.Y, 2);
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
