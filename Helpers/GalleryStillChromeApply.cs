using Palace.Models;

namespace Palace.Helpers;

/// <summary>
/// Still chrome fields consumers read at the <c>StillRevision</c> signal
/// (Wimbly R13/R14). <see cref="GalleryViewModel"/> and settled tests share this.
/// CanScrubGif stays on the VM via <c>ApplyGifState</c> — not part of this snapshot.
/// </summary>
public readonly record struct GalleryStillChromeSnapshot(
    string? CurrentPath,
    string? PreviewImageUri,
    GallerySurface Surface,
    bool IsImage,
    bool IsVideo,
    bool IsMissing,
    bool CanScale,
    ImageScaling Scaling);

/// <summary>
/// Production still-chrome computation for <c>LoadCurrentAsync</c> UI apply.
/// </summary>
public static class GalleryStillChromeApply
{
    /// <summary>Empty library / clear chrome.</summary>
    public static GalleryStillChromeSnapshot ForEmpty() =>
        new(
            CurrentPath: null,
            PreviewImageUri: null,
            Surface: GallerySurface.None,
            IsImage: false,
            IsVideo: false,
            IsMissing: false,
            CanScale: false,
            Scaling: ImageScaling.Fit);

    /// <summary>
    /// Item chrome: path / Surface / IsImage / Scaling for a settled still
    /// (or video/mesh when those resolve).
    /// </summary>
    public static GalleryStillChromeSnapshot ForItem(
        AssetKind kind,
        bool playableVideo,
        string? itemPath,
        string? stillPath,
        string? previewUrl,
        ImageScaling priorScaling,
        bool keepZoomBetweenImages,
        ImageScaling defaultZoomMode)
    {
        var currentPath = playableVideo ? itemPath : stillPath;
        var previewImageUri = previewUrl ?? stillPath;
        var surface = AssetKindRegistry.ResolveSurface(
            kind,
            playableVideo,
            hasStillOrPreview: !string.IsNullOrEmpty(previewImageUri)
                || !string.IsNullOrEmpty(stillPath));
        var isVideo = surface == GallerySurface.Video;
        var isImage = surface == GallerySurface.Still;
        var isMissing = surface == GallerySurface.None
            && currentPath is null
            && string.IsNullOrEmpty(previewImageUri);
        var canScale = !playableVideo
            && (!string.IsNullOrEmpty(previewImageUri) || !string.IsNullOrEmpty(stillPath));
        var scaling = GalleryScale.StickyScalingAfterStillOpen(
            priorScaling,
            keepZoomBetweenImages,
            defaultZoomMode);
        return new(
            currentPath,
            previewImageUri,
            surface,
            isImage,
            isVideo,
            isMissing,
            canScale,
            scaling);
    }
}
