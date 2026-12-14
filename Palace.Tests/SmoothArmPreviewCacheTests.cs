using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

public sealed class SmoothArmPreviewCacheTests
{
    [Fact]
    public void Prefetch_Exif6Source_StoresOrientedEntry_AndHitsOnRevisit()
    {
        var chosen = SmoothArmPreview.SelectPrefetchThumbPath(
            "C:\\photos\\exif6.jpg",
            largePreviewPath: null,
            largePreviewExists: false,
            thumbPath: "C:\\thumbs\\mosaic.jpg",
            thumbExists: true,
            orientation: 6);
        Assert.Equal("C:\\photos\\exif6.jpg", chosen);

        var path = Path.Combine(Path.GetTempPath(), "palace-exif6-" + Guid.NewGuid().ToString("N") + ".jpg");
        try
        {
            File.WriteAllBytes(path, new byte[] { 4, 5, 6, 7 });
            var stamp = SmoothArmPreviewCache.ReadStamp(path);
            Assert.NotNull(stamp);
            var cache = new SmoothArmPreviewCache();
            // Oriented EXIF 6 preview is stored with swapped display size.
            cache.Store(path, new byte[] { 1, 2, 3, 4 }, 800, 1200, 6, 12000, 8000, 2, stamp.Value);
            var first = cache.ProbeForShow(path, stamp.Value);
            Assert.True(first.Hit);
            Assert.Equal(6, first.Orientation);
            Assert.Equal(12000, first.StorageW);
            Assert.Equal(8000, first.StorageH);
            Assert.True(cache.TryGet(path, stamp.Value, out var entry));
            Assert.Equal(800, entry.Width);
            Assert.Equal(1200, entry.Height);

            var revisit = cache.ProbeForShow(path, stamp.Value);
            Assert.True(revisit.Hit);
            Assert.Equal(6, revisit.Orientation);
            Assert.True(cache.ContainsValid(path, stamp.Value));
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public void StaleLargePreview_ForEditedPath_IsNotUsed()
    {
        var dir = Path.Combine(Path.GetTempPath(), "palace-stale-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var source = Path.Combine(dir, "edited.jpg");
        var thumb = Path.Combine(dir, "edited_lg.jpg");
        try
        {
            File.WriteAllBytes(source, new byte[] { 1, 2, 3, 4 });
            File.WriteAllBytes(thumb, new byte[] { 9, 9, 9 });
            File.SetLastWriteTimeUtc(thumb, DateTime.UtcNow);
            var recorded = new FileInfo(source).Length;
            Assert.True(SmoothArmPreview.FallbackThumbIsCurrent(source, thumb, recorded));

            File.WriteAllBytes(source, new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 });
            File.SetLastWriteTimeUtc(source, DateTime.UtcNow.AddMinutes(1));
            Assert.False(SmoothArmPreview.FallbackThumbIsCurrent(source, thumb, recorded));
            Assert.False(SmoothArmPreview.FallbackThumbIsCurrent(
                DateTime.UtcNow,
                8,
                DateTime.UtcNow,
                recordedSourceLength: 4));
        }
        finally
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }

    [Fact]
    public void StaleCachedThumb_StampMiss_DoesNotBlockThumbDecode()
    {
        var path = Path.Combine(Path.GetTempPath(), "palace-n1-" + Guid.NewGuid().ToString("N") + ".bin");
        try
        {
            File.WriteAllBytes(path, new byte[] { 1, 2, 3, 4 });
            var stamp = SmoothArmPreviewCache.ReadStamp(path);
            Assert.NotNull(stamp);
            var cache = new SmoothArmPreviewCache();
            cache.Store(path, new byte[] { 9, 9, 9, 9 }, 2, 2, 1, 40, 30, 1, stamp.Value);
            Assert.True(cache.Contains(path));
            Assert.True(cache.ContainsValid(path, stamp.Value));

            File.WriteAllBytes(path, new byte[] { 8, 8, 8, 8 });
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(3));
            var edited = SmoothArmPreviewCache.ReadStamp(path);
            Assert.NotNull(edited);
            Assert.False(cache.ContainsValid(path, edited.Value));
            Assert.False(cache.Contains(path));
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public void StampMiss_FallsThroughToThumbDecode()
    {
        var path = Path.Combine(Path.GetTempPath(), "palace-n1-direct-" + Guid.NewGuid().ToString("N") + ".bin");
        try
        {
            File.WriteAllBytes(path, new byte[] { 1, 2, 3, 4 });
            var stamp = SmoothArmPreviewCache.ReadStamp(path);
            Assert.NotNull(stamp);
            var cache = new SmoothArmPreviewCache();
            cache.Store(path, new byte[] { 7, 7, 7, 7 }, 2, 2, 6, 80, 60, 3, stamp.Value);

            File.WriteAllBytes(path, new byte[] { 1, 2, 3, 4, 5 });
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(4));
            var edited = SmoothArmPreviewCache.ReadStamp(path);
            Assert.NotNull(edited);

            var showCached = cache.ContainsValid(path, edited.Value);
            Assert.False(showCached);
            var fallThroughToThumbDecode = !showCached;
            Assert.True(fallThroughToThumbDecode);
            var probe = cache.ProbeForShow(path, edited.Value);
            Assert.False(probe.Hit);
            Assert.Equal(0, probe.Orientation);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public void Fallback_SameLengthEdit_IsStaleWhenSourceIsNewer()
    {
        var dir = Path.Combine(Path.GetTempPath(), "palace-e2a-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var source = Path.Combine(dir, "same.jpg");
        var thumb = Path.Combine(dir, "same_lg.jpg");
        try
        {
            File.WriteAllBytes(source, new byte[] { 1, 2, 3, 4 });
            File.WriteAllBytes(thumb, new byte[] { 9, 9, 9 });
            var recorded = new FileInfo(source).Length;
            File.SetLastWriteTimeUtc(thumb, DateTime.UtcNow);
            File.SetLastWriteTimeUtc(source, DateTime.UtcNow.AddMinutes(-1));
            Assert.True(SmoothArmPreview.FallbackThumbIsCurrent(source, thumb, recorded));

            File.WriteAllBytes(source, new byte[] { 4, 3, 2, 1 });
            File.SetLastWriteTimeUtc(source, DateTime.UtcNow.AddMinutes(2));
            Assert.Equal(recorded, new FileInfo(source).Length);
            Assert.False(SmoothArmPreview.FallbackThumbIsCurrent(source, thumb, recorded));
        }
        finally
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }

    [Fact]
    public void Fallback_FirstVisit_MtimeOnlyEdit_IsStale()
    {
        var thumbTime = DateTime.UtcNow;
        var sourceTime = thumbTime.AddMinutes(1);
        var length = SmoothArmPreview.RecordedLengthForFreshness(
            hasRecorded: false, recorded: 0, currentLength: 4, cachedLength: null);
        Assert.Equal(4, length);
        Assert.False(SmoothArmPreview.FallbackThumbIsCurrent(
            sourceTime, sourceLength: 4, thumbTime, recordedSourceLength: length));
    }

    [Fact]
    public void Fallback_FirstVisit_LengthOnlyEdit_IsStale()
    {
        var when = DateTime.UtcNow;
        var recorded = SmoothArmPreview.RecordedLengthForFreshness(
            hasRecorded: false, recorded: 0, currentLength: 8, cachedLength: 4);
        Assert.Equal(4, recorded);
        Assert.False(SmoothArmPreview.FallbackThumbIsCurrent(
            when, sourceLength: 8, thumbMtimeUtc: when, recordedSourceLength: recorded));
        Assert.True(SmoothArmPreview.FallbackThumbIsCurrent(
            when, sourceLength: 4, thumbMtimeUtc: when, recordedSourceLength: 4));
    }

    [Fact]
    public void EditedFile_SamePath_MissesAndDoesNotReturnStaleOrientationOrAspect()
    {
        var path = Path.Combine(Path.GetTempPath(), "palace-arm-cache-" + Guid.NewGuid().ToString("N") + ".bin");
        try
        {
            File.WriteAllBytes(path, new byte[] { 1, 2, 3, 4 });
            var stamp = SmoothArmPreviewCache.ReadStamp(path);
            Assert.NotNull(stamp);

            var cache = new SmoothArmPreviewCache();
            cache.Store(path, new byte[] { 9, 9, 9, 9 }, 2, 2, 6, 4000, 3000, 1, stamp.Value);

            var hit = cache.ProbeForShow(path, stamp.Value);
            Assert.True(hit.Hit);
            Assert.Equal(6, hit.Orientation);
            Assert.Equal(4000, hit.StorageW);
            Assert.Equal(3000, hit.StorageH);

            File.WriteAllBytes(path, new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 });
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(2));
            var edited = SmoothArmPreviewCache.ReadStamp(path);
            Assert.NotNull(edited);
            Assert.NotEqual(stamp.Value.Length, edited.Value.Length);

            var miss = cache.ProbeForShow(path, edited.Value);
            Assert.False(miss.Hit);
            Assert.Equal(0, miss.Orientation);
            Assert.Equal(0, miss.StorageW);
            Assert.Equal(0, miss.StorageH);
            Assert.Equal(0, cache.Count);

            cache.Store(path, new byte[] { 1 }, 1, 1, 8, 1200, 800, 1, edited.Value);
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(5));
            var newer = SmoothArmPreviewCache.ReadStamp(path);
            Assert.NotNull(newer);
            var mtimeMiss = cache.ProbeForShow(path, newer.Value);
            Assert.False(mtimeMiss.Hit);
            Assert.Equal(0, mtimeMiss.Orientation);
            Assert.Equal(0, mtimeMiss.StorageW);
            Assert.Equal(0, mtimeMiss.StorageH);

            cache.Store(path, new byte[] { 2 }, 1, 1, 6, 12000, 8000, 1, newer.Value);
            var sameTime = File.GetLastWriteTimeUtc(path);
            File.WriteAllBytes(path, new byte[] { 1, 2, 3 });
            File.SetLastWriteTimeUtc(path, sameTime);
            var lengthStamp = SmoothArmPreviewCache.ReadStamp(path);
            Assert.NotNull(lengthStamp);
            Assert.Equal(newer.Value.MtimeUtcTicks, lengthStamp.Value.MtimeUtcTicks);
            Assert.NotEqual(newer.Value.Length, lengthStamp.Value.Length);
            Assert.False(cache.ContainsValid(path, lengthStamp.Value));
            var lengthMiss = cache.ProbeForShow(path, lengthStamp.Value);
            Assert.False(lengthMiss.Hit);
            Assert.Equal(0, lengthMiss.Orientation);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}
