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
    /// True when this still is undecodable (placeholder mosaic, or header is
    /// not the claimed image format) and the path-keyed large preview is missing.
    /// </summary>
    public static bool NeedsPathKeyedPlaceholder(string filePath, string mosaicThumbPath, string? largePreviewPath)
    {
        if (string.IsNullOrEmpty(filePath) || string.IsNullOrEmpty(mosaicThumbPath))
        {
            return false;
        }

        if (!string.IsNullOrEmpty(largePreviewPath) && File.Exists(largePreviewPath))
        {
            return false;
        }

        if (ThumbStatus.Read(mosaicThumbPath) == true)
        {
            return true;
        }

        return HeaderIsNotAnImage(filePath);
    }

    private static bool HeaderIsNotAnImage(string filePath)
    {
        try
        {
            if (!File.Exists(filePath))
            {
                return false;
            }

            var head = new byte[64];
            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var n = fs.Read(head, 0, head.Length);
            return StillDecode.IsNotAnImage(head.AsSpan(0, n), PathSafe.Extension(filePath));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
