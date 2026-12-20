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

    [WindowsMeshFact]
    public void Lost_device_rebuilds_after_only_one_presenter_is_destroyed()
    {
        Assert.True(SmoothPresenterNative.IsAvailable, "palace_gpu.dll must load on Windows CI.");
        Assert.True(MeshPresenterNative.IsAvailable, "palace_gpu.dll must load on Windows CI.");

        var still = SmoothPresenterNative.CreateHost();
        var mesh = MeshPresenterNative.Create();
        Assert.NotEqual(0, still);
        Assert.NotEqual(0, mesh);
        try
        {
            var before = Cookie();
            Assert.NotEqual(0UL, before);
            var removed = SmoothPresenterNative.DebugRemoveDevice(still);
            if (removed != SmoothPresenterNative.StatusCode.DeviceLost)
            {
                MarkLost();
            }

            Assert.True(DeviceLost());
            MeshPresenterNative.Destroy(mesh);
            mesh = 0;

            var rebuilt = MeshPresenterNative.Create();
            Assert.NotEqual(0, rebuilt);
            try
            {
                var after = Cookie();
                Assert.NotEqual(0UL, after);
                Assert.NotEqual(before, after);
            }
            finally
            {
                MeshPresenterNative.Destroy(rebuilt);
            }
        }
        finally
        {
            if (mesh != 0)
            {
                MeshPresenterNative.Destroy(mesh);
            }

            SmoothPresenterNative.DestroyHost(still);
        }
    }

    [WindowsMeshFact]
    public void Ensure_then_lost_release_returns_the_runtime_ref_count()
    {
        Assert.True(SmoothPresenterNative.IsAvailable, "palace_gpu.dll must load on Windows CI.");
        var before = RefCount();
        Assert.Equal(0, Ensure());
        try
        {
            MarkLost();
            Assert.True(DeviceLost());
        }
        finally
        {
            Release();
        }

        Assert.Equal(before, RefCount());
    }

    [DllImport("palace_gpu", CallingConvention = CallingConvention.Cdecl, EntryPoint = "psg_device_cookie")]
    private static extern ulong Cookie();

    [DllImport("palace_gpu", CallingConvention = CallingConvention.Cdecl, EntryPoint = "psg_mark_lost")]
    private static extern void MarkLost();

    [DllImport("palace_gpu", CallingConvention = CallingConvention.Cdecl, EntryPoint = "psg_device_lost")]
    private static extern int DeviceLostNative();

    [DllImport("palace_gpu", CallingConvention = CallingConvention.Cdecl, EntryPoint = "psg_ensure")]
    private static extern int Ensure();

    [DllImport("palace_gpu", CallingConvention = CallingConvention.Cdecl, EntryPoint = "psg_release")]
    private static extern void Release();

    [DllImport("palace_gpu", CallingConvention = CallingConvention.Cdecl, EntryPoint = "psg_ref_count")]
    private static extern int RefCount();

    private static bool DeviceLost() => DeviceLostNative() != 0;
}
