using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

public sealed class SmoothArmPreviewCacheTests
{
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
