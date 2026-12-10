using Palace.Helpers;
using Palace.Models;
using Xunit;

namespace Palace.Tests;

public sealed class SmoothStillGateTests
{
    [Fact]
    public void SettingOff_NeverHostsSmooth()
    {
        Assert.False(SmoothStillGate.ShouldHostStill(false, GallerySurface.Still, AssetKind.Image));
        Assert.True(SmoothStillGate.ShouldBindLegacyStill(false, GallerySurface.Still, AssetKind.Image));
        Assert.True(SmoothStillGate.ShouldBindLegacyStill(false, GallerySurface.Still, AssetKind.Gif));
    }

    [Fact]
    public void SettingOn_HostsStillImagesOnly()
    {
        Assert.True(SmoothStillGate.ShouldHostStill(true, GallerySurface.Still, AssetKind.Image));
        Assert.False(SmoothStillGate.ShouldBindLegacyStill(true, GallerySurface.Still, AssetKind.Image));

        Assert.False(SmoothStillGate.ShouldHostStill(true, GallerySurface.Still, AssetKind.Gif));
        Assert.True(SmoothStillGate.ShouldBindLegacyStill(true, GallerySurface.Still, AssetKind.Gif));

        Assert.False(SmoothStillGate.ShouldHostStill(true, GallerySurface.Video, AssetKind.Video));
        Assert.False(SmoothStillGate.ShouldHostStill(true, GallerySurface.Mesh, AssetKind.Model3D));
        Assert.False(SmoothStillGate.ShouldHostStill(true, GallerySurface.None, AssetKind.Other));
    }
}
