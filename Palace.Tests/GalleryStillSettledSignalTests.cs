using Palace.Helpers;
using Palace.Models;
using Xunit;

namespace Palace.Tests;

/// <summary>
/// Wimbly R12 — real <see cref="GalleryStillSettledApply.Commit"/> order
/// (same helper <c>GalleryViewModel.LoadCurrentAsync</c> uses).
/// </summary>
public sealed class GalleryStillSettledSignalTests
{
    private sealed class ApplyState
    {
        public bool StillChromeSettled = true;
        public GallerySurface Surface = GallerySurface.None;
        public bool IsImage;
        public string? CurrentPath;
        public bool CanScrubGif;
        public ImageScaling Scaling = ImageScaling.Fill;
        public int StillRevision;
    }

    private static void AssertRevisionHandlerSeesSettledStill(ApplyState s)
    {
        Assert.True(s.StillChromeSettled);
        Assert.Equal(GallerySurface.Still, s.Surface);
        Assert.True(s.IsImage);
        Assert.Equal(@"D:\sfw\glaze.png", s.CurrentPath);
        Assert.False(s.CanScrubGif);
        Assert.Equal(ImageScaling.Fit, s.Scaling);
        Assert.True(GalleryStillSettledSignal.MayRestartBeginLoad(s.StillChromeSettled));
    }

    [Fact]
    public void Commit_StillRevisionHandlerSeesFullySettledChrome()
    {
        var s = new ApplyState();
        var handlerRan = false;

        GalleryStillSettledApply.Commit(
            settled => s.StillChromeSettled = settled,
            () =>
            {
                s.CurrentPath = @"D:\sfw\glaze.png";
                s.Surface = GallerySurface.Still;
                s.IsImage = true;
                s.CanScrubGif = false;
                s.Scaling = ImageScaling.Fit;
            },
            () =>
            {
                s.StillRevision++;
                // PropertyChanged(StillRevision) equivalent — must see settled.
                AssertRevisionHandlerSeesSettledStill(s);
                handlerRan = true;
            });

        Assert.True(handlerRan);
        Assert.Equal(1, s.StillRevision);
        Assert.True(s.StillChromeSettled);
    }

    [Fact]
    public void SettledAfterBump_FailsRevisionHandlerAssertion()
    {
        // R11 bug: StillChromeSettled=true after StillRevision++ → handler sees false.
        var s = new ApplyState();
        s.StillChromeSettled = false;
        s.CurrentPath = @"D:\sfw\glaze.png";
        s.Surface = GallerySurface.Still;
        s.IsImage = true;
        s.CanScrubGif = false;
        s.Scaling = ImageScaling.Fit;
        s.StillRevision++;
        Assert.ThrowsAny<Exception>(() => AssertRevisionHandlerSeesSettledStill(s));
    }

    [Fact]
    public void R10BumpBeforeSurface_FailsRevisionHandlerAssertion()
    {
        // R10 bug: StillRevision before Surface → handler sees None / !IsImage.
        var s = new ApplyState { CurrentPath = @"D:\sfw\glaze.png", StillChromeSettled = true };
        s.StillRevision++;
        Assert.ThrowsAny<Exception>(() => AssertRevisionHandlerSeesSettledStill(s));
    }

    [Fact]
    public void MidApplyException_FinallyRestoresSettled()
    {
        var s = new ApplyState();
        Assert.Throws<InvalidOperationException>(() =>
            GalleryStillSettledApply.Commit(
                settled => s.StillChromeSettled = settled,
                () => throw new InvalidOperationException("mid-apply"),
                () => s.StillRevision++));

        Assert.True(s.StillChromeSettled);
        Assert.Equal(0, s.StillRevision);
    }

    [Fact]
    public void Restart_RequiresSettledChrome()
    {
        Assert.False(GalleryStillSettledSignal.MayRestartBeginLoad(stillChromeSettled: false));
        Assert.True(GalleryStillSettledSignal.MayRestartBeginLoad(stillChromeSettled: true));
    }
}
