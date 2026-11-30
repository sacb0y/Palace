using Palace.Models;

namespace Palace.Helpers;

/// <summary>
/// When GalleryWindow (and later overlay) may host Smooth instead of the legacy
/// still surface. WinUI-free for <c>Palace.Tests</c>. Default setting stays off.
/// GIF / video / audio / mesh stay on the legacy stage for PR C.
/// </summary>
public static class SmoothStillGate
{
    /// <summary>
    /// True when Smooth should own the still stage for this gallery item.
    /// Setting off → always false (legacy path). GIF stays legacy even when on.
    /// </summary>
    public static bool ShouldHostStill(
        bool smoothPresenterEnabled,
        GallerySurface surface,
        AssetKind kind)
    {
        if (!smoothPresenterEnabled)
        {
            return false;
        }

        if (surface != GallerySurface.Still)
        {
            return false;
        }

        // Stills only — animated GIF keeps GalleryStillSurface + scrub chrome.
        return kind == AssetKind.Image;
    }

    /// <summary>Legacy still surface stays visible when Smooth does not host.</summary>
    public static bool ShouldBindLegacyStill(
        bool smoothPresenterEnabled,
        GallerySurface surface,
        AssetKind kind) =>
        surface == GallerySurface.Still
        && !ShouldHostStill(smoothPresenterEnabled, surface, kind);
}
