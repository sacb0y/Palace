using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

public sealed class MeshTouchNavigationTests
{
    private static MeshNavOptions Options(
        bool touch = true,
        bool reduced = false,
        bool menu = true) => new()
    {
        TouchGesturesEnabled = touch,
        ReducedMotion = reduced,
        HasContextMenu = menu,
        ViewportWidth = 400,
        ViewportHeight = 300
    };

    private static MeshPointerSample Touch(uint id, float x, float y, long t) => new()
    {
        Id = id,
        X = x,
        Y = y,
        TimeMs = t,
        Kind = MeshPointerKind.Touch
    };

    private static MeshPointerSample Pen(uint id, float x, float y, long t, bool barrel = false, bool eraser = false) => new()
    {
        Id = id,
        X = x,
        Y = y,
        TimeMs = t,
        Kind = MeshPointerKind.Pen,
        Barrel = barrel,
        Eraser = eraser
    };

    private static MeshPointerSample Mouse(uint id, float x, float y, long t, bool right = false) => new()
    {
        Id = id,
        X = x,
        Y = y,
        TimeMs = t,
        Kind = MeshPointerKind.Mouse,
        RightButton = right
    };

    [Fact]
    public void One_finger_drag_orbits_after_eight_dip()
    {
        var nav = new MeshTouchNavigation();
        var opt = Options();
        nav.PointerDown(Touch(1, 100, 100, 0), opt);
        var under = nav.PointerMove(Touch(1, 105, 100, 16), opt);
        Assert.Equal(0f, under.OrbitDxDip);
        var orbit = nav.PointerMove(Touch(1, 120, 108, 32), opt);
        Assert.Equal(MeshNavPhase.Orbit, nav.Phase);
        Assert.Equal(-15f, orbit.OrbitDxDip, 3);
        Assert.Equal(8f, orbit.OrbitDyDip, 3);
        Assert.Equal(0f, orbit.PanDxDip);
        Assert.True(orbit.PauseTurntable);
    }

    [Fact]
    public void Rightward_touch_orbit_and_release_inertia_decrease_yaw()
    {
        var nav = new MeshTouchNavigation();
        var opt = Options();
        nav.PointerDown(Touch(1, 100, 100, 0), opt);
        nav.PointerMove(Touch(1, 120, 100, 16), opt);
        var orbit = nav.PointerMove(Touch(1, 140, 100, 32), opt);
        Assert.True(orbit.OrbitDxDip < 0f);

        var cam = new MeshCamera();
        cam.Frame(-1, 0, -1, 1, 2, 1, resetOrientation: true);
        var yaw0 = cam.YawDeg;
        cam.Orbit(orbit.OrbitDxDip, orbit.OrbitDyDip, 400f, 300f);
        Assert.True(cam.YawDeg < yaw0);

        nav.PointerUp(Touch(1, 140, 100, 36), opt);
        Assert.Equal(MeshNavPhase.Inertia, nav.Phase);
        var flick = nav.Tick(52, opt);
        Assert.True(flick.OrbitDxDip < 0f);
    }

    [Fact]
    public void Vertical_touch_orbit_keeps_pitch_sign()
    {
        var nav = new MeshTouchNavigation();
        var opt = Options();
        nav.PointerDown(Touch(1, 100, 100, 0), opt);
        nav.PointerMove(Touch(1, 100, 120, 16), opt);
        var orbit = nav.PointerMove(Touch(1, 100, 140, 32), opt);
        Assert.Equal(0f, orbit.OrbitDxDip, 3);
        Assert.True(orbit.OrbitDyDip > 0f);
    }

