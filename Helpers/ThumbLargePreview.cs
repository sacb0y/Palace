using System.Security.Cryptography;
using System.Text;

namespace Palace.Helpers;

/// <summary>
/// Path-keyed large-preview cache names and the undecodable-placeholder
/// backfill predicate used when a content-hash mosaic thumb is already cached
/// from another path. The mosaic JPEG is hash-keyed and shared; the large
/// preview is <c>p&lt;SHA1(upper(full path))&gt;_lg.jpg</c> and must exist per
/// path so the legacy viewer shows the gray-X tile instead of BitmapImaging
/// the corrupt original. ThumbnailService folds this into
/// <c>NeedsLargePreviewBackfill</c> so a missing path-keyed <c>_lg</c> makes
/// the cache miss and the existing placeholder-tile writer runs.
/// <see cref="NeedsPathKeyedPlaceholderFromMosaic"/> is the cheap gate
/// (File.Exists + ThumbStatus, no decode) shared with
/// <c>ScanFastPath.NeedsCurrentThumb</c> so a rescan only forces a thumb pass
/// when regeneration can actually write the <c>_lg</c>.
/// </summary>
public static class ThumbLargePreview
{
    public const string LargePreviewSuffix = "_lg";

    /// <summary>Same digest ThumbnailService uses for the path-keyed large preview.</summary>
    public static string PathKey(string filePath) =>
        "p" + Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(filePath.ToUpperInvariant())));

    public static string LargePreviewFileName(string filePath) =>
        ThumbFileName.FileName(PathKey(filePath), LargePreviewSuffix);

    public static string LargePreviewPath(string thumbsRoot, string filePath) =>
        Path.Combine(thumbsRoot, LargePreviewFileName(filePath));

    /// <summary>
    /// Cheap half: path-keyed large preview is absent (File.Exists only).
    /// </summary>
    public static bool MissingPathKeyedLargePreview(string? largePreviewPath) =>
        string.IsNullOrEmpty(largePreviewPath) || !File.Exists(largePreviewPath);

    /// <summary>
    /// True when a content-hash placeholder mosaic exists and the path-keyed
    /// <c>_lg</c> is missing — the IsNotAnImage placeholder writer can then
    /// create the <c>_lg</c>. File.Exists + <see cref="ThumbStatus"/> only;
    /// no decode. Shared by <c>NeedsLargePreviewBackfill</c> and
    /// <c>ScanFastPath.NeedsCurrentThumb</c>. Rows without a placeholder mosaic
    /// (truncated PNG/JPEG with a valid signature, HEIC/AVIF with no codec,
    /// WIC failures) return false so rescans do not re-index forever.
    /// </summary>
    public static bool NeedsPathKeyedPlaceholderFromMosaic(string? mosaicThumbPath, string? largePreviewPath) =>
        MissingPathKeyedLargePreview(largePreviewPath)
        && !string.IsNullOrEmpty(mosaicThumbPath)
        && File.Exists(mosaicThumbPath)
        && ThumbStatus.Read(mosaicThumbPath) == true;
}
