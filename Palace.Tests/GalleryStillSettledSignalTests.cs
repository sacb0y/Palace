using Palace.Helpers;
using Palace.Models;
using Xunit;

namespace Palace.Tests;

/// <summary>
/// Wimbly R13 — StillRevision handler over production
/// <see cref="GalleryStillChromeApply"/> (same code <c>GalleryViewModel</c> uses).
/// </summary>
public sealed class GalleryStillSettledSignalTests
{
    private const string StillPath = @"D:\sfw\glaze.png";

    private static void AssertSettledStillAtRevision(
        bool stillChromeSettled,
        GalleryStillChromeSnapshot chrome)
    {
        Assert.True(stillChromeSettled);
        Assert.Equal(GallerySurface.Still, chrome.Surface);
        Assert.True(chrome.IsImage);
        Assert.Equal(StillPath, chrome.CurrentPath);
        Assert.False(chrome.CanScrubGif);
        Assert.Equal(ImageScaling.Fit, chrome.Scaling);
    }

    [Fact]
    public void NoneToStill_RevisionHandlerSeesProductionChrome()
    {
        var settled = true;
        var revision = 0;
        GalleryStillChromeSnapshot applied = default;
        var handlerRan = false;

        // Prior: empty / None (same ForEmpty VM uses).
        _ = GalleryStillChromeApply.ForEmpty();

        GalleryStillSettledApply.Commit(
            s => settled = s,
            () =>
            {
                applied = GalleryStillChromeApply.ForItem(
                    AssetKind.Image,
                    playableVideo: false,
                    itemPath: StillPath,
                    stillPath: StillPath,
                    previewUrl: null,
                    gifCanScrub: false,
                    gifFrameCount: 0,
                    priorScaling: ImageScaling.Fill,
                    keepZoomBetweenImages: false,
                    defaultZoomMode: ImageScaling.Fit);
            },
            () =>
            {
                revision++;
                AssertSettledStillAtRevision(settled, applied);
                handlerRan = true;
            });

        Assert.True(handlerRan);
        Assert.Equal(1, revision);
        Assert.True(settled);
    }

    [Fact]
    public void GifToStill_RevisionHandlerSeesProductionChrome()
    {
        var settled = true;
        var revision = 0;
        GalleryStillChromeSnapshot applied = default;

        // Prior GIF still chrome (scrub on).
        var gifChrome = GalleryStillChromeApply.ForItem(
            AssetKind.Image,
            playableVideo: false,
            itemPath: @"D:\sfw\anim.gif",
            stillPath: @"D:\sfw\anim.gif",
            previewUrl: null,
            gifCanScrub: true,
            gifFrameCount: 12,
            priorScaling: ImageScaling.Fit,
            keepZoomBetweenImages: false,
            defaultZoomMode: ImageScaling.Fit);
        Assert.True(gifChrome.CanScrubGif);
        Assert.Equal(GallerySurface.Still, gifChrome.Surface);

        GalleryStillSettledApply.Commit(
            s => settled = s,
            () =>
            {
                applied = GalleryStillChromeApply.ForItem(
                    AssetKind.Image,
                    playableVideo: false,
                    itemPath: StillPath,
                    stillPath: StillPath,
                    previewUrl: null,
                    gifCanScrub: false,
                    gifFrameCount: 0,
                    priorScaling: gifChrome.Scaling,
                    keepZoomBetweenImages: false,
                    defaultZoomMode: ImageScaling.Fit);
            },
            () =>
            {
                revision++;
                AssertSettledStillAtRevision(settled, applied);
            });

        Assert.Equal(1, revision);
        Assert.False(applied.CanScrubGif);
        Assert.Equal(StillPath, applied.CurrentPath);
    }

    [Fact]
    public void MidApplyException_FinallyRestoresSettledWithoutRevision()
    {
        var settled = true;
        var revision = 0;
        Assert.Throws<InvalidOperationException>(() =>
            GalleryStillSettledApply.Commit(
                s => settled = s,
                () => throw new InvalidOperationException("mid-apply"),
                () => revision++));

        Assert.True(settled);
        Assert.Equal(0, revision);
    }
}
