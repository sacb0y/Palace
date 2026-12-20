using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

public sealed class GpuCompositionPolicyTests
{
    [Fact]
    public void Surface_stays_unavailable_when_gpu_init_fails_or_the_device_is_lost()
    {
        Assert.False(GpuCompositionPolicy.CanCreateSurface(deviceReady: false, deviceLost: false, d3d11Device: 1));
        Assert.False(GpuCompositionPolicy.CanCreateSurface(deviceReady: true, deviceLost: true, d3d11Device: 1));
        Assert.False(GpuCompositionPolicy.CanCreateSurface(deviceReady: true, deviceLost: false, d3d11Device: 0));
        Assert.True(GpuCompositionPolicy.CanCreateSurface(deviceReady: true, deviceLost: false, d3d11Device: 4));
        Assert.True(GpuCompositionPolicy.ShouldRecreate(wasReady: true, deviceLost: true));
        Assert.False(GpuCompositionPolicy.ShouldRecreate(wasReady: true, deviceLost: false));
        Assert.Equal(1, GpuCompositionPolicy.AlphaModePremultiplied);
    }
}
