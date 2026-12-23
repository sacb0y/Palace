using Palace.Data;
using Palace.Helpers;
using Palace.Models;
using Palace.Services;
using Xunit;

namespace Palace.Tests;

public sealed class MeshMaterialCatalogTests
{
    [Fact]
    public void Mesh_albedo_binding_is_dynamic_so_live_overrides_can_rebind()
    {
        var cpp = File.ReadAllText(Path.Combine(RepoRoot(), "Native", "mesh3d", "src", "palace_mesh3d.cpp"));
        Assert.Contains("{SHADER_TYPE_PIXEL, \"g_Albedo\", SHADER_RESOURCE_VARIABLE_TYPE_DYNAMIC}", cpp, StringComparison.Ordinal);
        Assert.DoesNotContain("{SHADER_TYPE_PIXEL, \"g_Albedo\", SHADER_RESOURCE_VARIABLE_TYPE_MUTABLE}", cpp, StringComparison.Ordinal);
        Assert.Contains("var->Set(view)", cpp, StringComparison.Ordinal);
        Assert.Contains("samp.SamplerOrTextureName = \"g_Albedo_sampler\"", cpp, StringComparison.Ordinal);
    }

    [Fact]
    public void Library_overlay_and_gallery_window_share_the_materials_panel()
    {
        var overlay = File.ReadAllText(Path.Combine(RepoRoot(), "Pages", "LibraryPage.xaml"));
        var overlayCode = File.ReadAllText(Path.Combine(RepoRoot(), "Pages", "LibraryPage.MeshOverlay.cs"));
        var gallery = File.ReadAllText(Path.Combine(RepoRoot(), "GalleryWindow.xaml"));
        Assert.Contains("BtnGalleryMeshMaterials", overlay, StringComparison.Ordinal);
        Assert.Contains("PnlOverlayMeshMaterials", overlay, StringComparison.Ordinal);
        Assert.Contains("controls:MeshMaterialsPanel", overlay, StringComparison.Ordinal);
        Assert.Contains("ShowModel(gallery!.CurrentPath, gallery.Current?.ThumbPath, gallery.Current?.Id)", overlayCode, StringComparison.Ordinal);
        Assert.Contains("PnlOverlayMeshMaterials.BindAsync", overlayCode, StringComparison.Ordinal);
        Assert.Contains("BtnGalleryWindowMeshMaterials", gallery, StringComparison.Ordinal);
        Assert.Contains("PnlMeshMaterials", gallery, StringComparison.Ordinal);
    }

    [Fact]
    public void Packing_reads_orm_and_mrao_from_the_file_name()
    {
        Assert.Equal("R occlusion · G roughness · B metallic", MeshMaterialCatalog.PackingFromFileName("knot_ceramic_orm_polished.png"));
        Assert.Equal("R metallic · G roughness · B occlusion", MeshMaterialCatalog.PackingFromFileName("shirt_MRAO.tga"));
        Assert.Equal("Packed map · channel order unknown", MeshMaterialCatalog.PackingFromFileName("body_packed.png"));
        Assert.Equal("", MeshMaterialCatalog.PackingFromFileName("albedo.png"));
    }

    [Fact]
    public void Drop_rejects_many_files_and_non_images()
    {
        Assert.Equal("Drop one image", MeshMaterialCatalog.DropRejectReason(["a.png", "b.png"]));
        Assert.Equal("Only image files can be used as textures", MeshMaterialCatalog.DropRejectReason(["notes.txt"]));
        Assert.Null(MeshMaterialCatalog.DropRejectReason(["albedo.png"]));
    }

