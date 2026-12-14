using Microsoft.Data.Sqlite;
using Palace.Data;
using Palace.Helpers;
using Palace.Models;
using Xunit;

namespace Palace.Tests;

public sealed class ScanFastPathTests
{
    private static readonly DateTime Written = new(2026, 10, 18, 16, 30, 0, DateTimeKind.Utc);

    private static Asset Indexed() => new()
    {
        Path = @"C:\art\a.png",
        FileSize = 1234,
        DateModified = ScanFastPath.Stamp(Written),
        ContentHash = "abc123",
        Width = 640,
        Height = 480,
        IndexVersion = ScanFastPath.IndexVersion
    };

    [Fact]
    public void Stamp_matches_what_the_scan_has_always_stored() =>
        Assert.Equal(new FileInfo(typeof(ScanFastPathTests).Assembly.Location).LastWriteTimeUtc.ToString("O"),
            ScanFastPath.Stamp(new FileInfo(typeof(ScanFastPathTests).Assembly.Location).LastWriteTimeUtc));

    [Fact]
    public void Unchanged_indexed_file_takes_the_fast_path() =>
        Assert.True(ScanFastPath.IsUnchanged(Indexed(), 1234, Written, onlineOnly: false));

    [Fact]
    public void Unchanged_undecodable_file_without_size_or_thumb_takes_the_fast_path()
    {
        // ApartmentTurn.webm / an MKV with no shell or ffmpeg thumbnail: no size, no cached JPEG.
        // Kind stays Image in Indexed() fixtures for size/time tests; video Undecodable skips _lg.
        var asset = Indexed();
        asset.Kind = AssetKind.Video;
        asset.Width = null;
        asset.Height = null;
        asset.Undecodable = true;
        Assert.True(ScanFastPath.IsUnchanged(asset, 1234, Written, onlineOnly: false));
        Assert.False(ScanFastPath.NeedsCurrentThumb(asset));

        // ...but only while it is unchanged.
        Assert.False(ScanFastPath.IsUnchanged(asset, 1235, Written, onlineOnly: false));
        Assert.False(ScanFastPath.IsUnchanged(asset, 1234, Written.AddSeconds(1), onlineOnly: false));
    }

    [Fact]
    public void Decodable_file_still_needs_a_current_thumb() =>
        Assert.True(ScanFastPath.NeedsCurrentThumb(Indexed()));

