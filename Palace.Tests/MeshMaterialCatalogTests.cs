using Palace.Data;
using Palace.Helpers;
using Palace.Models;
using Palace.Services;
using Xunit;

namespace Palace.Tests;

public sealed class MeshMaterialCatalogTests
{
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
        Assert.True(MeshMaterialCatalog.ApplyStillCurrent(3, 3, "asset-a", "asset-a", nativeHostAlive: true));
        Assert.False(MeshMaterialCatalog.ApplyStillCurrent(3, 4, "asset-a", "asset-a", nativeHostAlive: true));
        Assert.False(MeshMaterialCatalog.ApplyStillCurrent(3, 3, "asset-a", "asset-b", nativeHostAlive: true));
        Assert.False(MeshMaterialCatalog.ApplyStillCurrent(3, 3, "asset-a", "asset-a", nativeHostAlive: false));
        Assert.False(MeshMaterialCatalog.ApplyStillCurrent(3, 3, "", "asset-a", nativeHostAlive: true));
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