    [Fact]
    public void Apply_still_current_rejects_a_later_page_or_missing_host()
    {
        Assert.True(MeshMaterialCatalog.ApplyStillCurrent(3, 3, "asset-a", "asset-a", nativeHostAlive: true, attachedEpoch: 3));
        Assert.False(MeshMaterialCatalog.ApplyStillCurrent(3, 4, "asset-a", "asset-a", nativeHostAlive: true, attachedEpoch: 4));
        Assert.False(MeshMaterialCatalog.ApplyStillCurrent(3, 3, "asset-a", "asset-b", nativeHostAlive: true, attachedEpoch: 3));
        Assert.False(MeshMaterialCatalog.ApplyStillCurrent(3, 3, "asset-a", "asset-a", nativeHostAlive: false, attachedEpoch: 3));
        Assert.False(MeshMaterialCatalog.ApplyStillCurrent(3, 3, "", "asset-a", nativeHostAlive: true, attachedEpoch: 3));
        Assert.False(MeshMaterialCatalog.ApplyStillCurrent(3, 3, "asset-a", "asset-a", nativeHostAlive: true, attachedEpoch: 0));
        Assert.False(MeshMaterialCatalog.ApplyStillCurrent(4, 4, "asset-b", "asset-b", nativeHostAlive: true, attachedEpoch: 3));
    }

    [Fact]
    public void Slots_ready_only_after_attach_for_the_current_load()
    {
        Assert.False(MeshMaterialCatalog.SlotsReady(2, 0, nativeHostAlive: true));
        Assert.False(MeshMaterialCatalog.SlotsReady(2, 1, nativeHostAlive: true));
        Assert.True(MeshMaterialCatalog.SlotsReady(2, 2, nativeHostAlive: true));
        Assert.False(MeshMaterialCatalog.SlotsReady(2, 2, nativeHostAlive: false));
    }

    [Fact]
    public void Default_apply_uses_empty_variant_and_skips_online_only()
    {
        var slot = Slot(MeshMaterialSource.File, resolved: false);
        var named = new MeshMaterialOverrideRecord
        {
            SlotKey = slot.SlotKey,
            Path = @"C:\tex\named.png",
            VariantSetId = "set-1"
        };
        var stored = new MeshMaterialOverrideRecord
        {
            SlotKey = slot.SlotKey,
            Path = @"C:\tex\gold.png",
            VariantSetId = ""
        };
        var online = new MeshMaterialOverrideRecord
        {
            SlotKey = slot.SlotKey,
            Path = @"C:\cloud\online.png",
            VariantSetId = ""
        };

        var apply = MeshMaterialCatalog.DecideApply(slot, [named, stored], _ => false);
        Assert.Equal(MeshMaterialApplyKind.Apply, apply.Kind);
        Assert.Equal(@"C:\tex\gold.png", apply.Path);

        var skip = MeshMaterialCatalog.DecideApply(slot, [online], path => path.Contains("online", StringComparison.Ordinal));
        Assert.Equal(MeshMaterialApplyKind.Skip, skip.Kind);

        var clear = MeshMaterialCatalog.DecideApply(slot, [named], _ => false);
        Assert.Equal(MeshMaterialApplyKind.Clear, clear.Kind);
        Assert.Null(MeshMaterialCatalog.DefaultOverride(slot, [named]));
    }

    [Fact]
    public void Override_wins_over_embedded_and_missing()
    {
        var embedded = Slot(MeshMaterialSource.Embedded, resolved: true);
        var missing = Slot(MeshMaterialSource.File, resolved: false);
        var overlay = new MeshMaterialOverrideRecord { SlotKey = embedded.SlotKey, Path = @"C:\tex\gold.png" };
        Assert.Equal(MeshMaterialStatus.Override, MeshMaterialCatalog.StatusOf(embedded, overlay));
        Assert.Equal(MeshMaterialStatus.Missing, MeshMaterialCatalog.StatusOf(missing, null));
        Assert.Equal(MeshMaterialStatus.Embedded, MeshMaterialCatalog.StatusOf(embedded, null));
        Assert.Equal(MeshMaterialStatus.Found, MeshMaterialCatalog.StatusOf(Slot(MeshMaterialSource.File, resolved: true), null));
    }

    [Fact]
    public void Missing_line_names_the_original_file_and_search_folders()
    {
        var view = MeshMaterialCatalog.ViewOf(
            Slot(MeshMaterialSource.File, resolved: false, original: @"Textures\knot_trim_basecolor.png"),
            null,
            @"C:\models");
        Assert.Equal(MeshMaterialStatus.Missing, view.Status);
        Assert.Contains("knot_trim_basecolor.png", view.FileName, StringComparison.Ordinal);
        Assert.Contains("not found", view.FileName, StringComparison.Ordinal);
        Assert.Contains("Textures", view.Line3, StringComparison.Ordinal);
        Assert.Contains(".fbm", view.Line3, StringComparison.Ordinal);
    }

