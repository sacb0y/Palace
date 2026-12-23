using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

public sealed class MeshNavigationTests
{
    [Fact]
    public void Touchpad_scroll_orbit_uses_point_four_degrees_per_dip()
    {
        var cam = new MeshCamera();
        cam.Frame(-1, 0, -1, 1, 2, 1, resetOrientation: true);
        var yaw0 = cam.YawDeg;
        cam.OrbitTouchpadScroll(10f, 0f, invertDirection: false);
        Assert.Equal(yaw0 - 4f, cam.YawDeg, 2);
    }

    [Fact]
    public void Invert_orbit_flips_touchpad_scroll_direction()
    {
        var cam = new MeshCamera();
        cam.Frame(-1, 0, -1, 1, 2, 1, resetOrientation: true);
        var yaw0 = cam.YawDeg;
        cam.OrbitTouchpadScroll(10f, 0f, invertDirection: true);
        Assert.Equal(yaw0 + 4f, cam.YawDeg, 2);
    }

    [Fact]
    public void Wheel_classifier_treats_multiples_of_120_as_mouse_wheel()
    {
        Assert.False(MeshWheelInput.IsTouchpadScroll(120, pointerIsTouchPad: false, hasHorizontalComponent: false, controlDown: false));
        Assert.False(MeshWheelInput.IsTouchpadScroll(-240, pointerIsTouchPad: false, hasHorizontalComponent: false, controlDown: false));
    }

    [Fact]
    public void Wheel_classifier_treats_small_deltas_as_touchpad()
    {
        Assert.True(MeshWheelInput.IsTouchpadScroll(30, pointerIsTouchPad: false, hasHorizontalComponent: false, controlDown: false));
    }

    [Fact]
    public void Ctrl_wheel_is_pinch_zoom_on_touchpad()
    {
        Assert.True(MeshWheelInput.IsTouchpadScroll(120, pointerIsTouchPad: false, hasHorizontalComponent: false, controlDown: true));
    }

    [Fact]
    public void Touchpad_caption_blender_default()
    {
        MeshNavigationSettings.Apply(TouchpadNavigationStyle.Blender, false, false);
        var text = MeshTouchpadCaption.ForDetails(isModel: true);
        Assert.Contains("two fingers orbit", text);
        Assert.Contains("pinch zoom", text);
    }

    [Fact]
    public void Touchpad_caption_classic()
    {
        MeshNavigationSettings.Apply(TouchpadNavigationStyle.Classic, false, false);
        var text = MeshTouchpadCaption.ForDetails(isModel: true);
        Assert.Contains("drag orbit", text);
        Assert.Contains("two fingers zoom", text);
    }

    [Fact]
    public void Inline_open_closes_mesh_window_by_policy()
    {
        Assert.Equal(
            Mesh3dSlotPolicy.OpenInlineWhileWindow.CloseWindowOpenInlineResetView,
            Mesh3dSlotPolicy.ResolveOpenInlineWhileWindow(meshWindowOpen: true));
    }

    [Fact]
    public void Camera_snapshot_round_trip()
    {
        var cam = new MeshCamera();
        cam.Frame(-1, 0, -1, 1, 2, 1, resetOrientation: true);
        cam.Orbit(40f, 10f, 400f, 300f);
        var snap = MeshCameraSnapshot.From(cam);
        var other = new MeshCamera();
        other.Frame(-5, 0, -5, 5, 4, 5, resetOrientation: true);
        other.ApplySnapshot(snap, resetOrientation: false);
        Assert.Equal(snap.YawDeg, other.YawDeg, 2);
        Assert.Equal(snap.PitchDeg, other.PitchDeg, 2);
        Assert.Equal(snap.Distance, other.Distance, 3);
    }
}