using Palace.Models;

namespace Palace.Helpers;

/// <summary>
/// Resolve the asset a viewer-overlay command should act on when
/// <c>CommandParameter</c> is null (GPU mosaic may not refresh <c>SelectedAsset</c>).
/// </summary>
public static class OverlayGalleryStartItem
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

    public static AssetItem? Resolve(
        AssetItem? commandParameter,
        bool overlayOpen,
        AssetItem? overlayCurrent,
        AssetItem? overlayIndexedItem,
        AssetItem? selectedAsset,
        AssetItem? selectionLastNonHeader)
    {
        var overlayItem = overlayCurrent ?? overlayIndexedItem;
        return ClassifyPick(
                commandParameter is not null,
                commandParameter?.IsFolderHeader == true,
                overlayOpen,
                overlayItem is not null,
                overlayItem?.IsFolderHeader == true,
                selectedAsset is not null,
                selectedAsset?.IsFolderHeader == true,
                selectionLastNonHeader is not null,
                selectionLastNonHeader?.IsFolderHeader == true)
            switch
            {
                StartPick.CommandParameter => commandParameter,
                StartPick.Overlay => overlayItem,
                StartPick.SelectedAsset => selectedAsset,
                StartPick.SelectionLast => selectionLastNonHeader,
                _ => null
            };
    }
}