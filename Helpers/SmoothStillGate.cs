using Palace.Models;

namespace Palace.Helpers;

/// <summary>
/// When GalleryWindow may host Smooth instead of the legacy still surface.
/// WinUI-free for <c>Palace.Tests</c>. GalleryWindow still images always prefer
/// Smooth (transition D); GIF / cloud-online preview / decode-fail stay legacy.
/// Library and Tags overlays keep <c>GalleryStillSurface</c> separately.
/// </summary>
public static class SmoothStillGate
{
    /// <summary>
    /// True when Smooth should own the GalleryWindow still stage.
    /// Animated GIF, cloud/online preview stills, and forced legacy (decode fail)
    /// stay on <c>GalleryStillSurface</c>.
    /// </summary>
    public static bool ShouldHostStill(
        GallerySurface surface,
        AssetKind kind,
        bool isCloudOrOnlinePreview,
        bool forceLegacy = false)
    {
        if (forceLegacy)
        {
            return false;
        }

        if (surface != GallerySurface.Still)
        {
            return false;
        }

        if (isCloudOrOnlinePreview)
        {
            return false;
        }

        // Stills only — animated GIF keeps GalleryStillSurface + scrub chrome.
        return kind == AssetKind.Image;
    }

    /// <summary>Legacy still surface stays visible when Smooth does not host.</summary>
    public static bool ShouldBindLegacyStill(
        GallerySurface surface,
        AssetKind kind,
        bool isCloudOrOnlinePreview,
        bool forceLegacy = false) =>
        surface == GallerySurface.Still
        && !ShouldHostStill(surface, kind, isCloudOrOnlinePreview, forceLegacy);
}