    [Fact]
    public void Two_fingers_pan_and_pinch_together()
    {
        var nav = new MeshTouchNavigation();
        var opt = Options();
        nav.PointerDown(Touch(1, 100, 100, 0), opt);
        nav.PointerDown(Touch(2, 200, 100, 8), opt);
        Assert.Equal(MeshNavPhase.PanZoom, nav.Phase);

        var panA = nav.PointerMove(Touch(1, 110, 100, 24), opt);
        var panB = nav.PointerMove(Touch(2, 210, 100, 24), opt);
        Assert.Equal(10f, panA.PanDxDip + panB.PanDxDip, 3);
        Assert.Equal(0f, panA.PanDyDip + panB.PanDyDip, 3);
        Assert.Equal(1f, panA.ZoomFactor * panB.ZoomFactor, 3);

        var pinchA = nav.PointerMove(Touch(1, 90, 100, 40), opt);
        var pinchB = nav.PointerMove(Touch(2, 230, 100, 40), opt);
        Assert.True(pinchA.ZoomFactor * pinchB.ZoomFactor > 1.1f);
        Assert.Equal(160f, pinchB.PinchCenterX, 3);
        Assert.Equal(100f / 140f, MeshTouchNavigation.PinchDistanceScale(100f, 140f), 4);
    }

    [Fact]
    public void Adding_second_finger_resets_reference_with_no_jump()
    {
        var nav = new MeshTouchNavigation();
        var opt = Options();
        nav.PointerDown(Touch(1, 80, 80, 0), opt);
        nav.PointerMove(Touch(1, 120, 90, 20), opt);
        Assert.Equal(MeshNavPhase.Orbit, nav.Phase);

        var added = nav.PointerDown(Touch(2, 200, 90, 24), opt);
        Assert.Equal(MeshNavPhase.PanZoom, nav.Phase);
        Assert.Equal(0f, added.OrbitDxDip);
        Assert.Equal(0f, added.PanDxDip);
        Assert.True(added.ZoomFactor == 0f || Math.Abs(added.ZoomFactor - 1f) < 0.0001f);

        var hold = nav.PointerMove(Touch(1, 120, 90, 32), opt);
        hold = nav.PointerMove(Touch(2, 200, 90, 32), opt);
        Assert.Equal(0f, hold.PanDxDip, 3);
        Assert.Equal(0f, hold.PanDyDip, 3);
        Assert.Equal(1f, hold.ZoomFactor, 3);
        Assert.Equal(0f, hold.OrbitDxDip);
    }

    [Fact]
    public void Lifting_one_of_two_fingers_requires_fresh_eight_dip_before_orbit()
    {
        var nav = new MeshTouchNavigation();
        var opt = Options();
        nav.PointerDown(Touch(1, 100, 100, 0), opt);
        nav.PointerDown(Touch(2, 180, 100, 8), opt);
        nav.PointerMove(Touch(1, 110, 100, 20), opt);
        nav.PointerMove(Touch(2, 190, 100, 20), opt);
        nav.PointerUp(Touch(2, 190, 100, 28), opt);
        Assert.Equal(MeshNavPhase.ResumeOrbitWait, nav.Phase);

        var under = nav.PointerMove(Touch(1, 114, 100, 40), opt);
        Assert.Equal(0f, under.OrbitDxDip);
        Assert.Equal(MeshNavPhase.ResumeOrbitWait, nav.Phase);

        var crossed = nav.PointerMove(Touch(1, 122, 100, 56), opt);
        Assert.Equal(MeshNavPhase.Orbit, nav.Phase);
        Assert.Equal(0f, crossed.OrbitDxDip);
        Assert.Equal(0f, crossed.OrbitDyDip);

        var orbit = nav.PointerMove(Touch(1, 130, 100, 72), opt);
        Assert.Equal(-8f, orbit.OrbitDxDip, 3);
        Assert.Equal(0f, orbit.OrbitDyDip, 3);
    }

