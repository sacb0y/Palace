using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

public sealed class WindowsMeshFactAttribute : FactAttribute
{
    public WindowsMeshFactAttribute()
    {
        if (!OperatingSystem.IsWindows())
        {
            Skip = "palace_mesh3d loads on Windows.";
        }
    }
}

public sealed class MeshFbxFixtureTests
{
    [WindowsMeshFact]
    public void Shipping_loader_converts_the_z_up_centimetre_box_onto_each_axis()
    {
        Assert.True(MeshPresenterNative.IsAvailable, "palace_mesh3d.dll must load on Windows CI.");
        var parsed = MeshPresenterNative.ParseFbx(Fixture("z-up-cm-box.fbx"), out var info, out var error);
        Assert.True(parsed != 0, error);
        try
        {
            Assert.Equal("Z-up · cm", info.AxisUnits);
            Assert.Equal(0f, info.MinY, 3);
            Assert.Equal(1.0f, info.MaxX - info.MinX, 3);
            Assert.Equal(2.0f, info.MaxY - info.MinY, 3);
            Assert.Equal(0.5f, info.MaxZ - info.MinZ, 3);
            Assert.Equal(0f, (info.MinX + info.MaxX) * 0.5f, 3);
            Assert.Equal(0f, (info.MinZ + info.MaxZ) * 0.5f, 3);
        }
        finally
        {
            MeshPresenterNative.FreeParsed(parsed);
        }
    }

    [WindowsMeshFact]
    public void Shipping_loader_opens_the_cc0_binary_character()
    {
        Assert.True(MeshPresenterNative.IsAvailable, "palace_mesh3d.dll must load on Windows CI.");
        var parsed = MeshPresenterNative.ParseFbx(Fixture("kenney-character-small.fbx"), out var info, out var error);
        Assert.True(parsed != 0, error);
        try
        {
            Assert.True(info.Meshes >= 1);
            Assert.True(info.Vertices > 100);
            Assert.True(File.ReadAllText(Fixture("kenney-character-small.LICENSE.txt")).Contains("CC0", StringComparison.Ordinal));
        }
        finally
        {
            MeshPresenterNative.FreeParsed(parsed);
        }
    }

    [WindowsMeshFact]
    public void Shipping_loader_opens_the_cc0_floor_half()
    {
        Assert.True(MeshPresenterNative.IsAvailable, "palace_mesh3d.dll must load on Windows CI.");
        var parsed = MeshPresenterNative.ParseFbx(Fixture("kenney-floor-half.fbx"), out var info, out var error);
        Assert.True(parsed != 0, error);
        try
        {
            Assert.True(info.Meshes >= 1);
            Assert.True(info.Vertices > 0);
            Assert.True(File.ReadAllText(Fixture("kenney-floor-half.LICENSE.txt")).Contains("CC0", StringComparison.Ordinal));
            var height = info.MaxY - info.MinY;
            var span = Math.Max(info.MaxX - info.MinX, info.MaxZ - info.MinZ);
            Assert.True(span > 0.01f);
            Assert.True(height < span * 0.25f);
            Assert.Equal(0f, info.MinY, 3);
            var camera = new MeshCamera();
            camera.Frame(info.MinX, info.MinY, info.MinZ, info.MaxX, info.MaxY, info.MaxZ, resetOrientation: true);
            Assert.True(float.IsFinite(camera.Distance));
            Assert.True(camera.Distance > camera.MinDistance);
            Assert.True(camera.BoundsRadius > 0.001f);
            Assert.InRange(camera.PivotY, info.MinY - 0.001f, info.MaxY + 0.001f);
        }
        finally
        {
            MeshPresenterNative.FreeParsed(parsed);
        }
    }

    private static string Fixture(string name)
    {
        var beside = Path.Combine(AppContext.BaseDirectory, name);
        if (File.Exists(beside))
        {
            return beside;
        }

        return Path.Combine(RepoRoot(), "Palace.Tests", "Fixtures", "mesh", name);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Palace.Tests", "Palace.Tests.csproj")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Palace repo root not found.");
    }
}
