using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Palace.Helpers;
using Palace.Models;

namespace Palace.Pages;

public sealed partial class LibraryPage
{
    private bool _gpuMosaicHandlersAdded;
    private AssetItem? _gpuContextItem;

    private UIElement MosaicInputHost => GpuMosaicActive ? GpuMosaic : GrdAssets;

    private void EnsureGpuMosaicHandlers()
    {
        if (_gpuMosaicHandlersAdded)
        {
            return;
        }

        GpuMosaic.AddHandler(DoubleTappedEvent, new DoubleTappedEventHandler(GrdAssets_DoubleTapped), true);
        GpuMosaic.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler(GrdAssets_KeyDown), true);
        GpuMosaic.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(GrdAssets_RangePressed), true);
        GpuMosaic.AddHandler(UIElement.PointerMovedEvent, new PointerEventHandler(GrdAssets_RangeMoved), true);
        GpuMosaic.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler(GrdAssets_RangeReleased), true);
        GpuMosaic.AddHandler(UIElement.PointerCaptureLostEvent, new PointerEventHandler(GrdAssets_RangeCaptureLost), true);
        GpuMosaic.AddHandler(UIElement.PointerCanceledEvent, new PointerEventHandler(GrdAssets_RangeCanceled), true);
        GpuMosaic.AddHandler(UIElement.TappedEvent, new TappedEventHandler(GpuMosaic_Tapped), true);
        GpuMosaic.AddHandler(UIElement.HoldingEvent, new HoldingEventHandler(GrdAssets_RangeHolding), true);
        GpuMosaic.PreviewKeyDown += GpuMosaic_PreviewKeyDown;
        GpuMosaic.RightTapped += GpuMosaic_RightTapped;
        GpuMosaic.ContextRequested += GpuMosaic_ContextRequested;
        GpuMosaic.DragStarting += GpuMosaic_DragStarting;
        _gpuMosaicHandlersAdded = true;
    }

    private void GpuMosaic_PreviewKeyDown(object sender, KeyRoutedEventArgs e) =>
        GrdAssets_PreviewKeyDown(sender, e);

    private void GpuMosaic_RightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        if (!GpuMosaicActive)
        {
            return;
        }

        _suppressTouchContextFlyout = false;
        var item = ResolveMosaicPressItem(e.OriginalSource, e.GetPosition(GpuMosaic));
        if (item is null || !TouchGestures.OpensContextFromRightClick(item.IsFolderHeader))
        {
            e.Handled = true;
            return;
        }

        _gpuContextItem = item;
        EnsureSelectedForContext(item);
        FlyGpuAssetMenu.ShowAt(GpuMosaic, e.GetPosition(GpuMosaic));
        e.Handled = true;
    }

    private void GpuAssetMenu_Opening(object sender, object e)
    {
        if (sender is not MenuFlyout flyout)
        {
            return;
        }

        var item = _gpuContextItem;
        if (item is null || !TouchGestures.OpensContextFromRightClick(item.IsFolderHeader))
        {
            flyout.Hide();
            return;
        }

        EnsureSelectedForContext(item);
        ConfigureAssetMenu(flyout);
        PopulateMoveRecents(flyout);
    }

    private void GpuMosaic_ContextRequested(UIElement sender, ContextRequestedEventArgs e)
    {
        if (!GpuMosaicActive)
        {
            return;
        }

        var hasPointer = e.TryGetPosition(GpuMosaic, out var pt);
        if (!hasPointer)
        {
            _lastPressWasTouch = false;
            _suppressTouchContextFlyout = false;
        }

        var allowTouch = TouchGestures.OpensContextFromTouchHold(ViewModel.IsSelectMode);
        if ((TouchGestures.SuppressesContextForTouch(_lastPressWasTouch, hasPointer)
                || _suppressTouchContextFlyout)
            && !allowTouch)
        {
            _suppressTouchContextFlyout = false;
            e.Handled = true;
            return;
        }

        _suppressTouchContextFlyout = false;
        var item = hasPointer
            ? ResolveMosaicPressItem(e.OriginalSource, pt)
            : FindAssetItem(e.OriginalSource)
                ?? ViewModel.SelectionFocus
                ?? ViewModel.SelectedAsset;
        if (item is null || !TouchGestures.OpensContextFromRightClick(item.IsFolderHeader))
        {
            e.Handled = true;
            return;
        }

        _gpuContextItem = item;
        EnsureSelectedForContext(item);
        var menuPt = hasPointer ? pt : GpuMosaic.ContextMenuPointForAsset(item);
        FlyGpuAssetMenu.ShowAt(GpuMosaic, menuPt);
        e.Handled = true;
    }

    private void GpuMosaic_DragStarting(UIElement sender, DragStartingEventArgs args)
    {
        if (!GpuMosaicActive)
        {
            args.Cancel = true;
            return;
        }

        var item = ResolveMosaicPressItem(sender, args.GetPosition(GpuMosaic));
        if (item is null
            || !AssetDrag.CanStart(
                _lastPressWasMouse,
                ViewModel.IsSelectMode,
                item.IsSelected,
                item.IsFolderHeader,
                ViewModel.IsGalleryOverlayOpen))
        {
            args.Cancel = true;
            return;
        }

        var ids = ViewModel.DragAssetIds(item);
        if (ids.Count == 0)
        {
            args.Cancel = true;
            return;
        }

        args.AllowedOperations = Windows.ApplicationModel.DataTransfer.DataPackageOperation.Move;
        args.Data.RequestedOperation = Windows.ApplicationModel.DataTransfer.DataPackageOperation.Move;
        args.Data.Properties[AssetDrag.DataKey] = AssetDrag.Serialize(ids);
        args.Data.Properties.Title = ids.Count == 1 ? item.FileName : $"{ids.Count} files";
        ApplyAssetDragGhost(item, args, ids.Count);
    }

    private void GpuMosaic_Tapped(object sender, TappedRoutedEventArgs e)
    {
        if (!GpuMosaicActive)
        {
            return;
        }

        if (_rangeConsumedTap)
        {
            _rangeConsumedTap = false;
            var indexes = RangeSelect.ContiguousIndexes(
                MosaicHeaderFlags(),
                _rangeConsumedFrom,
                _rangeConsumedTo);
            ApplyRangeIndexes(indexes, liveDrag: false, _rangeConsumedFrom, _rangeConsumedTo);
            return;
        }

        var item = ResolveMosaicPressItem(e.OriginalSource, e.GetPosition(GpuMosaic));
        if (item is null)
        {
            return;
        }

        if (item.IsFolderHeader)
        {
            HeaderInvokedFromGpu(item);
            return;
        }

        ApplyGpuTileClick(item);
        e.Handled = true;
    }

    private void HeaderInvokedFromGpu(AssetItem item)
    {
        ViewModel.ActivateFolderHeaderCommand.Execute(item);
    }

    private void ApplyGpuTileClick(AssetItem item)
    {
        var index = ViewModel.Assets.IndexOf(item);
        if (index < 0)
        {
            return;
        }

        if (ViewModel.IsSelectMode)
        {
            if (SelectMode.TileBodyClickReplacesAndExits(ViewModel.SelectEntryKind))
            {
                ViewModel.ApplyTileBodyClick(item);
            }
            else
            {
                ViewModel.SelectAsset(item, toggle: true);
            }
        }
        else
        {
            ViewModel.SelectAsset(item, toggle: false);
        }

        GpuMosaic.SetFocusIndex(index);
        GpuMosaic.NotifySelectionChanged();
    }

    private AssetItem? ResolveMosaicPressItem(object? originalSource, Windows.Foundation.Point local)
    {
        var fromTree = FindAssetItem(originalSource);
        if (fromTree is not null && fromTree.IsFolderHeader)
        {
            return fromTree;
        }

        var hit = GpuMosaic.HitTestIndex(local.X, local.Y);
        if ((uint)hit < (uint)ViewModel.Assets.Count)
        {
            return ViewModel.Assets[hit];
        }

        return fromTree;
    }
}