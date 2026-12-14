using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

public sealed class ThumbLargePreviewTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "palace-thumblg-" + Guid.NewGuid().ToString("N"));
    private readonly string _thumbs;

    public ThumbLargePreviewTests()
    {
        Directory.CreateDirectory(_dir);
        _thumbs = Path.Combine(_dir, "thumbs");
        Directory.CreateDirectory(_thumbs);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    [Fact]
    public void Corrupt_copy_with_cached_content_hash_thumb_gets_path_keyed_large_placeholder()
    {
        var original = Path.Combine(_dir, "corrupt-a.png");
        File.WriteAllBytes(original, "not-an-image-payload"u8.ToArray());

        const string hash = "aabbccddeeff00112233445566778899aabbccdd";
        var mosaic = Path.Combine(_thumbs, ThumbFileName.FileName(hash));
        File.WriteAllBytes(mosaic, StillDecode.Placeholder(32).Bgra!);
        ThumbStatus.Write(mosaic, isPlaceholder: true);

        var originalLg = ThumbLargePreview.LargePreviewPath(_thumbs, original);
        File.WriteAllBytes(originalLg, File.ReadAllBytes(mosaic));
        ThumbStatus.Write(originalLg, isPlaceholder: true);

        var copy = Path.Combine(_dir, "corrupt-b.png");
        File.Copy(original, copy);

        var copyLg = ThumbLargePreview.LargePreviewPath(_thumbs, copy);
        Assert.False(File.Exists(copyLg));
        Assert.NotEqual(originalLg, copyLg);

        var written = ThumbLargePreview.EnsurePathKeyedPlaceholder(_thumbs, copy, mosaic);

        Assert.Equal(copyLg, written);
        Assert.True(File.Exists(copyLg));
        Assert.True(ThumbStatus.Read(copyLg));
        Assert.Equal(File.ReadAllBytes(mosaic), File.ReadAllBytes(copyLg));
        Assert.StartsWith("p", Path.GetFileName(copyLg), StringComparison.Ordinal);
        Assert.EndsWith("_lg.jpg", Path.GetFileName(copyLg), StringComparison.Ordinal);
    }
}
