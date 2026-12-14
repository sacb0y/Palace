using System.Text.RegularExpressions;
using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

public sealed class ThumbLargePreviewTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "palace-thumblg-" + Guid.NewGuid().ToString("N"));
    private readonly string _thumbs;

    /// <summary>Minimal JPEG SOI…EOI — real bytes, not raw pixels named .jpg.</summary>
    private static readonly byte[] TinyJpeg =
        [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0, 1, 2, 3, 0xFF, 0xD9];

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

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Palace.csproj")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName
            ?? throw new DirectoryNotFoundException("Palace.csproj not found above the test output");
    }

    private static string StripCSharpComments(string source)
    {
        var noBlock = Regex.Replace(
            source,
            @"/\*.*?\*/",
            " ",
            RegexOptions.Singleline);
        return Regex.Replace(noBlock, @"//.*?$", " ", RegexOptions.Multiline);
    }

    [Fact]
    public void ThumbnailService_NeedsLargePreviewBackfill_CallsNeedsPathKeyedPlaceholderWithDest()
    {
        // ThumbnailService is WinUI-hosted and not linked into Palace.Tests.
        // Strip comments; whitespace-tolerant so CRLF checkout still matches.
        var cs = StripCSharpComments(
            File.ReadAllText(Path.Combine(RepoRoot(), "Services", "ThumbnailService.cs")));

        Assert.Matches(
            @"!NeedsLargePreviewBackfill\s*\(\s*kind\s*,\s*filePath\s*,\s*dest\s*\)",
            cs);
        Assert.Matches(
            @"ThumbLargePreview\.NeedsPathKeyedPlaceholder\s*\(\s*filePath\s*,\s*mosaicDest\s*,",
            cs);
        Assert.DoesNotContain("EnsureUndecodablePathKeyedPlaceholderAsync", cs, StringComparison.Ordinal);
        Assert.DoesNotContain("EnsurePathKeyedPlaceholder", cs, StringComparison.Ordinal);
    }

    [Fact]
    public void NeedsPathKeyedPlaceholder_CorruptFile_WithPlaceholderThumb_IsTrue()
    {
        var file = Path.Combine(_dir, "corrupt.png");
        File.WriteAllBytes(file, "not-an-image-payload"u8.ToArray());

        var mosaic = Path.Combine(_thumbs, "hash.jpg");
        File.WriteAllBytes(mosaic, TinyJpeg);
        ThumbStatus.Write(mosaic, isPlaceholder: true);

        Assert.True(ThumbLargePreview.NeedsPathKeyedPlaceholder(file, mosaic, largePreviewPath: null));
    }

    [Fact]
    public void NeedsPathKeyedPlaceholder_DecodableFile_WithRealThumb_IsFalse()
    {
        var file = Path.Combine(_dir, "ok.jpg");
        File.WriteAllBytes(file, TinyJpeg);

        var mosaic = Path.Combine(_thumbs, "ok-hash.jpg");
        File.WriteAllBytes(mosaic, TinyJpeg);
        ThumbStatus.Write(mosaic, isPlaceholder: false);

        Assert.False(ThumbLargePreview.NeedsPathKeyedPlaceholder(file, mosaic, largePreviewPath: null));
    }

    [Fact]
    public void NeedsPathKeyedPlaceholder_ExistingLargePreview_IsFalse()
    {
        var file = Path.Combine(_dir, "corrupt-with-lg.png");
        File.WriteAllBytes(file, "not-an-image-payload"u8.ToArray());

        var mosaic = Path.Combine(_thumbs, "lg-hash.jpg");
        File.WriteAllBytes(mosaic, TinyJpeg);
        ThumbStatus.Write(mosaic, isPlaceholder: true);

        var lg = ThumbLargePreview.LargePreviewPath(_thumbs, file);
        File.WriteAllBytes(lg, TinyJpeg);

        Assert.False(ThumbLargePreview.NeedsPathKeyedPlaceholder(file, mosaic, lg));
    }

    [Fact]
    public void NeedsPathKeyedPlaceholder_UnknownStatus_SniffsHeader()
    {
        var corrupt = Path.Combine(_dir, "unknown-corrupt.png");
        File.WriteAllBytes(corrupt, "not-an-image-payload"u8.ToArray());
        var corruptMosaic = Path.Combine(_thumbs, "unknown-corrupt.jpg");
        File.WriteAllBytes(corruptMosaic, TinyJpeg);
        // No ThumbStatus sidecar → unknown.

        Assert.Null(ThumbStatus.Read(corruptMosaic));
        Assert.True(ThumbLargePreview.NeedsPathKeyedPlaceholder(corrupt, corruptMosaic, largePreviewPath: null));

        var ok = Path.Combine(_dir, "unknown-ok.jpg");
        File.WriteAllBytes(ok, TinyJpeg);
        var okMosaic = Path.Combine(_thumbs, "unknown-ok.jpg");
        File.WriteAllBytes(okMosaic, TinyJpeg);

        Assert.Null(ThumbStatus.Read(okMosaic));
        Assert.False(ThumbLargePreview.NeedsPathKeyedPlaceholder(ok, okMosaic, largePreviewPath: null));
    }
}