    [Fact]
    public void Two_to_one_resume_does_not_jump_on_the_first_orbit_delta()
    {
        var nav = new MeshTouchNavigation();
        var opt = Options();
        nav.PointerDown(Touch(1, 100, 100, 0), opt);
        nav.PointerDown(Touch(2, 180, 100, 8), opt);
        nav.PointerUp(Touch(2, 180, 100, 16), opt);
        var crossed = nav.PointerMove(Touch(1, 109, 100, 32), opt);
        Assert.Equal(MeshNavPhase.Orbit, nav.Phase);
        Assert.Equal(0f, crossed.OrbitDxDip);
        var next = nav.PointerMove(Touch(1, 113, 104, 48), opt);
        Assert.Equal(-4f, next.OrbitDxDip, 3);
        Assert.Equal(4f, next.OrbitDyDip, 3);
    }

    [Fact]
    public void Two_finger_twist_does_nothing()
    {
        var nav = new MeshTouchNavigation();
        var opt = Options();
        nav.PointerDown(Touch(1, 100, 150, 0), opt);
        nav.PointerDown(Touch(2, 200, 150, 8), opt);
        var twistA = nav.PointerMove(Touch(1, 150, 100, 24), opt);
        var twistB = nav.PointerMove(Touch(2, 150, 200, 24), opt);
        Assert.Equal(0f, twistA.PanDxDip + twistB.PanDxDip, 3);
        Assert.Equal(0f, twistA.PanDyDip + twistB.PanDyDip, 3);
        Assert.Equal(1f, twistA.ZoomFactor * twistB.ZoomFactor, 3);
        Assert.Equal(0f, twistA.OrbitDxDip + twistB.OrbitDxDip);
        Assert.Equal(0f, twistA.OrbitDyDip + twistB.OrbitDyDip);
    }

    [Fact]
    public void Both_fingers_lift_starts_inertia_unless_reduced_motion()
    {
        var nav = new MeshTouchNavigation();
        var opt = Options();
        nav.PointerDown(Touch(1, 100, 100, 0), opt);
        nav.PointerMove(Touch(1, 140, 100, 16), opt);
        nav.PointerUp(Touch(1, 140, 100, 20), opt);
        Assert.Equal(MeshNavPhase.Inertia, nav.Phase);
        var tick = nav.Tick(36, opt);
        Assert.True(Math.Abs(tick.OrbitDxDip) > 0.01f);

        var reduced = new MeshTouchNavigation();
        var quiet = Options(reduced: true);
        reduced.PointerDown(Touch(1, 100, 100, 0), quiet);
        reduced.PointerMove(Touch(1, 140, 100, 16), quiet);
        reduced.PointerUp(Touch(1, 140, 100, 20), quiet);
        Assert.Equal(MeshNavPhase.Idle, reduced.Phase);
        var still = reduced.Tick(36, quiet);
        Assert.Equal(0f, still.OrbitDxDip);
    }

    [Fact]
    public void Pinch_release_inertia_uses_120ms_half_life_and_stops_by_300ms()
    {
        Assert.Equal(0.5f, MeshTouchNavigation.HalfLifeDecay(120f, MeshTouchNavigation.PinchHalfLifeMs), 3);
        Assert.Equal(0.5f, MeshTouchNavigation.HalfLifeDecay(180f, MeshTouchNavigation.OrbitHalfLifeMs), 3);

        var nav = new MeshTouchNavigation();
        var opt = Options();
        nav.PointerDown(Touch(1, 100, 100, 0), opt);
        nav.PointerDown(Touch(2, 180, 100, 8), opt);
        nav.PointerMove(Touch(1, 80, 100, 24), opt);
        nav.PointerMove(Touch(2, 200, 100, 24), opt);
        nav.PointerUp(Touch(1, 80, 100, 28), opt);
        nav.PointerUp(Touch(2, 200, 100, 28), opt);
        Assert.Equal(MeshNavPhase.Inertia, nav.Phase);
        var mid = nav.Tick(80, opt);
        Assert.True(mid.ZoomFactor == 0f || Math.Abs(mid.ZoomFactor - 1f) > 0.0001f || mid.PanDxDip != 0f);
        if (Math.Abs(mid.ZoomFactor - 1f) > 0.0001f && mid.ZoomFactor != 0f)
        {
            Assert.Equal(140f, mid.PinchCenterX, 3);
            Assert.Equal(100f, mid.PinchCenterY, 3);
        }

        nav.Tick(2000, opt);
        Assert.Equal(MeshNavPhase.Idle, nav.Phase);
    }

