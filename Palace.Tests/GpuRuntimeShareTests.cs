using System.Runtime.InteropServices;
using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

public sealed class GpuRuntimeShareTests
{
    [WindowsMeshFact]
    public void Still_and_mesh_hosts_share_one_device_cookie()
    {
        Assert.True(SmoothPresenterNative.IsAvailable, "palace_gpu.dll must load on Windows CI.");
        Assert.True(MeshPresenterNative.IsAvailable, "palace_gpu.dll must load on Windows CI.");

        var still = SmoothPresenterNative.CreateHost();
        Assert.NotEqual(0, still);
        try
        {
            var afterStill = Cookie();
            Assert.NotEqual(0UL, afterStill);

            var mesh = MeshPresenterNative.Create();
            Assert.NotEqual(0, mesh);
            try
            {
                Assert.Equal(afterStill, Cookie());
            }
            finally
            {
                MeshPresenterNative.Destroy(mesh);
            }

            Assert.Equal(afterStill, Cookie());
        }
        finally
        {
            SmoothPresenterNative.DestroyHost(still);
        }
    }

    [DllImport("palace_gpu", CallingConvention = CallingConvention.Cdecl, EntryPoint = "psg_device_cookie")]
    private static extern ulong Cookie();
}
