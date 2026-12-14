using System.Runtime.InteropServices;
using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

public sealed class MeshFbxFixtureTests
{
    [Fact]
    public void Shipping_loader_grounds_centres_and_reports_the_z_up_centimetre_cube()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        Assert.True(MeshPresenterNative.IsAvailable, "palace_mesh3d.dll must load on Windows CI.");
        var host = MeshPresenterNative.Create();
        Assert.NotEqual(0, host);
        try
        {
            var parsed = MeshPresenterNative.ParseFbx(Fixture("z-up-cm-cube.fbx"), out var info, out var error);
            Assert.True(parsed != 0, error);
            try
            {
                Assert.Equal("Z-up · cm", info.AxisUnits);
                Assert.Equal(0f, info.MinY, 3);
                Assert.Equal(1f, info.MaxY - info.MinY, 3);
                Assert.Equal(0f, (info.MinX + info.MaxX) * 0.5f, 3);
                Assert.Equal(0f, (info.MinZ + info.MaxZ) * 0.5f, 3);
            }
            finally
            {
                MeshPresenterNative.FreeParsed(parsed);
            }
        }
        finally
        {
            MeshPresenterNative.Destroy(host);
        }
    }

    [Fact]
    public void Shipping_loader_opens_the_cc0_binary_character()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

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