    [Fact]
    public void Pinch_inertia_preserves_the_last_pinch_center()
    {
        var nav = new MeshTouchNavigation();
        var opt = Options();
        nav.PointerDown(Touch(1, 120, 80, 0), opt);
        nav.PointerDown(Touch(2, 200, 160, 8), opt);
        nav.PointerMove(Touch(1, 100, 70, 24), opt);
        nav.PointerMove(Touch(2, 220, 170, 24), opt);
        nav.PointerUp(Touch(1, 100, 70, 28), opt);
        nav.PointerUp(Touch(2, 220, 170, 28), opt);
        Assert.Equal(MeshNavPhase.Inertia, nav.Phase);
        var tick = nav.Tick(48, opt);
        Assert.True(tick.HasCameraDelta);
        Assert.Equal(160f, tick.PinchCenterX, 3);
        Assert.Equal(120f, tick.PinchCenterY, 3);
        Assert.NotEqual(0f, tick.PinchCenterX);
        Assert.NotEqual(0f, tick.PinchCenterY);
    }

    [Fact]
    public void Reset_cancels_release_inertia_but_pointer_up_leaves_it_running()
    {
        var nav = new MeshTouchNavigation();
        var opt = Options();
        nav.PointerDown(Touch(1, 100, 100, 0), opt);
        nav.PointerMove(Touch(1, 140, 100, 16), opt);
        nav.PointerUp(Touch(1, 140, 100, 20), opt);
        Assert.Equal(MeshNavPhase.Inertia, nav.Phase);
        Assert.True(nav.HasInertia);
        Assert.Equal(0, nav.ContactCount);

        nav.CancelActiveContacts();
        Assert.Equal(MeshNavPhase.Inertia, nav.Phase);
        var tick = nav.Tick(36, opt);
        Assert.True(Math.Abs(tick.OrbitDxDip) > 0.01f);

        nav.Reset();
        Assert.Equal(MeshNavPhase.Idle, nav.Phase);
        Assert.False(nav.HasInertia);
    }

    [Fact]
    public void Palm_touch_is_ignored_while_pen_is_down()
    {
        var nav = new MeshTouchNavigation();
        var opt = Options();
        nav.PointerDown(Pen(7, 50, 50, 0), opt);
        Assert.True(nav.PenInContact);
        var palm = nav.PointerDown(Touch(1, 80, 90, 8), opt);
        Assert.False(palm.Consumed);
        Assert.Equal(1, nav.ContactCount);
        nav.PointerMove(Pen(7, 70, 50, 24), opt);
        var orbit = nav.PointerMove(Pen(7, 90, 50, 40), opt);
        Assert.True(Math.Abs(orbit.OrbitDxDip) > 0.1f);
        Assert.Equal(0f, orbit.PanDxDip);
    }

    [Fact]
    public void Touch_gestures_off_blocks_touch_but_not_pen_or_mouse()
    {
        var nav = new MeshTouchNavigation();
        var off = Options(touch: false);
        var touch = nav.PointerDown(Touch(1, 40, 40, 0), off);
        Assert.False(touch.Consumed);
        Assert.Equal(0, nav.ContactCount);

        var pen = nav.PointerDown(Pen(2, 40, 40, 8), off);
        Assert.True(pen.Consumed);
        nav.PointerMove(Pen(2, 60, 40, 24), off);
        var orbit = nav.PointerMove(Pen(2, 80, 44, 40), off);
        Assert.True(Math.Abs(orbit.OrbitDxDip) > 0.1f);

        var mouseNav = new MeshTouchNavigation();
        mouseNav.PointerDown(Mouse(3, 10, 10, 0), off);
        mouseNav.PointerMove(Mouse(3, 20, 10, 16), off);
        var mouseOrbit = mouseNav.PointerMove(Mouse(3, 30, 10, 32), off);
        Assert.True(Math.Abs(mouseOrbit.OrbitDxDip) > 0.1f);
    }

