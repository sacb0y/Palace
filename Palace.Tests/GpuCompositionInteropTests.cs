using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

public sealed class GpuCompositionInteropTests
{
    [Fact]
    public void WinUI3_compositor_interop_guid_is_not_UWP()
    {
        Assert.Equal(new Guid("FAB19398-6D19-4D8A-B752-8F096C396069"), GpuCompositionInterop.CompositorInteropIid);
        Assert.NotEqual(GpuCompositionInterop.CompositorInteropIid, GpuCompositionInterop.UwpCompositorInteropIid);
        Assert.Equal(new Guid("25297D5C-3AD4-4C9C-B5CF-E36A38512330"), GpuCompositionInterop.UwpCompositorInteropIid);
    }

    [Fact]
    public void WinUI3_create_graphics_device_slot_is_three_not_UWP_five()
    {
        Assert.Equal(3, GpuCompositionInterop.CompositorCreateGraphicsDeviceSlot);
        Assert.Equal(5, GpuCompositionInterop.UwpCompositorCreateGraphicsDeviceSlot);
        Assert.NotEqual(
            GpuCompositionInterop.CompositorCreateGraphicsDeviceSlot,
            GpuCompositionInterop.UwpCompositorCreateGraphicsDeviceSlot);
    }

    [Fact]
    public void WinUI3_drawing_surface_interop_guid_is_not_UWP()
    {
        Assert.Equal(new Guid("2D6355C2-AD57-4EAE-92E4-4C3EFF65D578"), GpuCompositionInterop.DrawingSurfaceInteropIid);
        Assert.NotEqual(GpuCompositionInterop.DrawingSurfaceInteropIid, GpuCompositionInterop.UwpDrawingSurfaceInteropIid);
        Assert.Equal(new Guid("FD04E6E3-FE0C-4C3C-AB19-A07601A576EE"), GpuCompositionInterop.UwpDrawingSurfaceInteropIid);
    }

    [Fact]
    public void WinUI3_drawing_surface_vtable_slots_match_composition_abi()
    {
        Assert.Equal(3, GpuCompositionInterop.SurfaceBeginDrawSlot);
        Assert.Equal(4, GpuCompositionInterop.SurfaceEndDrawSlot);
        Assert.Equal(5, GpuCompositionInterop.SurfaceResizeSlot);
    }
}