using Palace.Helpers;
using Palace.Models;
using Xunit;

namespace Palace.Tests;

public sealed class SmoothStillGateTests
{
    [Fact]
    public void ImageStill_HostsSmooth()
    {
        Assert.True(SmoothStillGate.ShouldHostStill(
            GallerySurface.Still, AssetKind.Image, isCloudOrOnlinePreview: false));
        Assert.False(SmoothStillGate.ShouldBindLegacyStill(
            GallerySurface.Still, AssetKind.Image, isCloudOrOnlinePreview: false));
    }

    [Fact]
    public void Gif_StaysLegacy()
    {
        Assert.False(SmoothStillGate.ShouldHostStill(
            GallerySurface.Still, AssetKind.Gif, isCloudOrOnlinePreview: false));
        Assert.True(SmoothStillGate.ShouldBindLegacyStill(
            GallerySurface.Still, AssetKind.Gif, isCloudOrOnlinePreview: false));
    }

    [Fact]
    public void CloudOrOnlinePreview_StaysLegacy()
    {
        Assert.False(SmoothStillGate.ShouldHostStill(
            GallerySurface.Still, AssetKind.Image, isCloudOrOnlinePreview: true));
        Assert.True(SmoothStillGate.ShouldBindLegacyStill(
            GallerySurface.Still, AssetKind.Image, isCloudOrOnlinePreview: true));
    }

    [Fact]
    public void ForceLegacy_DecodeFail_StaysLegacy()
    {
        Assert.False(SmoothStillGate.ShouldHostStill(
            GallerySurface.Still, AssetKind.Image, isCloudOrOnlinePreview: false, forceLegacy: true));
        Assert.True(SmoothStillGate.ShouldBindLegacyStill(
            GallerySurface.Still, AssetKind.Image, isCloudOrOnlinePreview: false, forceLegacy: true));
    }

    [Fact]
    public void VideoMeshNone_DoNotHost()
    {
        Assert.False(SmoothStillGate.ShouldHostStill(
            GallerySurface.Video, AssetKind.Video, isCloudOrOnlinePreview: false));
        Assert.False(SmoothStillGate.ShouldHostStill(
            GallerySurface.Mesh, AssetKind.Model3D, isCloudOrOnlinePreview: false));
        Assert.False(SmoothStillGate.ShouldHostStill(
            GallerySurface.None, AssetKind.Other, isCloudOrOnlinePreview: false));
        Assert.False(SmoothStillGate.ShouldBindLegacyStill(
            GallerySurface.Video, AssetKind.Video, isCloudOrOnlinePreview: false));
    }
}
