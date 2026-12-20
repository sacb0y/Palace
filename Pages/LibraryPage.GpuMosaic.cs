using Microsoft.UI.Xaml;
using Palace.Helpers;
using Palace.Models;

namespace Palace.Pages;

public sealed partial class LibraryPage
{
    private readonly GpuMosaicHostState _gpuHost = new();
    private bool _gpuMosaicHooked;

    private bool GpuMosaicActive =>
        _gpuHost.UseGpuHost && !ViewModel.ShowRejectedEmpty;

    private void HookGpuMosaic()
    {
        if (_gpuMosaicHooked)
        {
            return;
        }

        GpuMosaic.AssetSelected += GpuMosaic_AssetSelected;
        GpuMosaic.AssetOpened += GpuMosaic_AssetOpened;
        GpuMosaic.HeaderInvoked += GpuMosaic_HeaderInvoked;
        GpuMosaic.HeaderCollapseToggled += GpuMosaic_HeaderCollapseToggled;
        GpuMosaic.ViewportChanged += GpuMosaic_ViewportChanged;
        GpuMosaic.GpuFailed += GpuMosaic_GpuFailed;
        _gpuMosaicHooked = true;
    }

    private void UnhookGpuMosaic()
    {
        if (!_gpuMosaicHooked)
        {
            return;
        }

        GpuMosaic.AssetSelected -= GpuMosaic_AssetSelected;
        GpuMosaic.AssetOpened -= GpuMosaic_AssetOpened;
        GpuMosaic.HeaderInvoked -= GpuMosaic_HeaderInvoked;
        GpuMosaic.HeaderCollapseToggled -= GpuMosaic_HeaderCollapseToggled;
        GpuMosaic.ViewportChanged -= GpuMosaic_ViewportChanged;
        GpuMosaic.GpuFailed -= GpuMosaic_GpuFailed;
        _gpuMosaicHooked = false;
    }

    private void ApplyGpuMosaicHost()
    {
        if (!IsLoaded)
        {
            return;
        }

        HookGpuMosaic();
        var wantGpu = PerformanceSettings.GpuMosaicGrid;
        var wasGpu = GpuMosaicActive;
        var anchor = CaptureMosaicAnchor();
        var selectionId = ViewModel.SelectedAsset?.Id;
        var selectMode = ViewModel.IsSelectMode;

        _gpuHost.ApplyToggle(wantGpu);
        if (wantGpu)
        {
            GpuMosaic.Visibility = Visibility.Visible;
            GrdAssets.Visibility = Visibility.Collapsed;
            GpuMosaic.UpdateLayout();
            GpuMosaic.SetItems(ViewModel.Assets, ViewModel.MosaicRowHeight);
            if (!GpuMosaic.TryStart())
            {
                _gpuHost.NotifyGpuFailed();
            }
            else
            {
                _gpuHost.NotifyGpuStarted();
            }
        }

        if (!_gpuHost.UseGpuHost)
        {
            GpuMosaic.Visibility = Visibility.Collapsed;
            GrdAssets.Visibility = ViewModel.ShowRejectedEmpty
                ? Visibility.Collapsed
                : Visibility.Visible;
        }

        GrdAssets.UpdateLayout();
        GpuMosaic.UpdateLayout();
        RestoreMosaicAnchor(anchor);
        if (!string.IsNullOrEmpty(selectionId))
        {
            var match = ViewModel.Assets.FirstOrDefault(a => a.Id == selectionId && !a.IsFolderHeader);
            if (match is not null)
            {
                ViewModel.SelectAsset(match, toggle: false);
            }
        }

        if (selectMode && !ViewModel.IsSelectMode)
        {
            ViewModel.IsSelectMode = true;
        }

        if (wasGpu != GpuMosaicActive)
        {
            ScheduleThumbPlan("gpu-mosaic");
        }
    }

    private void RefreshGpuMosaic()
    {
        if (!GpuMosaicActive)
        {
            return;
        }

        GpuMosaic.SetItems(ViewModel.Assets, ViewModel.MosaicRowHeight);
    }

    private GpuMosaicAnchor CaptureMosaicAnchor()
    {
        if (GpuMosaicActive)
        {
            return GpuMosaic.CaptureAnchor();
        }

        var slots = TryBuildMosaicSlots();
        return slots is null
            ? new GpuMosaicAnchor(0, 0)
            : GpuMosaicScrollAnchor.Capture(slots, CurrentMosaicVerticalOffset());
    }

    private void RestoreMosaicAnchor(GpuMosaicAnchor anchor)
    {
        if (GpuMosaicActive)
        {
            GpuMosaic.RestoreAnchor(anchor);
            return;
        }

        var slots = TryBuildMosaicSlots();
        if (slots is null)
        {
            return;
        }

        var extent = GpuMosaicLayout.ExtentHeight(slots);
        var viewport = _mosaicScrollViewer?.ViewportHeight
            ?? _mosaicScrollView?.ViewportHeight
            ?? GrdAssets.ActualHeight;
        var offset = GpuMosaicScrollAnchor.Restore(slots, anchor, viewport, extent);
        _mosaicScrollViewer?.ChangeView(null, offset, null, disableAnimation: true);
        _mosaicScrollView?.ScrollTo(
            0,
            offset,
            new Microsoft.UI.Xaml.Controls.ScrollingScrollOptions(
                Microsoft.UI.Xaml.Controls.ScrollingAnimationMode.Disabled));
    }

    private void GpuMosaic_AssetSelected(object? sender, AssetItem item) =>
        ViewModel.SelectAsset(item, toggle: ViewModel.IsSelectMode);

    private void GpuMosaic_AssetOpened(object? sender, AssetItem item) =>
        OpenOverlayFor(item);

    private void GpuMosaic_HeaderInvoked(object? sender, AssetItem item) =>
        ViewModel.ActivateFolderHeaderCommand.Execute(item);

    private void GpuMosaic_HeaderCollapseToggled(object? sender, AssetItem item) =>
        ViewModel.ToggleFolderSectionCommand.Execute(item);

    private void GpuMosaic_ViewportChanged(object? sender, EventArgs e) =>
        ScheduleThumbPlan("gpu-scroll");

    private void GpuMosaic_GpuFailed(object? sender, EventArgs e)
    {
        var anchor = CaptureMosaicAnchor();
        _gpuHost.NotifyGpuFailed();
        GpuMosaic.Visibility = Visibility.Collapsed;
        GrdAssets.Visibility = ViewModel.ShowRejectedEmpty
            ? Visibility.Collapsed
            : Visibility.Visible;
        GrdAssets.UpdateLayout();
        RestoreMosaicAnchor(anchor);
    }
}
