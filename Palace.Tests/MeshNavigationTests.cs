using Palace.Helpers;
using Palace.Models;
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
    public void Wheel_classifier_mouse_uses_zoom_unless_touchpad_or_ctrl()
    {
        Assert.False(MeshWheelInput.IsTouchpadScroll(pointerIsTouchPad: false, controlDown: false));
        Assert.True(MeshWheelInput.IsTouchpadScroll(pointerIsTouchPad: true, controlDown: false));
        Assert.True(MeshWheelInput.IsTouchpadScroll(pointerIsTouchPad: false, controlDown: true));
    }

    [Fact]
    public void Wheel_zoom_positive_notch_zooms_in()
    {
        var cam = new MeshCamera();
        cam.Frame(-1, 0, -1, 1, 2, 1, resetOrientation: true);
        var d0 = cam.Distance;
        cam.ZoomNotches(1f);
        Assert.True(cam.Distance < d0);
        cam.ZoomNotches(-1f);
        Assert.Equal(d0, cam.Distance, 3);
    }

    [Fact]
    public void Touchpad_vertical_scroll_keeps_signed_pitch()
    {
        var cam = new MeshCamera();
        cam.Frame(-1, 0, -1, 1, 2, 1, resetOrientation: true);
        var pitch0 = cam.PitchDeg;
        const float scrollDip = 12f;
        var v = -scrollDip;
        cam.OrbitTouchpadScroll(0f, v, invertDirection: false);
        var camDrag = new MeshCamera();
        camDrag.Frame(-1, 0, -1, 1, 2, 1, resetOrientation: true);
        var pitchDrag0 = camDrag.PitchDeg;
        camDrag.Orbit(0f, -40f, 400f, 300f);
        var dragDelta = camDrag.PitchDeg - pitchDrag0;
        var scrollDelta = cam.PitchDeg - pitch0;
        Assert.True(scrollDelta != 0);
        Assert.True(Math.Sign(scrollDelta) == Math.Sign(dragDelta));
        cam.OrbitTouchpadScroll(0f, -v, invertDirection: false);
        Assert.Equal(pitch0, cam.PitchDeg, 2);
    }

    [Fact]
    public void Same_path_reload_after_handoff_preserves_camera()
    {
        var cam = new MeshCamera();
        cam.Frame(-1, 0, -1, 1, 2, 1, resetOrientation: true);
        cam.Orbit(50f, -30f, 400f, 300f);
        var snap = MeshCameraSnapshot.From(cam);

        var state = new MeshModelViewState();
        const string path = @"C:\models\hero.fbx";
        Assert.False(state.ShowModel(path, snap, deviceLive: false, loadInFlight: false, surfaceLoaded: true));
        Assert.False(state.ShouldResetOrientationOnFrame);
        state.OnHandoffAppliedAfterFrame();

        Assert.True(state.ShowModel(path, cameraHandoff: null, deviceLive: true, loadInFlight: false, surfaceLoaded: true));
        Assert.False(state.ShouldResetOrientationOnFrame);

        var afterReload = new MeshCamera();
        afterReload.Frame(-1, 0, -1, 1, 2, 1, resetOrientation: state.ShouldResetOrientationOnFrame);
        afterReload.ApplySnapshot(snap, resetOrientation: false);
        Assert.Equal(snap.YawDeg, afterReload.YawDeg, 2);
        Assert.Equal(snap.PitchDeg, afterReload.PitchDeg, 2);
        Assert.Equal(snap.Distance, afterReload.Distance, 3);
    }

    [Fact]
    public void Hand_off_before_surface_loaded_survives_same_path_still_revision()
    {
        var cam = new MeshCamera();
        cam.Frame(-1, 0, -1, 1, 2, 1, resetOrientation: true);
        cam.Orbit(12f, -8f, 400f, 300f);
        var snap = MeshCameraSnapshot.From(cam);

        var state = new MeshModelViewState();
        const string path = @"C:\models\hero.fbx";
        Assert.False(state.ShowModel(path, snap, deviceLive: false, loadInFlight: false, surfaceLoaded: false));
        Assert.True(state.ShowModel(path, null, deviceLive: false, loadInFlight: false, surfaceLoaded: false));
        Assert.NotNull(state.PendingHandoff);
        Assert.False(state.ShouldResetOrientationOnFrame);

        var applied = new MeshCamera();
        applied.Frame(-1, 0, -1, 1, 2, 1, resetOrientation: false);
        if (state.PendingHandoff is not { } pendingHandoff)
        {
            throw new InvalidOperationException("expected pending hand-off");
        }

        applied.ApplySnapshot(pendingHandoff, resetOrientation: false);
        Assert.Equal(snap.YawDeg, applied.YawDeg, 2);
        Assert.Equal(snap.PitchDeg, applied.PitchDeg, 2);
    }

    [Fact]
    public void Stale_pending_handoff_after_release_allows_same_path_retry()
    {
        var state = new MeshModelViewState();
        const string path = @"C:\models\hero.fbx";
        Assert.False(state.ShowModel(path, MeshCameraSnapshot.From(new MeshCamera()), deviceLive: false, loadInFlight: false, surfaceLoaded: true));
        Assert.NotNull(state.PendingHandoff);

        state.ResetHandoffState();
        Assert.Null(state.PendingHandoff);
        Assert.False(state.ShowModel(path, cameraHandoff: null, deviceLive: false, loadInFlight: false, surfaceLoaded: true));
    }

    [Fact]
    public void Mesh_load_refcount_stays_in_flight_until_last_completes()
    {
        var loads = new MeshLoadRefCount();
        loads.Enter();
        loads.Enter();
        Assert.True(loads.InFlight);
        loads.Exit();
        Assert.True(loads.InFlight);
        loads.Exit();
        Assert.False(loads.InFlight);
    }

    [Fact]
    public void Pending_handoff_skips_reload_while_load_in_flight_or_before_surface_loaded()
    {
        var state = new MeshModelViewState();
        const string path = @"C:\models\hero.fbx";
        var snap = MeshCameraSnapshot.From(new MeshCamera());
        Assert.False(state.ShowModel(path, snap, deviceLive: false, loadInFlight: false, surfaceLoaded: true));
        Assert.True(state.ShowModel(path, null, deviceLive: false, loadInFlight: true, surfaceLoaded: true));
        Assert.False(state.ShowModel(path, null, deviceLive: false, loadInFlight: false, surfaceLoaded: true));
    }

    [Fact]
    public void Different_model_path_resets_view()
    {
        var state = new MeshModelViewState();
        state.OnHandoffAppliedAfterFrame();
        Assert.False(state.ShowModel(@"C:\other.fbx", cameraHandoff: null, deviceLive: true, loadInFlight: false, surfaceLoaded: true));
        Assert.True(state.ShouldResetOrientationOnFrame);
        Assert.False(state.PreserveCameraOnSamePathReload);
    }

    [Fact]
    public void Pop_out_hands_off_only_when_inline_shows_same_model_path()
    {
        Assert.Equal(
            Mesh3dSlotPolicy.PopOutFromInline.HandOffToWindow,
            Mesh3dSlotPolicy.ResolvePopOut(inlineOpen: true, sameModelInline: true));
        Assert.Equal(
            Mesh3dSlotPolicy.PopOutFromInline.WindowAlreadyShowingOther,
            Mesh3dSlotPolicy.ResolvePopOut(inlineOpen: true, sameModelInline: false));
        Assert.Equal(
            Mesh3dSlotPolicy.PopOutFromInline.WindowAlreadyShowingOther,
            Mesh3dSlotPolicy.ResolvePopOut(inlineOpen: false, sameModelInline: true));
    }

    [Fact]
    public void Pop_out_hand_off_uses_start_item_before_gallery_surface_loads()
    {
        const string path = @"C:\models\hero.fbx";
        Assert.True(Mesh3dSlotPolicy.ShouldHandOffPopOutFromInline(
            inlineOverlayOpen: true,
            inlineOverlayPath: path,
            popOutItemKind: AssetKind.Model3D,
            popOutItemPath: path));
        Assert.False(Mesh3dSlotPolicy.ShouldHandOffPopOutFromInline(
            true, path, AssetKind.Image, @"C:\still.png"));
        Assert.False(Mesh3dSlotPolicy.ShouldHandOffPopOutFromInline(
            true, path, AssetKind.Model3D, @"C:\other.fbx"));
        Assert.False(Mesh3dSlotPolicy.ShouldHandOffPopOutFromInline(
            false, path, AssetKind.Model3D, path));
        Assert.False(Mesh3dSlotPolicy.ShouldHandOffPopOutFromInline(
            true, null, AssetKind.Model3D, path));
    }

    [Fact]
    public void Ctrl_wheel_is_pinch_zoom_on_touchpad()
    {
        Assert.True(MeshWheelInput.IsTouchpadScroll(pointerIsTouchPad: false, controlDown: true));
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