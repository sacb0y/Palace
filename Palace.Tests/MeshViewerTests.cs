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
    public void Still_and_mesh_claims_can_be_live_together()
    {
        var still = MeshGpuSlot.TryClaim(MeshGpuSlot.Still);
        var mesh = MeshGpuSlot.TryClaim(MeshGpuSlot.Mesh);
        Assert.NotEqual(0, still);
        Assert.NotEqual(0, mesh);
        Assert.NotEqual(still, mesh);
        Assert.Equal(still, MeshGpuSlot.TryClaim(MeshGpuSlot.Still, still));
        MeshGpuSlot.Release(MeshGpuSlot.Still, still + 99);
        Assert.Equal(2, MeshGpuSlot.LiveCount);
        MeshGpuSlot.Release(MeshGpuSlot.Still, still);
        MeshGpuSlot.Release(MeshGpuSlot.Mesh, mesh);
        Assert.Equal(0, MeshGpuSlot.LiveCount);
    }

    [Fact]
    public void Mesh_client_claims_while_a_still_claim_is_live()
    {
        var still = MeshGpuSlot.TryClaim(MeshGpuSlot.Still);
        var client = new MeshSlotClient();
        Assert.True(client.ClaimForLoad());
        Assert.NotEqual(0, client.Token);
        Assert.False(client.Waiting);
        client.ReleaseSlot();
        MeshGpuSlot.Release(MeshGpuSlot.Still, still);
        Assert.Equal(0, MeshGpuSlot.LiveCount);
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
            Assert.Equal(1, MeshGpuSlot.LiveCount);
            var still = MeshGpuSlot.TryClaim(MeshGpuSlot.Still);
            Assert.NotEqual(0, still);
            MeshGpuSlot.Release(MeshGpuSlot.Still, still);
        }
        finally
        {
            client.ReleaseSlot();
        }

        Assert.Equal(0, MeshGpuSlot.LiveCount);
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
            Assert.Equal(1, MeshGpuSlot.LiveCount);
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
