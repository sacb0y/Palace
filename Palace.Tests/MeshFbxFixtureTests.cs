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
        Assert.True(MeshPresenterNative.IsAvailable, "palace_gpu.dll must load on Windows CI.");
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
    public void Native_parsed_raycast_hits_the_centimetre_box_and_misses_beside_it()
    {
        Assert.True(MeshPresenterNative.IsAvailable, "palace_gpu.dll must load on Windows CI.");
        var parsed = MeshPresenterNative.ParseFbx(Fixture("z-up-cm-box.fbx"), out var info, out var error);
        Assert.True(parsed != 0, error);
        try
        {
            var cx = (info.MinX + info.MaxX) * 0.5f;
            var cy = (info.MinY + info.MaxY) * 0.5f;
            var cz = (info.MinZ + info.MaxZ) * 0.5f;
            Assert.True(MeshPresenterNative.TryParsedRaycast(
                parsed, cx, cy, info.MaxZ + 2f, 0f, 0f, -1f, out _, out _, out var hz));
            Assert.InRange(hz, info.MinZ - 0.05f, info.MaxZ + 0.05f);
            Assert.False(MeshPresenterNative.TryParsedRaycast(
                parsed, info.MaxX + 4f, cy, info.MaxZ + 2f, 0f, 0f, -1f, out _, out _, out _));
        }
        finally
        {
            MeshPresenterNative.FreeParsed(parsed);
        }
    }

    [WindowsMeshFact]
    public void Shipping_loader_opens_the_cc0_binary_character()
    {
        Assert.True(MeshPresenterNative.IsAvailable, "palace_gpu.dll must load on Windows CI.");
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
        Assert.True(MeshPresenterNative.IsAvailable, "palace_gpu.dll must load on Windows CI.");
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

    [WindowsMeshFact]
    public void Shipping_loader_reports_a_file_with_no_mesh()
    {
        Assert.True(MeshPresenterNative.IsAvailable, "palace_gpu.dll must load on Windows CI.");
        var parsed = MeshPresenterNative.ParseFbx(Fixture("no-mesh.fbx"), out var info, out var error);
        Assert.Equal(0, parsed);
        Assert.Contains("no mesh", error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(6, info.LoadStatus);
    }

    [WindowsMeshFact]
    public void Shipping_loader_opens_a_multi_take_mesh()
    {
        Assert.True(MeshPresenterNative.IsAvailable, "palace_gpu.dll must load on Windows CI.");
        var parsed = MeshPresenterNative.ParseFbx(Fixture("multi-take-box.fbx"), out var info, out var error);
        Assert.True(parsed != 0, error);
        try
        {
            Assert.True(info.Meshes >= 1);
            Assert.True(info.Vertices > 0);
            Assert.True(info.Animations >= 2);
        }
        finally
        {
            MeshPresenterNative.FreeParsed(parsed);
        }
    }

    [WindowsMeshFact]
    public void Shipping_loader_reports_a_missing_texture_and_accepts_one_beside_the_file()
    {
        Assert.True(MeshPresenterNative.IsAvailable, "palace_gpu.dll must load on Windows CI.");
        var missing = MeshPresenterNative.ParseFbx(Fixture("textured-box.fbx"), out var missingInfo, out var missingError);
        Assert.True(missing != 0, missingError);
        try
        {
            Assert.True(missingInfo.MissingTextures >= 1);
            Assert.Contains("albedo.png", missingInfo.MissingNames, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            MeshPresenterNative.FreeParsed(missing);
        }

        var dir = Path.Combine(Path.GetTempPath(), "palace-mesh-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var fbx = Path.Combine(dir, "textured-box.fbx");
            File.Copy(Fixture("textured-box.fbx"), fbx);
            File.WriteAllBytes(Path.Combine(dir, "albedo.png"), OnePixelPng());
            var parsed = MeshPresenterNative.ParseFbx(fbx, out var info, out var error);
            Assert.True(parsed != 0, error);
            try
            {
                Assert.Equal(0, info.MissingTextures);
            }
            finally
            {
                MeshPresenterNative.FreeParsed(parsed);
            }
        }
        finally
        {
            Directory.Delete(dir, true);
        }

        var fbmDir = Path.Combine(Path.GetTempPath(), "palace-mesh-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(fbmDir, "textured-box.fbm"));
        try
        {
            var fbx = Path.Combine(fbmDir, "textured-box.fbx");
            File.Copy(Fixture("textured-box.fbx"), fbx);
            File.WriteAllBytes(Path.Combine(fbmDir, "textured-box.fbm", "albedo.png"), OnePixelPng());
            var parsed = MeshPresenterNative.ParseFbx(fbx, out var info, out var error);
            Assert.True(parsed != 0, error);
            try
            {
                Assert.Equal(0, info.MissingTextures);
            }
            finally
            {
                MeshPresenterNative.FreeParsed(parsed);
            }
        }
        finally
        {
            Directory.Delete(fbmDir, true);
        }
    }

    [WindowsMeshFact]
    public void Shipping_loader_applies_geometric_translation_between_parts()
    {
        Assert.True(MeshPresenterNative.IsAvailable, "palace_gpu.dll must load on Windows CI.");
        var parsed = MeshPresenterNative.ParseFbx(Fixture("pivot-pair.fbx"), out var info, out var error);
        Assert.True(parsed != 0, error);
        try
        {
            Assert.Equal(2, info.Meshes);
            Assert.True(info.MaxX - info.MinX > 8f, "geometric translation should separate the parts");
        }
        finally
        {
            MeshPresenterNative.FreeParsed(parsed);
        }
    }

    [WindowsMeshFact]
    public void Shipping_loader_uses_a_white_factor_for_a_texture_only_material()
    {
        Assert.True(MeshPresenterNative.IsAvailable, "palace_gpu.dll must load on Windows CI.");
        var dir = Path.Combine(Path.GetTempPath(), "palace-mesh-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var fbx = Path.Combine(dir, "texture-only-box.fbx");
            File.Copy(Fixture("texture-only-box.fbx"), fbx);
            File.WriteAllBytes(Path.Combine(dir, "albedo.png"), OnePixelPng());
            var parsed = MeshPresenterNative.ParseFbx(fbx, out var info, out var error);
            Assert.True(parsed != 0, error);
            try
            {
                Assert.Equal(0, info.MissingTextures);
                Assert.Equal(1f, info.BaseR, 3);
                Assert.Equal(1f, info.BaseG, 3);
                Assert.Equal(1f, info.BaseB, 3);
            }
            finally
            {
                MeshPresenterNative.FreeParsed(parsed);
            }

            var tinted = File.ReadAllText(Fixture("textured-box.fbx"))
                .Replace("P: \"DiffuseColor\", \"Color\", \"\", \"A\",1,1,1", "P: \"DiffuseColor\", \"Color\", \"\", \"A\",0.8,0.8,0.8", StringComparison.Ordinal);
            var tintedPath = Path.Combine(dir, "textured-grey.fbx");
            File.WriteAllText(tintedPath, tinted);
            var grey = MeshPresenterNative.ParseFbx(tintedPath, out var greyInfo, out var greyError);
            Assert.True(grey != 0, greyError);
            try
            {
                Assert.Equal(0, greyInfo.MissingTextures);
                Assert.Equal(1f, greyInfo.BaseR, 3);
                Assert.Equal(1f, greyInfo.BaseG, 3);
                Assert.Equal(1f, greyInfo.BaseB, 3);
            }
            finally
            {
                MeshPresenterNative.FreeParsed(grey);
            }
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [WindowsMeshFact]
    public void Shipping_loader_rejects_absolute_unc_and_parent_texture_paths()
    {
        Assert.True(MeshPresenterNative.IsAvailable, "palace_gpu.dll must load on Windows CI.");
        var root = Path.Combine(Path.GetTempPath(), "palace-mesh-" + Guid.NewGuid().ToString("N"));
        var model = Path.Combine(root, "model");
        Directory.CreateDirectory(model);
        try
        {
            var outsideAbs = Path.Combine(root, "outside-abs.png");
            File.WriteAllBytes(outsideAbs, OnePixelPng());
            File.WriteAllBytes(Path.Combine(root, "escaped.png"), OnePixelPng());

            AssertMissing(WriteTexturePath(model, "absolute-missing.fbx", outsideAbs));
            AssertMissing(WriteTexturePath(model, "unc-missing.fbx", @"\\localhost\share\outside-unc.png"));
            AssertMissing(WriteTexturePath(model, "parent.fbx", @"..\escaped.png"));

            File.WriteAllBytes(Path.Combine(model, "beside.png"), OnePixelPng());
            AssertFound(WriteTexturePath(model, "absolute-beside.fbx", Path.Combine(root, "gone", "beside.png")));

            Directory.CreateDirectory(Path.Combine(model, "Textures"));
            File.WriteAllBytes(Path.Combine(model, "Textures", "in-textures.png"), OnePixelPng());
            AssertFound(WriteTexturePath(model, "absolute-textures.fbx", Path.Combine(root, "gone", "in-textures.png")));

            File.WriteAllBytes(Path.Combine(model, "albedo.png"), OnePixelPng());
            AssertFound(WriteTexturePath(model, "sibling.fbx", "albedo.png"));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [WindowsMeshFact]
    public void Shipping_loader_counts_a_repeated_missing_texture_once()
    {
        Assert.True(MeshPresenterNative.IsAvailable, "palace_gpu.dll must load on Windows CI.");
        var dir = Path.Combine(Path.GetTempPath(), "palace-mesh-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var text = File.ReadAllText(Fixture("textured-box.fbx"));
            const string second = """
	Texture: 3000003, "Texture::albedo2", "" {
		Type: "TextureVideoClip"
		Version: 202
		TextureName: "Texture::albedo2"
		Media: "Video::albedo2"
		FileName: "albedo.png"
		RelativeFilename: "albedo.png"
		ModelUVTranslation: 0,0
		ModelUVScaling: 1,1
		Texture_Alpha_Source: "None"
		Cropping: 0,0,0,0
	}

""";
            text = text.Replace("Connections:", second + "Connections:", StringComparison.Ordinal);
            text = text.Replace(
                "C: \"OP\",3000002,3000001, \"DiffuseColor\"",
                "C: \"OP\",3000002,3000001, \"DiffuseColor\"\n\tC: \"OO\",3000003,3000001",
                StringComparison.Ordinal);
            var fbx = Path.Combine(dir, "repeated-missing.fbx");
            File.WriteAllText(fbx, text);
            var parsed = MeshPresenterNative.ParseFbx(fbx, out var info, out var error);
            Assert.True(parsed != 0, error);
            try
            {
                Assert.Equal(1, info.MissingTextures);
                Assert.Equal("albedo.png", info.MissingNames);
            }
            finally
            {
                MeshPresenterNative.FreeParsed(parsed);
            }
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [WindowsMeshFact]
    public void Shipping_loader_does_not_retry_an_empty_file_as_an_animation_failure()
    {
        Assert.True(MeshPresenterNative.IsAvailable, "palace_gpu.dll must load on Windows CI.");
        var empty = Path.Combine(Path.GetTempPath(), "palace-empty-" + Guid.NewGuid().ToString("N") + ".fbx");
        File.WriteAllBytes(empty, []);
        try
        {
            var parsed = MeshPresenterNative.ParseFbx(empty, out _, out var error);
            Assert.Equal(0, parsed);
            Assert.Contains("empty", error, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            File.Delete(empty);
        }

        var opened = MeshPresenterNative.ParseFbx(Fixture("multi-take-box.fbx"), out var info, out var openError);
        Assert.True(opened != 0, openError);
        try
        {
            Assert.True(info.Meshes >= 1);
        }
        finally
        {
            MeshPresenterNative.FreeParsed(opened);
        }
    }

    private static void AssertMissing(string fbx)
    {
        var parsed = MeshPresenterNative.ParseFbx(fbx, out var info, out var error);
        Assert.True(parsed != 0, error);
        try
        {
            Assert.True(info.MissingTextures >= 1);
        }
        finally
        {
            MeshPresenterNative.FreeParsed(parsed);
        }
    }

    private static void AssertFound(string fbx)
    {
        var parsed = MeshPresenterNative.ParseFbx(fbx, out var info, out var error);
        Assert.True(parsed != 0, error);
        try
        {
            Assert.Equal(0, info.MissingTextures);
        }
        finally
        {
            MeshPresenterNative.FreeParsed(parsed);
        }
    }

    private static string WriteTexturePath(string dir, string name, string texturePath)
    {
        var text = File.ReadAllText(Fixture("textured-box.fbx"))
            .Replace("albedo.png", texturePath.Replace("\\", "\\\\"), StringComparison.Ordinal);
        var path = Path.Combine(dir, name);
        File.WriteAllText(path, text);
        return path;
    }

    [WindowsMeshFact]
    public void Shipping_loader_rejects_an_empty_fbx()
    {
        Assert.True(MeshPresenterNative.IsAvailable, "palace_gpu.dll must load on Windows CI.");
        var empty = Path.Combine(Path.GetTempPath(), "palace-empty-" + Guid.NewGuid().ToString("N") + ".fbx");
        File.WriteAllBytes(empty, []);
        try
        {
            var parsed = MeshPresenterNative.ParseFbx(empty, out var info, out var error);
            Assert.Equal(0, parsed);
            Assert.Contains("empty", error, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(6, info.LoadStatus);
        }
        finally
        {
            File.Delete(empty);
        }
    }

    private static byte[] OnePixelPng() =>
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
        0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01, 0x08, 0x02, 0x00, 0x00, 0x00, 0x90, 0x77, 0x53,
        0xDE, 0x00, 0x00, 0x00, 0x0C, 0x49, 0x44, 0x41, 0x54, 0x08, 0xD7, 0x63, 0xF8, 0xCF, 0xC0, 0x00,
        0x00, 0x00, 0x03, 0x00, 0x01, 0x18, 0xDD, 0x8D, 0xB4, 0x00, 0x00, 0x00, 0x00, 0x49, 0x45, 0x4E,
        0x44, 0xAE, 0x42, 0x60, 0x82
    ];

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
