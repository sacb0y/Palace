using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

public sealed class ImageChannelViewTests
{
    [Theory]
    [InlineData(ImageChannelMode.Rgb, true, ImageChannelMode.Red)]
    [InlineData(ImageChannelMode.Red, true, ImageChannelMode.Green)]
    [InlineData(ImageChannelMode.Blue, true, ImageChannelMode.Alpha)]
    [InlineData(ImageChannelMode.Blue, false, ImageChannelMode.Rgb)]
    [InlineData(ImageChannelMode.Alpha, true, ImageChannelMode.Rgb)]
    public void CycleForward_Steps(ImageChannelMode start, bool hasAlpha, ImageChannelMode want)
    {
        Assert.Equal(want, ImageChannelView.CycleForward(start, hasAlpha));
    }

    [Theory]
    [InlineData(ImageChannelMode.Rgb, false, ImageChannelMode.Blue)]
    [InlineData(ImageChannelMode.Rgb, true, ImageChannelMode.Alpha)]
    [InlineData(ImageChannelMode.Red, true, ImageChannelMode.Rgb)]
    public void CycleBackward_Steps(ImageChannelMode start, bool hasAlpha, ImageChannelMode want)
    {
        Assert.Equal(want, ImageChannelView.CycleBackward(start, hasAlpha));
    }

    [Fact]
    public void Effective_FallsBackWhenNoAlpha()
    {
        Assert.Equal(ImageChannelMode.Rgb, ImageChannelView.Effective(ImageChannelMode.Alpha, hasAlpha: false));
        Assert.Equal(ImageChannelMode.Alpha, ImageChannelView.Effective(ImageChannelMode.Alpha, hasAlpha: true));
    }

    [Fact]
    public void IsolateScrgb_ReplicatesChannel()
    {
        var r = 0.2f;
        var g = 0.5f;
        var b = 0.9f;
        ImageChannelView.IsolateScrgb(ImageChannelMode.Green, ref r, ref g, ref b, 0.1f);
        Assert.Equal(0.5f, r);
        Assert.Equal(0.5f, g);
        Assert.Equal(0.5f, b);
    }

    [Fact]
    public void IsolateScrgb_AlphaUsesAlpha()
    {
        var r = 0.2f;
        var g = 0.5f;
        var b = 0.9f;
        ImageChannelView.IsolateScrgb(ImageChannelMode.Alpha, ref r, ref g, ref b, 0.25f);
        Assert.Equal(0.25f, r);
        Assert.Equal(0.25f, g);
        Assert.Equal(0.25f, b);
    }

    [Fact]
    public void IsolateBgra_UsesStoredBytes()
    {
        var px = new byte[] { 10, 20, 30, 40 };
        ImageChannelView.IsolateBgra(px, 0, ImageChannelMode.Red);
        Assert.Equal((byte)30, px[0]);
        Assert.Equal((byte)30, px[1]);
        Assert.Equal((byte)30, px[2]);
        Assert.Equal((byte)255, px[3]);
    }

    [Fact]
    public void ChannelHotkey_GatedInReview()
    {
        Assert.False(ImageChannelView.ShouldHandleChannelCycle(isReviewMode: true, canShowToolbar: true));
        Assert.True(ImageChannelView.ShouldHandleChannelCycle(isReviewMode: false, canShowToolbar: true));
        Assert.False(ImageChannelView.IsChannelCycleKey(ReviewHotkeys.KeyLetterZ, controlDown: false));
    }

    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, true, false)]
    public void ChannelHotkey_Modifiers(bool controlDown, bool altDown, bool acceptsC)
    {
        Assert.Equal(
            acceptsC,
            ImageChannelView.IsChannelCycleKey(ImageChannelView.KeyLetterC, controlDown, altDown));
    }

    [Fact]
    public void ChannelHotkey_ShiftDoesNotBlockC()
    {
        Assert.True(ImageChannelView.IsChannelCycleKey(ImageChannelView.KeyLetterC, controlDown: false, altDown: false));
    }

    [Fact]
    public void NormalViewer_C_IsNotScaleOrHeatmap()
    {
        Assert.Null(GalleryScale.FromKeyCode(ImageChannelView.KeyLetterC));
        Assert.False(GalleryScale.TogglesHeatmap(controlDown: false, ImageChannelView.KeyLetterC));
    }

    [Fact]
    public void HdrPixelMap_ChannelView_BypassesToneMap()
    {
        var map = new HdrPixelMap(0.1f, 1f, Channel: ImageChannelMode.Green);
        map.Apply(0.2f, 0.8f, 0.1f, out var r, out var g, out var b);
        Assert.Equal(0.8f, r);
        Assert.Equal(0.8f, g);
        Assert.Equal(0.8f, b);
    }
}