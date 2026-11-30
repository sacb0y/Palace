using Palace.Helpers;
using Palace.Models;
using Xunit;

namespace Palace.Tests;

/// <summary>Wimbly R11 — StillRevision is the settled-item signal.</summary>
public sealed class GalleryStillSettledSignalTests
{
    [Fact]
    public void SettledStill_RequiresSurfaceIsImageAndPath()
    {
        Assert.True(GalleryStillSettledSignal.IsSettledStill(
            new GalleryStillSettledSnapshot(
                GallerySurface.Still,
                IsImage: true,
                CurrentPath: @"D:\sfw\a.png",
                CanScrubGif: false,
                Scaling: ImageScaling.Fit)));

        Assert.False(GalleryStillSettledSignal.IsSettledStill(
            new GalleryStillSettledSnapshot(
                GallerySurface.None,
                IsImage: false,
                CurrentPath: @"D:\sfw\a.png",
                CanScrubGif: false,
                Scaling: ImageScaling.Fit)));

        Assert.False(GalleryStillSettledSignal.IsSettledStill(
            new GalleryStillSettledSnapshot(
                GallerySurface.Still,
                IsImage: true,
                CurrentPath: null,
                CanScrubGif: false,
                Scaling: ImageScaling.Fit)));
    }

    [Fact]
    public void RestartBeginLoad_OnlyWhenChromeSettled()
    {
        Assert.False(GalleryStillSettledSignal.MayRestartBeginLoad(stillChromeSettled: false));
        Assert.True(GalleryStillSettledSignal.MayRestartBeginLoad(stillChromeSettled: true));
    }

    [Fact]
    public void SimulatedLoadCurrentAsync_RevisionSeesFullySetItem()
    {
        // Mirrors GalleryViewModel.LoadCurrentAsync UI order: chrome first,
        // StillRevision last. Consumer at revision signal must see settled still.
        GallerySurface surface = GallerySurface.None;
        var isImage = false;
        string? path = null;
        var canScrub = false;
        var scaling = ImageScaling.Fill;
        GalleryStillSettledSnapshot? atRevision = null;

        // Apply order (R11 end-of-block StillRevision):
        path = @"D:\sfw\glaze.png";
        surface = GallerySurface.Still;
        isImage = true;
        canScrub = false;
        scaling = ImageScaling.Fit;
        // StillRevision++ — capture as hosts do on PropertyChanged:
        atRevision = new GalleryStillSettledSnapshot(surface, isImage, path, canScrub, scaling);

        Assert.NotNull(atRevision);
        Assert.True(GalleryStillSettledSignal.IsSettledStill(atRevision.Value));
        Assert.Equal(GallerySurface.Still, atRevision.Value.Surface);
        Assert.True(atRevision.Value.IsImage);
        Assert.Equal(@"D:\sfw\glaze.png", atRevision.Value.CurrentPath);
        Assert.Equal(ImageScaling.Fit, atRevision.Value.Scaling);
        Assert.False(atRevision.Value.CanScrubGif);
    }

    [Fact]
    public void BumpBeforeSurface_WouldLeaveUnsetChrome_AtRevision()
    {
        // Documents the R10 regression: StillRevision before Surface → legacy
        // Bind sees Surface=None / IsImage=false.
        GallerySurface surface = GallerySurface.None;
        var isImage = false;
        string? path = @"D:\sfw\a.png";
        // Premature StillRevision:
        var premature = new GalleryStillSettledSnapshot(
            surface, isImage, path, CanScrubGif: false, Scaling: ImageScaling.Fit);
        Assert.False(GalleryStillSettledSignal.IsSettledStill(premature));
    }
}
