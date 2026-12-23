using Palace.Models;

namespace Palace.Helpers;

/// <summary>One live 3D slot: inline overlay or separate window (WWAS-20 §1.1).</summary>
public static class Mesh3dSlotPolicy
{
    public enum PopOutFromInline
    {
        HandOffToWindow,
        WindowAlreadyShowingOther
    }

    public enum OpenInlineWhileWindow
    {
        CloseWindowOpenInlineResetView,
        WindowStays
    }

    /// <summary>Opening inline while a mesh window is open closes the window (design default).</summary>
    public static OpenInlineWhileWindow ResolveOpenInlineWhileWindow(bool meshWindowOpen) =>
        meshWindowOpen ? OpenInlineWhileWindow.CloseWindowOpenInlineResetView : OpenInlineWhileWindow.WindowStays;

    public static PopOutFromInline ResolvePopOut(bool inlineOpen, bool sameModelInline) =>
        inlineOpen && sameModelInline
            ? PopOutFromInline.HandOffToWindow
            : PopOutFromInline.WindowAlreadyShowingOther;

    /// <summary>
    /// Pop-out camera hand-off from the inline overlay. Uses the synchronous start
    /// <paramref name="popOutItemKind"/> / <paramref name="popOutItemPath"/> — not
    /// <c>GalleryViewModel.IsMesh</c> (async load may not have finished).
    /// </summary>
    public static bool ShouldHandOffPopOutFromInline(
        bool inlineOverlayOpen,
        string? inlineOverlayPath,
        AssetKind popOutItemKind,
        string? popOutItemPath)
    {
        if (!inlineOverlayOpen || string.IsNullOrEmpty(inlineOverlayPath))
        {
            return false;
        }

        if (AssetKindRegistry.Get(popOutItemKind).DefaultSurface != GallerySurface.Mesh)
        {
            return false;
        }

        if (string.IsNullOrEmpty(popOutItemPath))
        {
            return false;
        }

        return string.Equals(inlineOverlayPath, popOutItemPath, StringComparison.OrdinalIgnoreCase);
    }
}