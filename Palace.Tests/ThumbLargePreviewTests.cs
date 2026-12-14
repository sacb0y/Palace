using System.Security.Cryptography;
using System.Text;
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

    /// <summary>PNG signature then truncated payload — header sniff says image; ThumbStatus drives the predicate.</summary>
    private static readonly byte[] TruncatedPngWithSignature =
        [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D];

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
    public void PathKey_MatchesViewerLargePreviewLookup_Format()
    {
        // Viewer ExistingLargePreviewForPath / LargePreviewPathFor use LargePreviewFileName.
        // Dropping ToUpperInvariant, the 'p' prefix, or the _lg suffix must fail.
        const string path = @"C:\Library\Still\Photo.PNG";
        var expectedDigest = Convert.ToHexString(
            SHA1.HashData(Encoding.UTF8.GetBytes(path.ToUpperInvariant())));
        var key = ThumbLargePreview.PathKey(path);

        Assert.Equal("p" + expectedDigest, key);
        Assert.StartsWith("p", key, StringComparison.Ordinal);
        Assert.Equal(ThumbLargePreview.PathKey(path.ToLowerInvariant()), key);
        Assert.Equal(ThumbLargePreview.PathKey(path.ToUpperInvariant()), key);
        Assert.Equal(
            key + ThumbLargePreview.LargePreviewSuffix + ".jpg",
            ThumbLargePreview.LargePreviewFileName(path));
        Assert.Equal(
            Path.Combine(_thumbs, key + "_lg.jpg"),
            ThumbLargePreview.LargePreviewPath(_thumbs, path));

        var thumbsCs = StripCSharpComments(
            File.ReadAllText(Path.Combine(RepoRoot(), "Services", "ThumbnailService.cs")));
        Assert.Matches(
            @"LargePreviewPathFor\s*\([^)]*\)[\s\S]*?ThumbLargePreview\.LargePreviewFileName\s*\(\s*filePath\s*\)",
            thumbsCs);
        Assert.Matches(
            @"ExistingLargePreviewForPath\s*\([^)]*\)[\s\S]*?LargePreviewPathFor\s*\(",
            thumbsCs);
        Assert.Matches(
            @"DisplayPathFor\s*\([^)]*\)[\s\S]*?ExistingLargePreviewForPath\s*\(",
            thumbsCs);
    }

    [Fact]
    public void MissingPathKeyedLargePreview_IsTrueWhenAbsent_FalseWhenPresent()
    {
        Assert.True(ThumbLargePreview.MissingPathKeyedLargePreview(null));
        Assert.True(ThumbLargePreview.MissingPathKeyedLargePreview(""));
        Assert.True(ThumbLargePreview.MissingPathKeyedLargePreview(Path.Combine(_thumbs, "nope_lg.jpg")));

        var lg = Path.Combine(_thumbs, "present_lg.jpg");
        File.WriteAllBytes(lg, TinyJpeg);
        Assert.False(ThumbLargePreview.MissingPathKeyedLargePreview(lg));
    }

    [Fact]
    public void ThumbnailService_NeedsLargePreviewBackfill_UsesNeedsPathKeyedPlaceholderFromMosaic()
    {
        // ThumbnailService is WinUI-hosted and not linked into Palace.Tests.
        // Strip comments; whitespace-tolerant so CRLF checkout still matches.
        // Assert the exact undecodable OR clause — a leading false && or a
        // commented-out call must not survive.
        var cs = StripCSharpComments(
            File.ReadAllText(Path.Combine(RepoRoot(), "Services", "ThumbnailService.cs")));

        Assert.Matches(
            @"!NeedsLargePreviewBackfill\s*\(\s*kind\s*,\s*filePath\s*,\s*dest\s*\)",
            cs);
        Assert.Matches(
            @"NeedsLargePreviewBackfill\s*\(\s*Models\.AssetKind\s+kind\s*,\s*string\s+filePath\s*,\s*string\s+mosaicDest\s*\)\s*=>",
            cs);
        Assert.Matches(
            @"\|\|\s*\(\s*!CloudFile\.IsOnlineOnly\s*\(\s*filePath\s*\)\s*"
            + @"&&\s*ThumbLargePreview\.NeedsPathKeyedPlaceholderFromMosaic\s*\(\s*"
            + @"mosaicDest\s*,\s*LargePreviewPathFor\s*\(\s*filePath\s*\)\s*\)\s*\)",
            cs);
        Assert.DoesNotContain("EnsureUndecodablePathKeyedPlaceholderAsync", cs, StringComparison.Ordinal);
        Assert.DoesNotContain("EnsurePathKeyedPlaceholder", cs, StringComparison.Ordinal);
    }

    [Fact]
    public void ThumbnailService_NotAnImageWriter_WritesPathKeyedLargePreview()
    {
        // IsNotAnImage branch must EncodeBgraJpegAsync the path-keyed _lg (line ~642).
        // Skipping that write leaves the viewer BitmapImaging the corrupt original.
        var cs = StripCSharpComments(
            File.ReadAllText(Path.Combine(RepoRoot(), "Services", "ThumbnailService.cs")));

        Assert.Matches(
            @"if\s*\(\s*StillDecode\.IsNotAnImage\s*\(\s*head\s*,\s*ext\s*\)\s*\)\s*\{[\s\S]*?"
            + @"EncodeBgraJpegAsync\s*\(\s*ph\.Bgra!\s*,\s*ph\.Width\s*,\s*ph\.Height\s*,\s*"
            + @"LargePreviewPathFor\s*\(\s*filePath\s*\)\s*\)",
            cs);
    }

    [Fact]
    public void ScanService_PassesMosaicAndPathKeyedLargePreview_ToNeedsCurrentThumb()
    {
        var cs = StripCSharpComments(
            File.ReadAllText(Path.Combine(RepoRoot(), "Services", "ScanService.cs")));

        Assert.Matches(
            @"ThumbLargePreview\.LargePreviewPath\s*\(\s*_thumbs\.Root\s*,\s*file\s*\)",
            cs);
        Assert.Matches(
            @"_thumbs\.PathForHash\s*\(\s*contentHash\s*\)",
            cs);
        Assert.Matches(
            @"NeedsCurrentThumb\s*\(\s*existing\s*,\s*mosaicPath\s*,\s*pathKeyedLg\s*\)",
            cs);
    }

    [Fact]
    public void NeedsPathKeyedPlaceholderFromMosaic_RequiresPlaceholderMosaicAndMissingLg()
    {
        Assert.False(ThumbLargePreview.NeedsPathKeyedPlaceholderFromMosaic(null, null));

        var mosaic = Path.Combine(_thumbs, "from-mosaic.jpg");
        File.WriteAllBytes(mosaic, TinyJpeg);
        Assert.False(ThumbLargePreview.NeedsPathKeyedPlaceholderFromMosaic(mosaic, null)); // no status

        ThumbStatus.Write(mosaic, isPlaceholder: false);
        Assert.False(ThumbLargePreview.NeedsPathKeyedPlaceholderFromMosaic(mosaic, null));

        ThumbStatus.Write(mosaic, isPlaceholder: true);
        Assert.True(ThumbLargePreview.NeedsPathKeyedPlaceholderFromMosaic(mosaic, null));

        var lg = Path.Combine(_thumbs, "from-mosaic_lg.jpg");
        File.WriteAllBytes(lg, TinyJpeg);
        Assert.False(ThumbLargePreview.NeedsPathKeyedPlaceholderFromMosaic(mosaic, lg));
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
    public void NeedsPathKeyedPlaceholder_TruncatedPngWithSignature_UsesThumbStatusBranch()
    {
        // Valid PNG signature → HeaderIsNotAnImage is false; ThumbStatus==true must still win.
        var file = Path.Combine(_dir, "truncated.png");
        File.WriteAllBytes(file, TruncatedPngWithSignature);
        Assert.False(StillDecode.IsNotAnImage(TruncatedPngWithSignature, ".png"));

        var mosaic = Path.Combine(_thumbs, "truncated-hash.jpg");
        File.WriteAllBytes(mosaic, TinyJpeg);
        ThumbStatus.Write(mosaic, isPlaceholder: true);
        Assert.Equal(true, ThumbStatus.Read(mosaic));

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

        Assert.False(ThumbLargePreview.MissingPathKeyedLargePreview(lg));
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
