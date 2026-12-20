using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

public sealed class GpuMosaicNativeTests
{
    [WindowsMeshFact]
    public void Mosaic_renderer_shares_the_live_gpu_device_cookie()
    {
        Assert.True(GpuMosaicNative.IsAvailable, "palace_gpu.dll must load on Windows CI.");
        Assert.Equal(0, GpuMosaicNative.Create(out var handle));
        Assert.NotEqual(0, handle);
        try
        {
            var mosaic = GpuMosaicNative.DeviceCookie(handle);
            var shared = GpuMosaicNative.SharedCookie();
            Assert.NotEqual(0UL, mosaic);
            Assert.Equal(shared, mosaic);
        }
        finally
        {
            GpuMosaicNative.Destroy(handle);
        }
    }
}