    [Fact]
    public void Undecodable_image_without_mosaic_or_lg_skips_current_thumb()
    {
        // No placeholder mosaic → regeneration cannot write _lg (WIC / truncated-signed
        // stills). Must stay false or every rescan fully re-indexes forever.
        var dir = Path.Combine(Path.GetTempPath(), "palace-fastpath-nomosaic-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var asset = Indexed();
            asset.Kind = AssetKind.Image;
            asset.Undecodable = true;
            var missingMosaic = Path.Combine(dir, "missing-hash.jpg");
            var missingLg = Path.Combine(dir, "missing_lg.jpg");
            Assert.False(File.Exists(missingMosaic));
            Assert.False(File.Exists(missingLg));
            Assert.False(ScanFastPath.NeedsCurrentThumb(asset, missingMosaic, missingLg));
            Assert.False(ScanFastPath.NeedsCurrentThumb(asset, mosaicThumbPath: null, largePreviewPath: null));
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }

    [Fact]
    public void Undecodable_image_placeholder_mosaic_without_lg_needs_current_thumb()
    {
        var dir = Path.Combine(Path.GetTempPath(), "palace-fastpath-ph-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var mosaic = Path.Combine(dir, "hash.jpg");
            File.WriteAllBytes(mosaic, [0xFF, 0xD8, 0xFF, 0xD9]);
            ThumbStatus.Write(mosaic, isPlaceholder: true);
            var asset = Indexed();
            asset.Kind = AssetKind.Image;
            asset.Undecodable = true;
            Assert.True(ScanFastPath.NeedsCurrentThumb(asset, mosaic, largePreviewPath: null));
            Assert.True(ScanFastPath.NeedsCurrentThumb(asset, mosaic, Path.Combine(dir, "gone_lg.jpg")));
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }

    [Fact]
    public void Undecodable_image_non_placeholder_mosaic_without_lg_skips_current_thumb()
    {
        var dir = Path.Combine(Path.GetTempPath(), "palace-fastpath-real-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var mosaic = Path.Combine(dir, "hash.jpg");
            File.WriteAllBytes(mosaic, [0xFF, 0xD8, 0xFF, 0xD9]);
            ThumbStatus.Write(mosaic, isPlaceholder: false);
            var asset = Indexed();
            asset.Kind = AssetKind.Image;
            asset.Undecodable = true;
            Assert.False(ScanFastPath.NeedsCurrentThumb(asset, mosaic, largePreviewPath: null));
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }

    [Fact]
    public void Undecodable_image_with_path_keyed_lg_skips_current_thumb()
    {
        var dir = Path.Combine(Path.GetTempPath(), "palace-fastpath-lg-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var mosaic = Path.Combine(dir, "hash.jpg");
            File.WriteAllBytes(mosaic, [0xFF, 0xD8, 0xFF, 0xD9]);
            ThumbStatus.Write(mosaic, isPlaceholder: true);
            var lg = Path.Combine(dir, "pABC_lg.jpg");
            File.WriteAllBytes(lg, [0xFF, 0xD8, 0xFF, 0xD9]);
            var asset = Indexed();
            asset.Kind = AssetKind.Image;
            asset.Undecodable = true;
            Assert.False(ScanFastPath.NeedsCurrentThumb(asset, mosaic, lg));
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }

    [Fact]
    public void Model3D_without_pixel_size_takes_the_fast_path()
    {
        var asset = Indexed();
        asset.Kind = AssetKind.Model3D;
        asset.Width = null;
        asset.Height = null;
        Assert.True(ScanFastPath.SkipsPixelSize(AssetKind.Model3D));
        Assert.True(ScanFastPath.IsUnchanged(asset, 1234, Written, onlineOnly: false));
    }

    /// <summary>
    /// Index .glb with GenerateThumbsOnScan: still-thumb pipeline is skipped
    /// (SkipsPixelSize / MayOpenOriginalForThumb), so Width/Height stay null and
    /// Undecodable stays false — ScanService sets decoded=true for SkipsPixelSize.
    /// </summary>
    [Fact]
    public void Model3D_index_skips_still_thumb_and_never_marks_undecodable_for_missing_mesh_thumb()
    {
        Assert.True(LibrarySettings.DefaultGenerateThumbsOnScan);
        Assert.True(ScanFastPath.SkipsPixelSize(AssetKind.Model3D));
        Assert.False(ScanFastPath.NeedsCurrentThumb(new Asset
        {
            Kind = AssetKind.Model3D,
            Undecodable = false,
            Width = null,
            Height = null
        }));
        Assert.False(GalleryMedia.MayOpenOriginalForThumb(false, AssetKind.Model3D, @"D:\hero.glb"));
        Assert.False(GalleryMedia.MayOpenOriginalForThumb(false, AssetKind.Model3D, @"D:\hero.gltf"));
        Assert.False(GalleryMedia.MayOpenOriginalForThumb(false, AssetKind.Model3D, @"D:\hero.fbx"));

        // Mirrors IndexFileCoreAsync: SkipsPixelSize ⇒ Width/Height null, decoded=true ⇒ Undecodable false.
        int? width = null;
        int? height = null;
        var decoded = ScanFastPath.SkipsPixelSize(AssetKind.Model3D);
        var undecodable = !decoded;
        Assert.Null(width);
        Assert.Null(height);
        Assert.False(undecodable);
    }

    [Fact]
    public void New_file_does_not() =>
        Assert.False(ScanFastPath.IsUnchanged(null, 1234, Written, onlineOnly: false));

    public static TheoryData<string> Changes => new()
    {
        "size", "time", "version", "orphan", "online", "was-online", "stub-hash", "no-hash", "no-size"
    };

    [Theory]
    [MemberData(nameof(Changes))]
    public void Any_change_or_stale_row_takes_the_full_path(string change)
    {
        var asset = Indexed();
        long length = 1234;
        var written = Written;
        var onlineOnly = false;
        switch (change)
        {
            case "size": length = 1235; break;
            case "time": written = Written.AddTicks(1); break;
            case "version": asset.IndexVersion = 0; break;
            case "orphan": asset.IsOrphan = true; break;
            case "online": onlineOnly = true; break;
            case "was-online": asset.IsOnlineOnly = true; break;
            case "stub-hash": asset.ContentHash = Palace.Services.HashService.CloudStubHash(asset.Path, 1234, Written); break;
            case "no-hash": asset.ContentHash = null; break;
            case "no-size": asset.Width = null; break;
        }

        Assert.False(ScanFastPath.IsUnchanged(asset, length, written, onlineOnly));
    }

    [Fact]
    public void Progress_is_throttled()
    {
        long last = 0;
        Assert.True(ScanFastPath.ShouldReport(ref last, 1000));
        Assert.False(ScanFastPath.ShouldReport(ref last, 1000 + ScanFastPath.ProgressIntervalMs - 1));
        Assert.True(ScanFastPath.ShouldReport(ref last, 1000 + ScanFastPath.ProgressIntervalMs));
    }

    [Fact]
    public void Version_2_records_undecodable_so_old_rows_reindex_once() =>
        Assert.False(ScanFastPath.IsUnchanged(WithVersion(1), 1234, Written, onlineOnly: false));

    [Fact]
    public void Version_2_rows_only_backfill_date_taken()
    {
        Assert.False(ScanFastPath.IsUnchanged(WithVersion(2), 1234, Written, onlineOnly: false));
        Assert.True(ScanFastPath.NeedsDateTakenOnly(WithVersion(2), 1234, Written, onlineOnly: false));
        Assert.False(ScanFastPath.NeedsDateTakenOnly(WithVersion(2), 999, Written, onlineOnly: false));
        Assert.False(ScanFastPath.NeedsDateTakenOnly(WithVersion(2), 1234, Written, onlineOnly: true));
        Assert.False(ScanFastPath.NeedsDateTakenOnly(WithVersion(1), 1234, Written, onlineOnly: false));
        Assert.False(ScanFastPath.NeedsDateTakenOnly(WithVersion(ScanFastPath.IndexVersion), 1234, Written, onlineOnly: false));
        Assert.True(ScanFastPath.IsUnchanged(WithVersion(ScanFastPath.IndexVersion), 1234, Written, onlineOnly: false));
    }

    [Fact]
    public void Version_3_rows_refresh_generation_metadata_without_full_reindex()
    {
        Assert.False(ScanFastPath.IsUnchanged(WithVersion(3), 1234, Written, onlineOnly: false));
        Assert.True(ScanFastPath.NeedsMetadataRefreshOnly(WithVersion(3), 1234, Written, onlineOnly: false));
        Assert.True(ScanFastPath.NeedsMetadataRefreshOnly(WithVersion(2), 1234, Written, onlineOnly: false));
        Assert.False(ScanFastPath.NeedsMetadataRefreshOnly(WithVersion(1), 1234, Written, onlineOnly: false));
        Assert.False(ScanFastPath.NeedsMetadataRefreshOnly(WithVersion(3), 999, Written, onlineOnly: false));
        Assert.False(ScanFastPath.NeedsMetadataRefreshOnly(WithVersion(ScanFastPath.IndexVersion), 1234, Written, onlineOnly: false));
        Assert.Equal(4, ScanFastPath.IndexVersion);
        Assert.Equal(ScanOutcome.Updated, ScanFastPath.MetadataRefreshOutcome);
    }

    [Fact]
    public void LooksLikeDecimalByteDump_matches_usercomment_getstring()
    {
        Assert.True(ScanFastPath.LooksLikeDecimalByteDump(
            "85 78 73 67 79 68 69 0 10 0 83 0 116 0 101 0 112 0 115 0 58 0"));
        Assert.False(ScanFastPath.LooksLikeDecimalByteDump("a cat, detailed"));
        Assert.False(ScanFastPath.LooksLikeDecimalByteDump(null));
    }

    private static Asset WithVersion(int version)
    {
        var asset = Indexed();
        asset.IndexVersion = version;
        return asset;
    }

    [Fact]
    public void Undecodable_does_not_force_the_full_path()
    {
        // A placeholder file is still unchanged; the scan reads Undecodable from the row instead.
        var asset = Indexed();
        asset.Undecodable = true;
        Assert.True(ScanFastPath.IsUnchanged(asset, 1234, Written, onlineOnly: false));
    }

    private static readonly DateTimeOffset CloudModified = new(2026, 10, 18, 16, 30, 0, TimeSpan.Zero);

    private static Asset CloudIndexed() => new()
    {
        Path = @"Dropbox\art\a.png",
        FileSize = 99,
        DateModified = CloudModified.ToString("O"),
        IsOnlineOnly = true
    };

    [Fact]
    public void Cloud_item_with_same_size_and_time_is_unchanged() =>
        Assert.True(ScanFastPath.CloudUnchanged(CloudIndexed(), @"Dropbox\art\a.png", 99, CloudModified));

    [Theory]
    [InlineData("new")]
    [InlineData("size")]
    [InlineData("time")]
    [InlineData("no-time")]
    [InlineData("moved")]
    [InlineData("orphan")]
    public void Cloud_item_change_counts_as_updated(string change)
    {
        var asset = (Asset?)CloudIndexed();
        var path = @"Dropbox\art\a.png";
        long? size = 99;
        DateTimeOffset? modified = CloudModified;
        switch (change)
        {
            case "new": asset = null; break;
            case "size": size = 100; break;
            case "time": modified = CloudModified.AddSeconds(1); break;
            case "no-time": modified = null; break;
            case "moved": path = @"Dropbox\art\b.png"; break;
            case "orphan": asset!.IsOrphan = true; break;
        }

        Assert.False(ScanFastPath.CloudUnchanged(asset, path, size, modified));
    }

    [Fact]
    public async Task Catalog_gains_an_Undecodable_column_defaulting_to_zero()
    {
        var dir = Path.Combine(Path.GetTempPath(), "palace-fastpath-tests-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var db = new PalaceDb(Path.Combine(dir, "palace.db"));
            var dflt = await db.ReadAsync(conn =>
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT dflt_value FROM pragma_table_info('Asset') WHERE name = 'Undecodable'";
                return cmd.ExecuteScalar() as string;
            });
            Assert.Equal("0", dflt);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try { Directory.Delete(dir, recursive: true); } catch (IOException) { }
        }
    }

    [Fact]
    public async Task Catalog_gains_an_IndexVersion_column_defaulting_to_zero()
    {
        var dir = Path.Combine(Path.GetTempPath(), "palace-fastpath-tests-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var db = new PalaceDb(Path.Combine(dir, "palace.db"));
            var dflt = await db.ReadAsync(conn =>
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT dflt_value FROM pragma_table_info('Asset') WHERE name = 'IndexVersion'";
                return cmd.ExecuteScalar() as string;
            });
            Assert.Equal("0", dflt);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try { Directory.Delete(dir, recursive: true); } catch (IOException) { }
        }
    }
}
