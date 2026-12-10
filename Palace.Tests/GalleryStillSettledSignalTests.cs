using Palace.Helpers;
using Palace.Models;
using Xunit;

namespace Palace.Tests;

/// <summary>
/// Wimbly R13/R14 — StillRevision handler over production
/// <see cref="GalleryStillChromeApply"/> (same code <c>GalleryViewModel</c> uses).
/// </summary>
public sealed class GalleryStillSettledSignalTests
{
    private const string StillPath = @"D:\sfw\glaze.png";
    private const string GifPath = @"D:\sfw\anim.gif";

    private static void AssertSettledStillAtRevision(
        bool stillChromeSettled,
        GalleryStillChromeSnapshot chrome)
    {
        Assert.True(stillChromeSettled);
        Assert.Equal(GallerySurface.Still, chrome.Surface);
        Assert.True(chrome.IsImage);
        Assert.Equal(StillPath, chrome.CurrentPath);
        Assert.Equal(ImageScaling.Fit, chrome.Scaling);
    }

    [Fact]
    public void NoneToStill_RevisionHandlerSeesProductionChrome()
    {
        var settled = true;
        var revision = 0;
        GalleryStillChromeSnapshot applied = default;
        var handlerRan = false;

        // Prior: empty / None (same ForEmpty VM uses) — assert fields, not discard.
        var empty = GalleryStillChromeApply.ForEmpty();
        Assert.Equal(GallerySurface.None, empty.Surface);
        Assert.False(empty.IsImage);
        Assert.Null(empty.CurrentPath);

        GalleryStillSettledApply.Commit(
            s => settled = s,
            () =>
            {
                Assert.False(settled); // mid-apply: Commit set settled false first
                applied = GalleryStillChromeApply.ForItem(
                    AssetKind.Image,
                    playableVideo: false,
                    itemPath: StillPath,
                    stillPath: StillPath,
                    previewUrl: null,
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

        var gifChrome = GalleryStillChromeApply.ForItem(
            AssetKind.Image,
            playableVideo: false,
            itemPath: GifPath,
            stillPath: GifPath,
            previewUrl: null,
            priorScaling: ImageScaling.Fit,
            keepZoomBetweenImages: false,
            defaultZoomMode: ImageScaling.Fit);
        Assert.Equal(GallerySurface.Still, gifChrome.Surface);
        Assert.Equal(GifPath, gifChrome.CurrentPath);

        GalleryStillSettledApply.Commit(
            s => settled = s,
            () =>
            {
                Assert.False(settled);
                applied = GalleryStillChromeApply.ForItem(
                    AssetKind.Image,
                    playableVideo: false,
                    itemPath: StillPath,
                    stillPath: StillPath,
                    previewUrl: null,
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
        Assert.Equal(StillPath, applied.CurrentPath);
        Assert.NotEqual(gifChrome.CurrentPath, applied.CurrentPath);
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