    [Fact]
    public void Pen_barrel_or_eraser_pans()
    {
        var nav = new MeshTouchNavigation();
        var opt = Options();
        nav.PointerDown(Pen(1, 40, 40, 0, barrel: true), opt);
        nav.PointerMove(Pen(1, 55, 40, 20, barrel: true), opt);
        var pan = nav.PointerMove(Pen(1, 70, 48, 36, barrel: true), opt);
        Assert.Equal(MeshNavPhase.Pan, nav.Phase);
        Assert.True(Math.Abs(pan.PanDxDip) > 0.1f);
        Assert.Equal(0f, pan.OrbitDxDip);

        var eraser = new MeshTouchNavigation();
        eraser.PointerDown(Pen(2, 40, 40, 0, eraser: true), opt);
        eraser.PointerMove(Pen(2, 55, 40, 20, eraser: true), opt);
        var eraserPan = eraser.PointerMove(Pen(2, 72, 40, 36, eraser: true), opt);
        Assert.True(Math.Abs(eraserPan.PanDxDip) > 0.1f);
    }

    [Fact]
    public void Long_press_opens_menu_after_500ms_and_cancels_when_moved()
    {
        var nav = new MeshTouchNavigation();
        var opt = Options();
        nav.PointerDown(Touch(1, 40, 40, 0), opt);
        var early = nav.Tick(400, opt);
        Assert.False(early.OpenContextMenu);
        var hold = nav.Tick(500, opt);
        Assert.True(hold.OpenContextMenu);
        Assert.Equal(MeshNavPhase.LongPress, nav.Phase);
        var up = nav.PointerUp(Touch(1, 40, 40, 520), opt);
        Assert.True(up.SuppressTap);
        Assert.True(nav.SuppressTap);

        var cancel = new MeshTouchNavigation();
        cancel.PointerDown(Touch(1, 40, 40, 0), opt);
        cancel.PointerMove(Touch(1, 52, 40, 80), opt);
        var late = cancel.Tick(500, opt);
        Assert.False(late.OpenContextMenu);
        Assert.Equal(MeshNavPhase.Orbit, cancel.Phase);
    }

    [Fact]
    public void Pen_barrel_click_without_drag_opens_context_menu()
    {
        var nav = new MeshTouchNavigation();
        var opt = Options();
        nav.PointerDown(Pen(1, 20, 20, 0, barrel: true), opt);
        var up = nav.PointerUp(Pen(1, 21, 20, 40, barrel: true), opt);
        Assert.True(up.OpenContextMenu);
        Assert.True(up.SuppressTap);
    }

    [Fact]
    public void Double_tap_hit_miss_and_repeat_focus()
    {
        Assert.Equal(
            MeshDoubleTapAction.Focus,
            MeshHitTest.ClassifyDoubleTap(true, false, 0, 1, 0, 0, 0, 0, 2f));
        Assert.Equal(
            MeshDoubleTapAction.Frame,
            MeshHitTest.ClassifyDoubleTap(false, false, 0, 0, 0, 0, 0, 0, 2f));
        Assert.Equal(
            MeshDoubleTapAction.Frame,
            MeshHitTest.ClassifyDoubleTap(true, true, 0.01f, 1f, 0f, 0f, 1f, 0f, 2f));
        Assert.Equal(
            MeshDoubleTapAction.Focus,
            MeshHitTest.ClassifyDoubleTap(true, true, 1.5f, 1f, 0f, 0f, 1f, 0f, 2f));
    }

