using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

public sealed class ImageChannelAlphaTests
{
    [Fact]
    public void GifExt_AssumesAlphaPossible()
    {
        Assert.True(ImageChannelAlpha.ProbeBytes([], ".gif"));
    }

    [Fact]
    public void JpegProbe_False()
    {
        Assert.False(ImageChannelAlpha.ProbeBytes([0xFF, 0xD8, 0xFF], ".jpg"));
    }
}