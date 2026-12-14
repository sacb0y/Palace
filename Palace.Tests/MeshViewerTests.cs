using Palace.Helpers;
using Palace.Models;
using Xunit;

namespace Palace.Tests;

public sealed class MeshViewerTests
{
    [Fact]
    public void Orbit_yaw_is_360_degrees_across_the_viewport_width()
    {
        var cam = new MeshCamera();
        cam.Frame(-1, 0, -1, 1, 2, 1, resetOrientation: true);
        var before = cam.YawDeg;
        cam.Orbit(100f, 0f, 200f, 400f);
        Assert.Equal(before + 180f, cam.YawDeg, 3);
    }

    [Fact]
    public void Orbit_pitch_clamps_to_89_degrees()
    {
        var cam = new MeshCamera();
        cam.Frame(-1, 0, -1, 1, 2, 1, resetOrientation: true);
        cam.Orbit(0f, 10000f, 400f, 100f);
        Assert.Equal(89f, cam.PitchDeg, 3);
        cam.Orbit(0f, -20000f, 400f, 100f);
        Assert.Equal(-89f, cam.PitchDeg, 3);
    }

    [Fact]
    public void Wheel_zoom_changes_distance_by_ten_percent_per_notch()
    {
        var cam = new MeshCamera();
        cam.Frame(-1, 0, -1, 1, 2, 1, resetOrientation: true);
        var before = cam.Distance;
        cam.ZoomNotches(1f);
        Assert.Equal(before / 1.1f, cam.Distance, 4);
    }

    [Fact]
    public void Zoom_stops_at_the_near_and_far_dolly_limits()
    {
        var cam = new MeshCamera();
        cam.Frame(-1, 0, -1, 1, 2, 1, resetOrientation: true);
        cam.ZoomNotches(200f);
        Assert.Equal(cam.MinDistance, cam.Distance, 4);
        cam.ZoomNotches(-400f);
        Assert.Equal(cam.MaxDistance, cam.Distance, 4);
    }

    [Fact]
    public void Turntable_pauses_on_input_and_resumes_only_when_toggled()
    {
        var table = new MeshTurntable();
        Assert.Equal(MeshTurntableState.Off, table.State);
        table.Toggle();
        Assert.Equal(MeshTurntableState.Running, table.State);
        Assert.Equal(12f, table.Advance(1f), 3);
        table.PauseFromUser();
        Assert.Equal(MeshTurntableState.Paused, table.State);
        Assert.Equal(0f, table.Advance(1f));
        table.Toggle();
        Assert.Equal(MeshTurntableState.Running, table.State);
        table.Toggle();
        Assert.Equal(MeshTurntableState.Off, table.State);
    }

    [Fact]
    public void Models_page_with_arrows_and_page_keys_and_do_not_swipe()
    {
        Assert.False(MeshPaging.AllowsSwipePaging(GallerySurface.Mesh));
        Assert.True(MeshPaging.AllowsSwipePaging(GallerySurface.Still));
        Assert.True(MeshPaging.PagesWithKey(GallerySurface.Mesh, 0x27, shiftDown: false));
        Assert.True(MeshPaging.PagesWithKey(GallerySurface.Mesh, 0x22, shiftDown: false));
        Assert.False(MeshPaging.PagesWithKey(GallerySurface.Mesh, 0x25, shiftDown: true));
        Assert.Equal(-1, MeshPaging.PageDelta(0x21));
        Assert.Equal(44, MeshPaging.ModelNavHitDip);
    }

    [Fact]
    public void Gpu_slot_refuses_a_second_live_presenter()
    {
        MeshGpuSlot.Release(MeshGpuSlot.Still);
        MeshGpuSlot.Release(MeshGpuSlot.Mesh);
        Assert.True(MeshGpuSlot.TryClaim(MeshGpuSlot.Still));
        Assert.False(MeshGpuSlot.TryClaim(MeshGpuSlot.Mesh));
        MeshGpuSlot.Release(MeshGpuSlot.Still);
        Assert.True(MeshGpuSlot.TryClaim(MeshGpuSlot.Mesh));
        MeshGpuSlot.Release(MeshGpuSlot.Mesh);
        Assert.Null(MeshGpuSlot.Owner);
    }

    [Fact]
    public void Phase1_background_defaults_keep_hdri_modes_unavailable()
    {
        Assert.True(MeshBackground.AvailableInPhase1(MeshBackgroundMode.ThemeGradient));
        Assert.False(MeshBackground.AvailableInPhase1(MeshBackgroundMode.Hdri));
        Assert.Equal(MeshBackgroundMode.ThemeGradient, MeshBackground.ClampPhase1(MeshBackgroundMode.BlurredHdri));
    }
}
