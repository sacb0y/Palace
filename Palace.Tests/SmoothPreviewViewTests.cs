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
        var before = view.ImagePointUnderPanelCenter();
        view.Resize(1200f, 800f, 4000, 3000);
        var after = view.ImagePointUnderPanelCenter();
        Assert.Equal(before.X, after.X, 2);
        Assert.Equal(before.Y, after.Y, 2);
        Assert.Equal(1200f, view.PanelDevW);
        Assert.Equal(800f, view.PanelDevH);
    }

    [Fact]
    public void ActualThenResize_KeepsImageCentered()
    {
        var view = new SmoothPreviewView();
        Assert.True(view.TrySeedActual(1600f, 900f, 4000, 3000));
        Assert.Equal(SmoothZoomHud.ActualZoom, view.Zoom, 4);
        var before = view.ImagePointUnderPanelCenter();
        view.Resize(1400f, 1000f, 4000, 3000);
        var after = view.ImagePointUnderPanelCenter();
        Assert.Equal(before.X, after.X, 2);
        Assert.Equal(before.Y, after.Y, 2);
    }
}
