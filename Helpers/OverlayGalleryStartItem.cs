using Palace.Models;

namespace Palace.Helpers;

/// <summary>
/// Resolve the asset a viewer-overlay command should act on when
/// <c>CommandParameter</c> is null (GPU mosaic may not refresh <c>SelectedAsset</c>).
/// </summary>
public static class OverlayGalleryStartItem
{
    public static AssetItem? Resolve(
        AssetItem? commandParameter,
        bool overlayOpen,
        AssetItem? overlayCurrent,
        AssetItem? overlayIndexedItem,
        AssetItem? selectedAsset,
        AssetItem? selectionLastNonHeader)
    {
        var overlayItem = overlayCurrent ?? overlayIndexedItem;
        return OverlayGalleryStartItemPolicy.ClassifyPick(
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
                OverlayGalleryStartItemPolicy.StartPick.CommandParameter => commandParameter,
                OverlayGalleryStartItemPolicy.StartPick.Overlay => overlayItem,
                OverlayGalleryStartItemPolicy.StartPick.SelectedAsset => selectedAsset,
                OverlayGalleryStartItemPolicy.StartPick.SelectionLast => selectionLastNonHeader,
                _ => null
            };
    }
}