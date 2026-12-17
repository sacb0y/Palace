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
    public void Missing_texture_names_follow_a_colon()
    {
        Assert.Equal("1", MeshDetailsFormat.Textures(1, 0, null));
        Assert.Equal("1 · ⚠ 1 missing: missing_albedo.png", MeshDetailsFormat.Textures(1, 1, "missing_albedo.png"));
    }

    [Fact]
    public void Geometry_bounds_stay_together_with_non_breaking_spaces()
    {
        var text = MeshDetailsFormat.Geometry(12, 8, 1, 1f, 2f, 0.5f);
        Assert.Equal("12 triangles · 8 vertices · 1 meshes · 1\u00A0×\u00A02\u00A0×\u00A00.5\u00A0m", text);
        Assert.DoesNotContain(" × ", text);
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
        Assert.True(MeshTurntableChrome.IsChecked(MeshTurntableState.Paused));
        Assert.Equal(0.6, MeshTurntableChrome.Opacity(MeshTurntableState.Paused));
        Assert.Equal(1.0, MeshTurntableChrome.Opacity(MeshTurntableState.Running));
        table.Toggle();
        table.PauseFromUser();
        table.Toggle();
        Assert.Equal(MeshTurntableState.Running, table.State);
        Assert.True(MeshTurntableChrome.IsChecked(table.State));
        Assert.Equal(1.0, MeshTurntableChrome.Opacity(table.State));
        Assert.Equal("Turntable (T)", MeshTurntableChrome.Tooltip(table.State, true));
        table.OnReset();
        Assert.Equal(MeshTurntableState.Paused, table.State);
        Assert.Equal("Turntable (T) · paused", MeshTurntableChrome.Tooltip(table.State, true));
    }

    [Fact]
    public void Empty_or_non_fbx_model_uses_the_failed_placeholder()
    {
        Assert.Equal("Couldn't open this model", MeshPlaceholder.ForPath("empty.gltf"));
        var empty = Path.Combine(Path.GetTempPath(), "palace-empty-" + Guid.NewGuid().ToString("N") + ".gltf");
        File.WriteAllBytes(empty, []);
        try
        {
            Assert.Equal("Couldn't open this model", MeshPlaceholder.ForPath(empty));
        }
        finally
        {
            File.Delete(empty);
        }

        Assert.Equal("This model has no mesh to preview", MeshPlaceholder.ForLoadError(6, "This model has no mesh to preview"));
        Assert.Equal("Couldn't open this model", MeshPlaceholder.ForLoadError(6, "Couldn't open this model: file is empty"));
    }

    [Fact]
    public void Camera_projects_the_pivot_to_screen_centre_with_x_right_and_y_up()
    {
        var cam = new MeshCamera();
        cam.Frame(-1, 0, -1, 1, 2, 1, resetOrientation: true);
        cam.OrbitDegrees(-MeshCamera.DefaultYawDeg, -MeshCamera.DefaultPitchDeg);
        cam.Project(cam.PivotX, cam.PivotY, cam.PivotZ, out var cx, out var cy, out var cz, out var cw);
        Assert.True(cw > 0f);
        Assert.InRange(cz / cw, 0f, 1f);
        Assert.InRange(cx / cw, -0.001f, 0.001f);
        Assert.InRange(cy / cw, -0.001f, 0.001f);

        cam.Project(cam.PivotX + 0.25f, cam.PivotY, cam.PivotZ, out var rx, out _, out _, out var rw);
        Assert.True(rx / rw > 0f);
        cam.Project(cam.PivotX, cam.PivotY + 0.25f, cam.PivotZ, out _, out var uy, out _, out var uw);
        Assert.True(uy / uw > 0f);
    }

    [Fact]
    public void Gpu_slot_refuses_a_second_claim_and_ignores_a_foreign_token()
    {
        var still = MeshGpuSlot.TryClaim(MeshGpuSlot.Still);
        Assert.NotEqual(0, still);
        Assert.Equal(0, MeshGpuSlot.TryClaim(MeshGpuSlot.Still));
        Assert.Equal(0, MeshGpuSlot.TryClaim(MeshGpuSlot.Mesh));
        MeshGpuSlot.Release(MeshGpuSlot.Still, still + 1);
        Assert.Equal(MeshGpuSlot.Still, MeshGpuSlot.Owner);
        Assert.Equal(still, MeshGpuSlot.TryClaim(MeshGpuSlot.Still, still));
        MeshGpuSlot.Release(MeshGpuSlot.Still, still);
        Assert.Null(MeshGpuSlot.Owner);
    }

    [Fact]
    public void Gpu_slot_lets_the_holder_reclaim_and_refuses_a_second_claim_of_the_same_kind()
    {
        var older = MeshGpuSlot.TryClaim(MeshGpuSlot.Still);
        Assert.NotEqual(0, older);
        Assert.Equal(0, MeshGpuSlot.TryClaim(MeshGpuSlot.Still));
        Assert.Equal(older, MeshGpuSlot.TryClaim(MeshGpuSlot.Still, older));
        MeshGpuSlot.Release(MeshGpuSlot.Still, older + 7);
        Assert.Equal(MeshGpuSlot.Still, MeshGpuSlot.Owner);
        MeshGpuSlot.Release(MeshGpuSlot.Still, older);
        Assert.Null(MeshGpuSlot.Owner);
        var newer = MeshGpuSlot.TryClaim(MeshGpuSlot.Still);
        Assert.NotEqual(0, newer);
        Assert.NotEqual(older, newer);
        MeshGpuSlot.Release(MeshGpuSlot.Still, newer);
        Assert.Null(MeshGpuSlot.Owner);
    }

    [Fact]
    public void Gpu_slot_reentry_refuses_a_wrong_token_or_a_wrong_owner()
    {
        var held = MeshGpuSlot.TryClaim(MeshGpuSlot.Mesh);
        Assert.NotEqual(0, held);
        Assert.Equal(0, MeshGpuSlot.TryClaim(MeshGpuSlot.Mesh, held + 1));
        Assert.Equal(0, MeshGpuSlot.TryClaim(MeshGpuSlot.Still, held));
        Assert.Equal(held, MeshGpuSlot.TryClaim(MeshGpuSlot.Mesh, held));
        Assert.Equal(MeshGpuSlot.Mesh, MeshGpuSlot.Owner);
        MeshGpuSlot.Release(MeshGpuSlot.Mesh, held);
        Assert.Null(MeshGpuSlot.Owner);
    }

    [Theory]
    [InlineData(true, "next.fbx", true, true)]
    [InlineData(true, "next.glb", true, false)]
    [InlineData(false, "next.fbx", true, false)]
    [InlineData(true, "", true, false)]
    [InlineData(true, "next.fbx", false, false)]
    [InlineData(true, "NEXT.FBX", true, true)]
    public void Live_device_stays_only_for_a_healthy_fbx_with_the_dll_present(
        bool deviceLive,
        string nextPath,
        bool dllAvailable,
        bool keeps)
    {
        Assert.Equal(keeps, MeshDeviceReuse.KeepsLiveDevice(deviceLive, nextPath, dllAvailable));
    }

    [Fact]
    public void Attach_device_lost_maps_to_recovery_and_other_failures_do_not()
    {
        Assert.True(MeshAttachResult.NeedsDeviceRecovery(5));
        Assert.False(MeshAttachResult.NeedsDeviceRecovery(0));
        Assert.False(MeshAttachResult.NeedsDeviceRecovery(7));
        Assert.False(MeshAttachResult.NeedsDeviceRecovery(6));
    }

    [Fact]
    public void Theme_gradient_follows_the_app_theme()
    {
        var light = MeshBackground.ThemeGradient(appThemeIsLight: true);
        Assert.Equal("#5A6270", light.TopHex);
        Assert.Equal("#23272F", light.BottomHex);
        var dark = MeshBackground.ThemeGradient(appThemeIsLight: false);
        Assert.Equal("#2C3550", dark.TopHex);
        Assert.Equal("#0B0E16", dark.BottomHex);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Waiting_client_keeps_the_slot_after_its_load_starts(bool stillFirst)
    {
        var holder = MeshGpuSlot.TryClaim(MeshGpuSlot.Mesh);
        Assert.NotEqual(0, holder);
        var client = new MeshSlotClient();
        client.BeginWait();
        var stillToken = 0;
        void Still()
        {
            if (stillToken == 0 && MeshGpuSlot.Owner is null)
            {
                stillToken = MeshGpuSlot.TryClaim(MeshGpuSlot.Still);
            }
        }

        void Waiter()
        {
            if (!client.OnReleased())
            {
                return;
            }

            Assert.False(client.Waiting);
            _ = client.PrepareLoad(nativeExists: false, deviceLive: false, "model.fbx", dllAvailable: true, out _);
            client.ClaimForLoad();
        }

        if (stillFirst)
        {
            MeshGpuSlot.Released += Still;
            MeshGpuSlot.Released += Waiter;
        }
        else
        {
            MeshGpuSlot.Released += Waiter;
            MeshGpuSlot.Released += Still;
        }

        try
        {
            MeshGpuSlot.Release(MeshGpuSlot.Mesh, holder);
            Assert.NotEqual(0, client.Token);
            Assert.Equal(client.Token, MeshGpuSlot.TryClaim(MeshGpuSlot.Mesh, client.Token));
            Assert.Equal(MeshGpuSlot.Mesh, MeshGpuSlot.Owner);
            Assert.Equal(0, stillToken);
            Assert.Equal(0, MeshGpuSlot.MeshWaiters);
            Assert.Equal(0, MeshGpuSlot.TryClaim(MeshGpuSlot.Still));
        }
        finally
        {
            MeshGpuSlot.Released -= Still;
            MeshGpuSlot.Released -= Waiter;
            client.ReleaseSlot();
            if (stillToken != 0)
            {
                MeshGpuSlot.Release(MeshGpuSlot.Still, stillToken);
            }

            if (MeshGpuSlot.Owner == MeshGpuSlot.Mesh)
            {
                MeshGpuSlot.Release(MeshGpuSlot.Mesh, holder);
            }
        }
    }

    [Fact]
    public void Two_waiting_clients_leave_no_waiter_after_one_claim_is_refused()
    {
        var holder = MeshGpuSlot.TryClaim(MeshGpuSlot.Mesh);
        Assert.NotEqual(0, holder);
        var first = new MeshSlotClient();
        var second = new MeshSlotClient();
        first.BeginWait();
        second.BeginWait();
        void OnReleased()
        {
            if (first.OnReleased())
            {
                first.PrepareLoad(false, false, "first.fbx", true, out _);
                first.ClaimForLoad();
            }

            if (second.OnReleased())
            {
                second.PrepareLoad(false, false, "second.fbx", true, out _);
                second.ClaimForLoad();
            }
        }

        MeshGpuSlot.Released += OnReleased;
        try
        {
            MeshGpuSlot.Release(MeshGpuSlot.Mesh, holder);
            Assert.True(first.Token != 0 || second.Token != 0);
            Assert.True(first.Waiting || second.Waiting);
            first.ReleaseSlot();
            second.ReleaseSlot();
            Assert.Equal(0, MeshGpuSlot.MeshWaiters);
            var still = MeshGpuSlot.TryClaim(MeshGpuSlot.Still);
            Assert.NotEqual(0, still);
            MeshGpuSlot.Release(MeshGpuSlot.Still, still);
        }
        finally
        {
            MeshGpuSlot.Released -= OnReleased;
            first.ReleaseSlot();
            second.ReleaseSlot();
        }

        Assert.Null(MeshGpuSlot.Owner);
        Assert.Equal(0, MeshGpuSlot.MeshWaiters);
    }

    [Fact]
    public void Refused_waiter_claim_stays_registered_without_a_second_wait()
    {
        var holder = MeshGpuSlot.TryClaim(MeshGpuSlot.Mesh);
        Assert.NotEqual(0, holder);
        var client = new MeshSlotClient();
        client.BeginWait();
        try
        {
            Assert.False(client.OnReleased());
            Assert.True(client.Waiting);
            Assert.Equal(1, MeshGpuSlot.MeshWaiters);
            Assert.Equal(0, client.Token);
        }
        finally
        {
            client.ReleaseSlot();
            MeshGpuSlot.Release(MeshGpuSlot.Mesh, holder);
        }

        Assert.Equal(0, MeshGpuSlot.MeshWaiters);
    }

    [Fact]
    public void Unhealthy_device_keeps_the_slot_token_through_prepare()
    {
        var client = new MeshSlotClient();
        Assert.True(client.ClaimForLoad());
        var token = client.Token;
        Assert.NotEqual(0, token);
        try
        {
            Assert.True(client.PrepareLoad(nativeExists: true, deviceLive: false, "model.fbx", dllAvailable: true, out var keep));
            Assert.False(keep);
            Assert.Equal(token, client.Token);
            Assert.Equal(MeshGpuSlot.Mesh, MeshGpuSlot.Owner);
            Assert.Equal(0, MeshGpuSlot.TryClaim(MeshGpuSlot.Still));
        }
        finally
        {
            client.ReleaseSlot();
        }

        Assert.Null(MeshGpuSlot.Owner);
    }

    [Fact]
    public void Release_while_waiting_drops_the_wait_and_lets_a_still_claim()
    {
        var holder = MeshGpuSlot.TryClaim(MeshGpuSlot.Mesh);
        Assert.NotEqual(0, holder);
        var client = new MeshSlotClient();
        client.BeginWait();
        MeshGpuSlot.Release(MeshGpuSlot.Mesh, holder);
        var stillToken = 0;
        void Still()
        {
            if (MeshGpuSlot.Owner is null)
            {
                stillToken = MeshGpuSlot.TryClaim(MeshGpuSlot.Still);
            }
        }

        MeshGpuSlot.Released += Still;
        try
        {
            client.ReleaseSlot();
            Assert.False(client.Waiting);
            Assert.Equal(0, MeshGpuSlot.MeshWaiters);
            Assert.NotEqual(0, stillToken);
            Assert.Equal(MeshGpuSlot.Still, MeshGpuSlot.Owner);
        }
        finally
        {
            MeshGpuSlot.Released -= Still;
            client.ReleaseSlot();
            if (stillToken != 0)
            {
                MeshGpuSlot.Release(MeshGpuSlot.Still, stillToken);
            }
        }
    }

    [Fact]
    public void Refused_load_claim_registers_a_wait_until_the_client_leaves()
    {
        var holder = MeshGpuSlot.TryClaim(MeshGpuSlot.Mesh);
        Assert.NotEqual(0, holder);
        var client = new MeshSlotClient();
        try
        {
            Assert.False(client.ClaimForLoad());
            Assert.True(client.Waiting);
            Assert.Equal(1, MeshGpuSlot.MeshWaiters);
            MeshGpuSlot.Release(MeshGpuSlot.Mesh, holder);
            Assert.Equal(0, MeshGpuSlot.TryClaim(MeshGpuSlot.Still));
            client.ReleaseSlot();
            Assert.Equal(0, MeshGpuSlot.MeshWaiters);
            var still = MeshGpuSlot.TryClaim(MeshGpuSlot.Still);
            Assert.NotEqual(0, still);
            MeshGpuSlot.Release(MeshGpuSlot.Still, still);
        }
        finally
        {
            client.ReleaseSlot();
            if (MeshGpuSlot.Owner == MeshGpuSlot.Mesh)
            {
                MeshGpuSlot.Release(MeshGpuSlot.Mesh, holder);
            }
        }
    }

    [Fact]
    public void Prepare_while_waiting_cancels_the_wait()
    {
        var client = new MeshSlotClient();
        client.BeginWait();
        Assert.True(client.Waiting);
        Assert.Equal(1, MeshGpuSlot.MeshWaiters);
        try
        {
            _ = client.PrepareLoad(nativeExists: false, deviceLive: false, "model.fbx", dllAvailable: true, out _);
            Assert.False(client.Waiting);
            Assert.Equal(0, MeshGpuSlot.MeshWaiters);
        }
        finally
        {
            client.ReleaseSlot();
        }
    }

    [Fact]
    public void Successful_waiter_claim_clears_the_waiting_flag()
    {
        var holder = MeshGpuSlot.TryClaim(MeshGpuSlot.Mesh);
        Assert.NotEqual(0, holder);
        var client = new MeshSlotClient();
        client.BeginWait();
        try
        {
            MeshGpuSlot.Release(MeshGpuSlot.Mesh, holder);
            Assert.True(client.OnReleased());
            Assert.False(client.Waiting);
            Assert.NotEqual(0, client.Token);
            Assert.Equal(0, MeshGpuSlot.MeshWaiters);
        }
        finally
        {
            client.ReleaseSlot();
            if (MeshGpuSlot.Owner == MeshGpuSlot.Mesh)
            {
                MeshGpuSlot.Release(MeshGpuSlot.Mesh, holder);
            }
        }
    }

    [Theory]
    [InlineData("next.fbx", true, false, true)]
    [InlineData("next.png", true, true, false)]
    [InlineData("next.fbx", false, true, false)]
    public void Live_device_prepare_keeps_fbx_and_drops_png_or_a_missing_dll(
        string nextPath,
        bool dllAvailable,
        bool dropsNative,
        bool keepDevice)
    {
        var client = new MeshSlotClient();
        Assert.True(client.ClaimForLoad());
        try
        {
            var drop = client.PrepareLoad(
                nativeExists: true,
                deviceLive: true,
                nextPath,
                dllAvailable,
                out var keep);
            Assert.Equal(dropsNative, drop);
            Assert.Equal(keepDevice, keep);
            Assert.NotEqual(0, client.Token);
            Assert.Equal(MeshGpuSlot.Mesh, MeshGpuSlot.Owner);
        }
        finally
        {
            client.ReleaseSlot();
        }
    }

    [Fact]
    public void Empty_model_details_hide_the_model_section()
    {
        Assert.False(MeshDetailsPolicy.ShowsSection(true, ""));
        Assert.False(MeshDetailsPolicy.ShowsSection(true, null));
        Assert.False(MeshDetailsPolicy.ShowsSection(false, "12 triangles"));
        Assert.True(MeshDetailsPolicy.ShowsSection(true, "12 triangles"));
    }

    [Fact]
    public void Waiting_client_leaving_lets_a_still_claim()
    {
        var holder = MeshGpuSlot.TryClaim(MeshGpuSlot.Mesh);
        Assert.NotEqual(0, holder);
        var client = new MeshSlotClient();
        client.BeginWait();
        MeshGpuSlot.Release(MeshGpuSlot.Mesh, holder);
        var stillToken = 0;
        void Still()
        {
            if (MeshGpuSlot.Owner is null)
            {
                stillToken = MeshGpuSlot.TryClaim(MeshGpuSlot.Still);
            }
        }

        MeshGpuSlot.Released += Still;
        try
        {
            client.ReleaseSlot();
            Assert.NotEqual(0, stillToken);
            Assert.Equal(MeshGpuSlot.Still, MeshGpuSlot.Owner);
            Assert.Equal(0, MeshGpuSlot.MeshWaiters);
        }
        finally
        {
            MeshGpuSlot.Released -= Still;
            client.ReleaseSlot();
            if (stillToken != 0)
            {
                MeshGpuSlot.Release(MeshGpuSlot.Still, stillToken);
            }
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Waiting_mesh_claims_the_released_slot_before_a_still_handler(bool stillFirst)
    {
        var mesh = MeshGpuSlot.TryClaim(MeshGpuSlot.Mesh);
        Assert.NotEqual(0, mesh);
        MeshGpuSlot.WaitForMesh();
        var waiterToken = 0;
        var stillToken = 0;
        void Waiter()
        {
            waiterToken = MeshGpuSlot.ClaimWaitingMesh();
        }

        void Still()
        {
            stillToken = MeshGpuSlot.TryClaim(MeshGpuSlot.Still);
        }

        if (stillFirst)
        {
            MeshGpuSlot.Released += Still;
            MeshGpuSlot.Released += Waiter;
        }
        else
        {
            MeshGpuSlot.Released += Waiter;
            MeshGpuSlot.Released += Still;
        }

        try
        {
            MeshGpuSlot.Release(MeshGpuSlot.Mesh, mesh);
            Assert.NotEqual(0, waiterToken);
            Assert.Equal(0, stillToken);
            Assert.Equal(MeshGpuSlot.Mesh, MeshGpuSlot.Owner);
        }
        finally
        {
            MeshGpuSlot.Released -= Still;
            MeshGpuSlot.Released -= Waiter;
            if (waiterToken != 0)
            {
                MeshGpuSlot.Release(MeshGpuSlot.Mesh, waiterToken);
            }

            if (stillToken != 0)
            {
                MeshGpuSlot.Release(MeshGpuSlot.Still, stillToken);
            }

            if (MeshGpuSlot.MeshWaiters > 0)
            {
                MeshGpuSlot.CancelMeshWait();
            }
        }
    }

    [Fact]
    public void Last_waiter_cancel_notifies_a_still_handler_to_claim()
    {
        var mesh = MeshGpuSlot.TryClaim(MeshGpuSlot.Mesh);
        Assert.NotEqual(0, mesh);
        MeshGpuSlot.WaitForMesh();
        MeshGpuSlot.Release(MeshGpuSlot.Mesh, mesh);
        var stillToken = 0;
        void Still()
        {
            if (MeshGpuSlot.Owner is null)
            {
                stillToken = MeshGpuSlot.TryClaim(MeshGpuSlot.Still);
            }
        }

        MeshGpuSlot.Released += Still;
        try
        {
            MeshGpuSlot.CancelMeshWait();
            Assert.NotEqual(0, stillToken);
            Assert.Equal(MeshGpuSlot.Still, MeshGpuSlot.Owner);
        }
        finally
        {
            MeshGpuSlot.Released -= Still;
            if (stillToken != 0)
            {
                MeshGpuSlot.Release(MeshGpuSlot.Still, stillToken);
            }
        }
    }

    [Fact]
    public void Released_slot_goes_to_a_waiting_mesh_before_a_still_claim()
    {
        var mesh = MeshGpuSlot.TryClaim(MeshGpuSlot.Mesh);
        Assert.NotEqual(0, mesh);
        Assert.Equal(0, MeshGpuSlot.TryClaim(MeshGpuSlot.Still));
        MeshGpuSlot.WaitForMesh();
        var waiterToken = 0;
        void OnReleased()
        {
            waiterToken = MeshGpuSlot.TryClaim(MeshGpuSlot.Mesh);
        }

        MeshGpuSlot.Released += OnReleased;
        try
        {
            MeshGpuSlot.Release(MeshGpuSlot.Mesh, mesh);
            Assert.NotEqual(0, waiterToken);
            Assert.Equal(MeshGpuSlot.Mesh, MeshGpuSlot.Owner);
            Assert.Equal(0, MeshGpuSlot.TryClaim(MeshGpuSlot.Still));
        }
        finally
        {
            MeshGpuSlot.Released -= OnReleased;
            MeshGpuSlot.CancelMeshWait();
            if (waiterToken != 0)
            {
                MeshGpuSlot.Release(MeshGpuSlot.Mesh, waiterToken);
            }
        }

        Assert.Null(MeshGpuSlot.Owner);
    }

    [Fact]
    public void Still_claim_stays_refused_while_a_waiter_has_not_taken_the_released_slot()
    {
        var mesh = MeshGpuSlot.TryClaim(MeshGpuSlot.Mesh);
        Assert.NotEqual(0, mesh);
        MeshGpuSlot.WaitForMesh();
        try
        {
            MeshGpuSlot.Release(MeshGpuSlot.Mesh, mesh);
            Assert.Null(MeshGpuSlot.Owner);
            Assert.Equal(0, MeshGpuSlot.TryClaim(MeshGpuSlot.Still));
        }
        finally
        {
            MeshGpuSlot.CancelMeshWait();
        }
    }

    [Fact]
    public void Still_claim_succeeds_after_the_last_waiter_cancels()
    {
        var mesh = MeshGpuSlot.TryClaim(MeshGpuSlot.Mesh);
        Assert.NotEqual(0, mesh);
        MeshGpuSlot.WaitForMesh();
        MeshGpuSlot.Release(MeshGpuSlot.Mesh, mesh);
        Assert.Equal(0, MeshGpuSlot.TryClaim(MeshGpuSlot.Still));
        MeshGpuSlot.CancelMeshWait();
        var still = MeshGpuSlot.TryClaim(MeshGpuSlot.Still);
        Assert.NotEqual(0, still);
        MeshGpuSlot.Release(MeshGpuSlot.Still, still);
        Assert.Null(MeshGpuSlot.Owner);
    }

    [Fact]
    public void Two_waiting_mesh_views_keep_the_still_claim_refused_until_both_leave()
    {
        var mesh = MeshGpuSlot.TryClaim(MeshGpuSlot.Mesh);
        Assert.NotEqual(0, mesh);
        MeshGpuSlot.WaitForMesh();
        MeshGpuSlot.WaitForMesh();
        MeshGpuSlot.Release(MeshGpuSlot.Mesh, mesh);
        Assert.Equal(0, MeshGpuSlot.TryClaim(MeshGpuSlot.Still));
        MeshGpuSlot.CancelMeshWait();
        Assert.Equal(0, MeshGpuSlot.TryClaim(MeshGpuSlot.Still));
        var waiter = MeshGpuSlot.TryClaim(MeshGpuSlot.Mesh);
        Assert.NotEqual(0, waiter);
        MeshGpuSlot.Release(MeshGpuSlot.Mesh, waiter);
        Assert.Equal(0, MeshGpuSlot.TryClaim(MeshGpuSlot.Still));
        MeshGpuSlot.CancelMeshWait();
        var still = MeshGpuSlot.TryClaim(MeshGpuSlot.Still);
        Assert.NotEqual(0, still);
        MeshGpuSlot.Release(MeshGpuSlot.Still, still);
        Assert.Null(MeshGpuSlot.Owner);
    }

    [Fact]
    public void Loaded_model_details_stay_visible()
    {
        var shown = MeshDetailsPolicy.Resolve(true, true, false, false, "12 triangles", "2", "1", "1 clips");
        Assert.Equal("12 triangles", shown.Geometry);
        Assert.Equal("2", shown.Materials);
        Assert.Equal("1", shown.Textures);
        Assert.Equal("1 clips", shown.Animation);
    }

    [Fact]
    public void Non_model_item_clears_mesh_details()
    {
        var shown = MeshDetailsPolicy.Resolve(false, true, false, false, "12 triangles", "2", "1", "1 clips");
        Assert.Equal("", shown.Geometry);
        Assert.Equal("", shown.Materials);
        Assert.Equal("", shown.Textures);
        Assert.Equal("", shown.Animation);
    }

    [Fact]
    public void Model_without_loaded_details_clears_mesh_details()
    {
        var shown = MeshDetailsPolicy.Resolve(true, false, false, false, "12 triangles", "2", "1", "1 clips");
        Assert.Equal("", shown.Geometry);
        Assert.Equal("", shown.Materials);
        Assert.Equal("", shown.Textures);
        Assert.Equal("", shown.Animation);
    }

    [Fact]
    public void Refused_slot_clears_mesh_details()
    {
        var shown = MeshDetailsPolicy.Resolve(true, true, true, false, "12 triangles", "2", "1", "1 clips");
        Assert.Equal("", shown.Geometry);
        Assert.Equal("", shown.Materials);
        Assert.Equal("", shown.Textures);
        Assert.Equal("", shown.Animation);
    }

    [Fact]
    public void Failed_model_load_clears_mesh_details()
    {
        var shown = MeshDetailsPolicy.Resolve(true, true, false, true, "12 triangles", "2", "1", "1 clips");
        Assert.Equal("", shown.Geometry);
        Assert.Equal("", shown.Materials);
        Assert.Equal("", shown.Textures);
        Assert.Equal("", shown.Animation);
    }

    [Fact]
    public void Phase1_background_defaults_keep_hdri_modes_unavailable()
    {
        Assert.True(MeshBackground.AvailableInPhase1(MeshBackgroundMode.ThemeGradient));
        Assert.False(MeshBackground.AvailableInPhase1(MeshBackgroundMode.Hdri));
        Assert.Equal(MeshBackgroundMode.ThemeGradient, MeshBackground.ClampPhase1(MeshBackgroundMode.BlurredHdri));
    }
}