    [Fact]
    public void Summary_hides_zero_counts()
    {
        var slots = new[]
        {
            MeshMaterialCatalog.ViewOf(Slot(MeshMaterialSource.File, resolved: true), null, ""),
            MeshMaterialCatalog.ViewOf(Slot(MeshMaterialSource.File, resolved: false, key: "b|baseColor"), null, "")
        };
        var summary = MeshMaterialCatalog.SummaryLine(slots);
        Assert.Contains("1 Found", summary, StringComparison.Ordinal);
        Assert.Contains("1 Missing", summary, StringComparison.Ordinal);
        Assert.DoesNotContain("Embedded", summary, StringComparison.Ordinal);
        Assert.DoesNotContain("Override", summary, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Default_overrides_round_trip_and_reset()
    {
        var dir = Path.Combine(Path.GetTempPath(), "palace-mesh-mat-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var db = new PalaceDb(Path.Combine(dir, "palace.db"));
        try
        {
            var catalog = new CatalogService(db);
            var projectId = (await catalog.GetProjectsAsync())[0].Id;
            var sourcePath = Path.Combine(dir, "src");
            Directory.CreateDirectory(sourcePath);
            var source = new SourceFolder { Id = PalaceDb.NewId(), Path = sourcePath, ProjectId = projectId };
            await catalog.UpsertSourceFolderAsync(source);
            var asset = new Asset
            {
                Id = PalaceDb.NewId(),
                SourceFolderId = source.Id,
                Path = Path.Combine(sourcePath, "model.fbx"),
                FileName = "model.fbx",
                Kind = AssetKind.Model3D,
                DateAdded = PalaceDb.NowIso()
            };
            await catalog.UpsertAssetAsync(asset, "");

            var slot = Slot(MeshMaterialSource.File, resolved: false);
            await catalog.SyncMeshMaterialSlotsAsync(asset.Id, [slot]);
            await catalog.SetMeshMaterialOverrideAsync(asset.Id, slot.SlotKey, "baseColor", Path.Combine(sourcePath, "fix.png"));
            var stored = await catalog.GetMeshMaterialOverridesAsync(asset.Id);
            Assert.Single(stored);
            Assert.Equal(slot.SlotKey, stored[0].SlotKey);
            Assert.Equal("", stored[0].VariantSetId);
            Assert.Equal(1, await catalog.CountMeshMaterialOverridesAsync(asset.Id));

            await catalog.ClearMeshMaterialOverrideAsync(asset.Id, slot.SlotKey, "baseColor");
            Assert.Empty(await catalog.GetMeshMaterialOverridesAsync(asset.Id));

            await catalog.SetMeshMaterialOverrideAsync(asset.Id, slot.SlotKey, "baseColor", Path.Combine(sourcePath, "fix.png"));
            await catalog.ClearAllMeshMaterialOverridesAsync(asset.Id);
            Assert.Equal(0, await catalog.CountMeshMaterialOverridesAsync(asset.Id));
        }
        finally
        {
            db.Dispose();
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }

    [WindowsMeshFact]
    public void Shipping_loader_lists_the_textured_box_base_colour_slot()
    {
        Assert.True(MeshPresenterNative.IsAvailable, "palace_gpu.dll must load on Windows CI.");
        var parsed = MeshPresenterNative.ParseFbx(Fixture("textured-box.fbx"), out var info, out var error);
        Assert.True(parsed != 0, error);
        try
        {
            Assert.True(info.MissingTextures >= 1);
            var count = MeshPresenterNative.ParsedSlotCount(parsed);
            Assert.True(count >= 1);
            Assert.True(MeshPresenterNative.TryParsedSlot(parsed, 0, out var slot));
            Assert.Equal(0, slot.Channel);
            Assert.Contains("albedo.png", slot.OriginalPath, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(0, slot.Resolved);
        }
        finally
        {
            MeshPresenterNative.FreeParsed(parsed);
        }
    }

    [WindowsMeshFact]
    public void Shipping_loader_reports_a_referenced_texture_with_an_empty_path()
    {
        Assert.True(MeshPresenterNative.IsAvailable, "palace_gpu.dll must load on Windows CI.");
        var dir = Path.Combine(Path.GetTempPath(), "palace-mesh-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var text = File.ReadAllText(Fixture("textured-box.fbx"))
                .Replace("FileName: \"albedo.png\"", "FileName: \"\"", StringComparison.Ordinal)
                .Replace("RelativeFilename: \"albedo.png\"", "RelativeFilename: \"\"", StringComparison.Ordinal);
            var fbx = Path.Combine(dir, "empty-path.fbx");
            File.WriteAllText(fbx, text);
            var parsed = MeshPresenterNative.ParseFbx(fbx, out var info, out var error);
            Assert.True(parsed != 0, error);
            try
            {
                Assert.True(info.MissingTextures >= 1);
                Assert.True(MeshPresenterNative.ParsedSlotCount(parsed) >= 1);
                Assert.True(MeshPresenterNative.TryParsedSlot(parsed, 0, out var slot));
                Assert.Equal(0, slot.Resolved);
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
    public void Shipping_loader_set_and_clear_restores_resolved_path_and_keeps_packed_channels()
    {
        Assert.True(MeshPresenterNative.IsAvailable, "palace_gpu.dll must load on Windows CI.");
        var dir = Path.Combine(Path.GetTempPath(), "palace-mesh-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var fbx = Path.Combine(dir, "textured-box.fbx");
            File.Copy(Fixture("textured-box.fbx"), fbx);
            File.WriteAllBytes(Path.Combine(dir, "albedo.png"), OnePixelPng());
            var overridePath = Path.Combine(dir, "gold.png");
            File.WriteAllBytes(overridePath, OnePixelPng());
            var parsed = MeshPresenterNative.ParseFbx(fbx, out _, out var error);
            Assert.True(parsed != 0, error);
            try
            {
                Assert.True(MeshPresenterNative.TryParsedSlot(parsed, 0, out var before));
                Assert.Equal(0, before.Channel);
                Assert.False(string.IsNullOrWhiteSpace(before.ResolvedPath));
                var original = before.ResolvedPath;
                Assert.Equal(0, MeshPresenterNative.SetParsedSlotTexture(parsed, before.MaterialIndex, before.Channel, overridePath));
                Assert.True(MeshPresenterNative.TryParsedSlot(parsed, 0, out var overridden));
                Assert.Equal(overridePath, overridden.ResolvedPath);
                Assert.Equal(0, MeshPresenterNative.ClearParsedSlotTexture(parsed, before.MaterialIndex, before.Channel));
                Assert.True(MeshPresenterNative.TryParsedSlot(parsed, 0, out var restored));
                Assert.Equal(original, restored.ResolvedPath);
                Assert.Equal(before.Width, restored.Width);
                Assert.Equal(before.Height, restored.Height);
                Assert.Equal(before.Resolved, restored.Resolved);
            }
            finally
            {
                MeshPresenterNative.FreeParsed(parsed);
            }

            var packedFbx = WritePackedChannels(dir);
            File.WriteAllBytes(Path.Combine(dir, "mat_orm.png"), OnePixelPng());
            var packed = MeshPresenterNative.ParseFbx(packedFbx, out _, out var packedError);
            Assert.True(packed != 0, packedError);
            try
            {
                var slots = ReadSlots(packed);
                var roughness = slots.Single(slot => slot.Channel == 2);
                var metallic = slots.Single(slot => slot.Channel == 3);
                var occlusion = slots.Single(slot => slot.Channel == 4);
                Assert.Contains("orm", roughness.OriginalPath, StringComparison.OrdinalIgnoreCase);
                Assert.False(string.IsNullOrWhiteSpace(roughness.Packing));
                Assert.Equal(roughness.Packing, metallic.Packing);
                Assert.NotEqual(roughness.SlotKey, metallic.SlotKey);
                var roughOverride = Path.Combine(dir, "rough.png");
                File.WriteAllBytes(roughOverride, OnePixelPng());
                Assert.Equal(0, MeshPresenterNative.SetParsedSlotTexture(packed, roughness.MaterialIndex, 2, roughOverride));
                Assert.True(TrySlot(packed, roughness.SlotKey, out var roughAfter));
                Assert.Equal(roughOverride, roughAfter.ResolvedPath);
                Assert.True(TrySlot(packed, metallic.SlotKey, out var metalAfter));
                Assert.Equal(metallic.ResolvedPath, metalAfter.ResolvedPath);
                Assert.Equal(0, MeshPresenterNative.ClearParsedSlotTexture(packed, roughness.MaterialIndex, 2));
                Assert.True(TrySlot(packed, roughness.SlotKey, out var roughRestored));
                Assert.Equal(roughness.ResolvedPath, roughRestored.ResolvedPath);
                Assert.Equal(2, roughRestored.Channel);
            }
            finally
            {
                MeshPresenterNative.FreeParsed(packed);
            }
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [WindowsMeshFact]
    public void Shipping_loader_lists_slots_on_the_default_included_character()
    {
        Assert.True(MeshPresenterNative.IsAvailable, "palace_gpu.dll must load on Windows CI.");
        var parsed = MeshPresenterNative.ParseFbx(Fixture("kenney-character-small.fbx"), out _, out var error);
        Assert.True(parsed != 0, error);
        try
        {
            Assert.True(MeshPresenterNative.ParsedSlotCount(parsed) >= 1);
        }
        finally
        {
            MeshPresenterNative.FreeParsed(parsed);
        }
    }

    private static List<MeshPresenterNative.MaterialSlot> ReadSlots(nint parsed)
    {
        var slots = new List<MeshPresenterNative.MaterialSlot>();
        var count = MeshPresenterNative.ParsedSlotCount(parsed);
        for (var i = 0; i < count; i++)
        {
            Assert.True(MeshPresenterNative.TryParsedSlot(parsed, i, out var slot));
            slots.Add(slot);
        }

        return slots;
    }

    private static bool TrySlot(nint parsed, string key, out MeshPresenterNative.MaterialSlot slot)
    {
        foreach (var candidate in ReadSlots(parsed))
        {
            if (string.Equals(candidate.SlotKey, key, StringComparison.Ordinal))
            {
                slot = candidate;
                return true;
            }
        }

        slot = default;
        return false;
    }

    private static string WritePackedChannels(string dir)
    {
        var text = File.ReadAllText(Fixture("textured-box.fbx"))
            .Replace("albedo.png", "mat_orm.png", StringComparison.Ordinal)
            .Replace(
                "C: \"OP\",3000002,3000001, \"DiffuseColor\"",
                """
                C: "OP",3000002,3000001, "DiffuseColor"
                	C: "OP",3000002,3000001, "Roughness"
                	C: "OP",3000002,3000001, "Metalness"
                	C: "OP",3000002,3000001, "AmbientOcclusion"
                """,
                StringComparison.Ordinal);
        var path = Path.Combine(dir, "packed-box.fbx");
        File.WriteAllText(path, text);
        return path;
    }

    private static byte[] OnePixelPng() =>
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
        0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01, 0x08, 0x02, 0x00, 0x00, 0x00, 0x90, 0x77, 0x53,
        0xDE, 0x00, 0x00, 0x00, 0x0C, 0x49, 0x44, 0x41, 0x54, 0x08, 0xD7, 0x63, 0xF8, 0xCF, 0xC0, 0x00,
        0x00, 0x00, 0x03, 0x00, 0x01, 0x18, 0xDD, 0x8D, 0xB4, 0x00, 0x00, 0x00, 0x00, 0x49, 0x45, 0x4E,
        0x44, 0xAE, 0x42, 0x60, 0x82
    ];

    private static MeshMaterialSlotRecord Slot(
        MeshMaterialSource source,
        bool resolved,
        string original = "albedo.png",
        string key = "mat|baseColor") => new()
    {
        MaterialIndex = 0,
        Channel = MeshMaterialChannel.BaseColor,
        Source = source,
        Resolved = resolved,
        MaterialName = "mat",
        SlotKey = key,
        OriginalPath = original,
        DrawBound = true
    };

    private static string Fixture(string name)
    {
        var beside = Path.Combine(AppContext.BaseDirectory, name);
        return File.Exists(beside) ? beside : Path.Combine(RepoRoot(), "Palace.Tests", "Fixtures", "mesh", name);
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
