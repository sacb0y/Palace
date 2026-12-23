namespace Palace.Helpers;

/// <summary>Precedence for overlay viewer commands when CommandParameter is null.</summary>
public static class OverlayGalleryStartItemPolicy
{
    public enum StartPick
    {
        None,
        CommandParameter,
        Overlay,
        SelectedAsset,
        SelectionLast
    }

    public static StartPick ClassifyPick(
        bool hasCommandParameter,
        bool commandIsFolderHeader,
        bool overlayOpen,
        bool hasOverlayItem,
        bool overlayIsFolderHeader,
        bool hasSelectedAsset,
        bool selectedIsFolderHeader,
        bool hasSelectionLast,
        bool selectionLastIsFolderHeader)
    {
        if (hasCommandParameter && !commandIsFolderHeader)
        {
            return StartPick.CommandParameter;
        }

        if (overlayOpen && hasOverlayItem && !overlayIsFolderHeader)
        {
            return StartPick.Overlay;
        }

        if (hasSelectedAsset && !selectedIsFolderHeader)
        {
            return StartPick.SelectedAsset;
        }

        if (hasSelectionLast && !selectionLastIsFolderHeader)
        {
            return StartPick.SelectionLast;
        }

        return StartPick.None;
    }
}