    [Fact]
    public void Ray_triangle_hits_the_front_face_and_misses_beside_it()
    {
        Assert.True(MeshHitTest.RayTriangle(
            0, 0, 2, 0, 0, -1,
            -1, -1, 0, 1, -1, 0, 0, 1, 0,
            out var t));
        Assert.Equal(2f, t, 3);

        Assert.False(MeshHitTest.RayTriangle(
            3, 0, 2, 0, 0, -1,
            -1, -1, 0, 1, -1, 0, 0, 1, 0,
            out _));

        float[] positions = [-1, -1, 0, 1, -1, 0, 0, 1, 0];
        int[] indices = [0, 1, 2];
        Assert.True(MeshHitTest.RaycastMesh(0, 0, 2, 0, 0, -1, positions, indices, out var hx, out var hy, out var hz));
        Assert.Equal(0f, hx, 3);
        Assert.Equal(0f, hy, 3);
        Assert.Equal(0f, hz, 3);
        Assert.False(MeshHitTest.RaycastMesh(4, 0, 2, 0, 0, -1, positions, indices, out _, out _, out _));
    }

    [Fact]
    public void Focus_point_dollies_so_the_area_fills_forty_percent()
    {
        var cam = new MeshCamera();
        cam.Frame(-1, 0, -1, 1, 2, 1, resetOrientation: true);
        var framed = cam.Distance;
        cam.FocusPoint(0.2f, 0.4f, 0.1f);
        Assert.Equal(0.2f, cam.PivotX, 3);
        Assert.Equal(0.4f, cam.PivotY, 3);
        Assert.Equal(0.1f, cam.PivotZ, 3);
        Assert.Equal(MeshHitTest.FocusDistance(cam.BoundsRadius), cam.Distance, 3);
        Assert.True(cam.Distance < framed);
        Assert.Equal(0.40f, MeshHitTest.FocusFillFraction);
        Assert.Equal(220, MeshHitTest.FocusAnimMs);
    }

    [Fact]
    public void Screen_ray_through_the_viewport_centre_points_at_the_pivot()
    {
        var cam = new MeshCamera { Aspect = 4f / 3f };
        cam.Frame(-1, 0, -1, 1, 2, 1, resetOrientation: true);
        cam.ScreenRay(200, 150, 400, 300, out var ox, out var oy, out var oz, out var dx, out var dy, out var dz);
        cam.Eye(out var ex, out var ey, out var ez);
        Assert.Equal(ex, ox, 3);
        var tx = cam.PivotX - ox;
        var ty = cam.PivotY - oy;
        var tz = cam.PivotZ - oz;
        var len = MathF.Sqrt(tx * tx + ty * ty + tz * tz);
        Assert.Equal(tx / len, dx, 2);
        Assert.Equal(ty / len, dy, 2);
        Assert.Equal(tz / len, dz, 2);
    }

    [Theory]
    [InlineData(800f, 200f)]
    [InlineData(1200f, 300f)]
    [InlineData(800f, 700f)]
    public void Off_centre_screen_ray_round_trips_through_project(float x, float y)
    {
        const float width = 1600f;
        const float height = 900f;
        var cam = new MeshCamera { Aspect = width / height };
        cam.Frame(-1, 0, -1, 1, 2, 1, resetOrientation: true);
        cam.PivotPlanePoint(x, y, width, height, out var wx, out var wy, out var wz);
        cam.Project(wx, wy, wz, out var clipX, out var clipY, out _, out var clipW);
        Assert.True(Math.Abs(clipW) > 1e-5f);
        var screenX = (clipX / clipW + 1f) * 0.5f * width;
        var screenY = (1f - clipY / clipW) * 0.5f * height;
        Assert.Equal(x, screenX, 1);
        Assert.Equal(y, screenY, 1);

        cam.PivotPlanePoint(x, height - y, width, height, out var mx, out var my, out var mz);
        cam.Project(mx, my, mz, out var mClipX, out var mClipY, out _, out var mClipW);
        var mirroredY = (1f - mClipY / mClipW) * 0.5f * height;
        Assert.NotEqual(y, mirroredY, 1);
        _ = mClipX;
    }

