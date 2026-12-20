namespace Palace.Helpers;

/// <summary>
/// When the gallery overlay is open, Left/Right must navigate prev/next even if focus
/// has not landed on <c>GrdGalleryOverlay</c> yet (Library root tunnels PreviewKeyDown first).
/// </summary>
public static class GalleryOverlayArrowKeys
{
    public enum HorizontalNavAction
    {
        None = 0,
        BlockInReview,
        GoPrevious,
        GoNext
    }

    public static bool IsHorizontalNavKey(int virtualKey) =>
        virtualKey is 37 or 39; // VirtualKey.Left / Right

    public static bool ShouldRouteFromLibraryRoot(bool overlayOpen) => overlayOpen;

    public static HorizontalNavAction ClassifyHorizontalNav(
        int virtualKey,
        bool isReviewMode,
        ViewerFocusZone focusZone,
        bool focusIsTextInput,
        bool focusIsGifSlider,
        bool volumeControlOwnsFocus)
    {
        if (!IsHorizontalNavKey(virtualKey))
        {
            return HorizontalNavAction.None;
        }

        if (isReviewMode)
        {
            return HorizontalNavAction.BlockInReview;
        }

        if (!ViewerFocusCycle.AllowsArrowNavigate(focusZone))
        {
            return HorizontalNavAction.None;
        }

        if (GifFrames.PassesGifSliderArrows(focusIsGifSlider, virtualKey))
        {
            return HorizontalNavAction.None;
        }

        if (GalleryVolume.PassesVolumeFocusKeys(volumeControlOwnsFocus, virtualKey))
        {
            return HorizontalNavAction.None;
        }

        if (focusIsTextInput)
        {
            return HorizontalNavAction.None;
        }

        return virtualKey == 37
            ? HorizontalNavAction.GoPrevious
            : HorizontalNavAction.GoNext;
    }
}