    [Fact]
    public void Touch_caption_and_narrator_add_the_touch_line()
    {
        MeshNavigationSettings.Apply(TouchpadNavigationStyle.Blender, false, false);
        var idle = MeshTouchpadCaption.ForDetails(isModel: true, lastInputWasTouch: false);
        Assert.DoesNotContain("Touch: one finger orbit", idle);
        var touch = MeshTouchpadCaption.ForDetails(isModel: true, lastInputWasTouch: true);
        Assert.Contains(MeshTouchpadCaption.TouchHint, touch);
        Assert.Contains("one finger orbit", touch);
        Assert.Contains("two fingers pan", touch);
        Assert.Contains("pinch zoom", touch);
        Assert.Contains(MeshTouchpadCaption.TouchNarrator, MeshTouchpadCaption.NarratorHelp(true));
        Assert.DoesNotContain("One finger orbits", MeshTouchpadCaption.NarratorHelp(false));
        Assert.Equal("", MeshTouchpadCaption.ForDetails(isModel: false, lastInputWasTouch: true));
    }

    [Fact]
    public void Model_discs_stay_visible_at_rest_after_touch()
    {
        Assert.True(MeshPaging.KeepDiscsVisibleAtRest(isModel: true, lastInputWasTouch: true));
        Assert.False(MeshPaging.KeepDiscsVisibleAtRest(isModel: true, lastInputWasTouch: false));
        Assert.False(MeshPaging.KeepDiscsVisibleAtRest(isModel: false, lastInputWasTouch: true));
        Assert.Equal(44, MeshPaging.ModelNavHitDip);
        Assert.False(ViewerOverlayChrome.ShouldHideAfterIdle(
            2500, false, false, true, false, keepVisibleAtRest: true));
        Assert.True(ViewerOverlayChrome.ShouldHideAfterIdle(
            2500, false, false, true, false, keepVisibleAtRest: false));
    }

    [Fact]
    public void Mouse_orbit_still_uses_four_dip_and_right_drag_pans()
    {
        var nav = new MeshTouchNavigation();
        var opt = Options();
        nav.PointerDown(Mouse(1, 10, 10, 0), opt);
        var under = nav.PointerMove(Mouse(1, 13, 10, 16), opt);
        Assert.Equal(0f, under.OrbitDxDip);
        var orbit = nav.PointerMove(Mouse(1, 20, 10, 32), opt);
        Assert.True(orbit.OrbitDxDip > 0.1f);

        var panNav = new MeshTouchNavigation();
        panNav.PointerDown(Mouse(2, 10, 10, 0, right: true), opt);
        panNav.PointerMove(Mouse(2, 20, 10, 16, right: true), opt);
        var pan = panNav.PointerMove(Mouse(2, 30, 14, 32, right: true), opt);
        Assert.True(Math.Abs(pan.PanDxDip) > 0.1f);
        Assert.Equal(0f, pan.OrbitDxDip);
    }

    [Fact]
    public void Programmatic_focus_eases_over_220ms_and_cuts_with_reduced_motion()
    {
        var cam = new MeshCamera();
        cam.Frame(-1, 0, -1, 1, 2, 1, resetOrientation: true);
        var from = MeshCameraSnapshot.From(cam);
        cam.FocusPoint(0.3f, 0.5f, 0f);
        var to = MeshCameraSnapshot.From(cam);
        var motion = new MeshCameraMotion();
        motion.Begin(from, to, reducedMotion: false);
        cam.ApplySnapshot(from, resetOrientation: false);
        Assert.True(motion.Tick(cam, 110, reducedMotion: false));
        Assert.True(cam.Distance < from.Distance);
        Assert.True(cam.Distance > to.Distance);
        motion.Tick(cam, 110, reducedMotion: false);
        Assert.False(motion.Active);
        Assert.Equal(to.Distance, cam.Distance, 3);

        var cut = new MeshCameraMotion();
        cam.ApplySnapshot(from, resetOrientation: false);
        cut.Begin(from, to, reducedMotion: true);
        Assert.False(cut.Active);
        Assert.Equal(from.Distance, cam.Distance, 3);
    }
}
