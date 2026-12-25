using System.Threading;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Palace.Helpers;
using Palace.Models;
using Palace.ViewModels;
using Windows.System;
using WinRT.Interop;

namespace Palace.Pages;

public sealed partial class LibraryPage
{
    private bool _meshOverlayHooked;
    private int _overlayMeshEpoch;

    private void HookLibraryMeshOverlay()
    {
        if (_meshOverlayHooked)
        {
            return;
        }

        SrfViewer.Mesh.ToolbarChanged += SyncOverlayMeshToolbar;
        SrfViewer.Mesh.DetailsReady += OnOverlayMeshDetailsReady;
        SrfViewer.Mesh.MeshSectionsReady += OnOverlayMeshSectionsReady;
        SrfViewer.Mesh.MeshDetailsCleared += OnOverlayMeshDetailsCleared;
        SrfViewer.Mesh.MeshDetailsFailed += OnOverlayMeshDetailsFailed;
        SrfViewer.Mesh.MaterialsChipRequested += OnOverlayMeshMaterialsChipRequested;
        SrfViewer.Mesh.ContextMenuRequested += OnOverlayMeshContextMenuRequested;
        SrfViewer.Mesh.InputModalityChanged += OnOverlayMeshInputModalityChanged;
        FlyOverlayAsset.Closed -= OverlayAssetFlyout_Closed;
        FlyOverlayAsset.Closed += OverlayAssetFlyout_Closed;
        PnlOverlayMeshMaterials.CloseRequested += CloseOverlayMeshMaterials;
        PnlOverlayMeshMaterials.Notify += OnOverlayMeshMaterialsNotify;
        MeshNavigationSettings.Changed += OnMeshNavigationSettingsChanged;
        GrdGalleryOverlay.SizeChanged += OverlayGallery_SizeChanged;
        SyncOverlayToolbarMaxWidth();
        if (App.Window is { } window)
        {
            PnlOverlayMeshMaterials.OwnerHwnd = WindowNative.GetWindowHandle(window);
        }

        _meshOverlayHooked = true;
    }

    private void UnhookLibraryMeshOverlay()
    {
        if (!_meshOverlayHooked)
        {
            return;
        }

        SrfViewer.Mesh.ToolbarChanged -= SyncOverlayMeshToolbar;
        SrfViewer.Mesh.DetailsReady -= OnOverlayMeshDetailsReady;
        SrfViewer.Mesh.MeshSectionsReady -= OnOverlayMeshSectionsReady;
        SrfViewer.Mesh.MeshDetailsCleared -= OnOverlayMeshDetailsCleared;
        SrfViewer.Mesh.MeshDetailsFailed -= OnOverlayMeshDetailsFailed;
        SrfViewer.Mesh.MaterialsChipRequested -= OnOverlayMeshMaterialsChipRequested;
        SrfViewer.Mesh.ContextMenuRequested -= OnOverlayMeshContextMenuRequested;
        SrfViewer.Mesh.InputModalityChanged -= OnOverlayMeshInputModalityChanged;
        FlyOverlayAsset.Closed -= OverlayAssetFlyout_Closed;
        PnlOverlayMeshMaterials.CloseRequested -= CloseOverlayMeshMaterials;
        PnlOverlayMeshMaterials.Notify -= OnOverlayMeshMaterialsNotify;
        MeshNavigationSettings.Changed -= OnMeshNavigationSettingsChanged;
        GrdGalleryOverlay.SizeChanged -= OverlayGallery_SizeChanged;
        _meshOverlayHooked = false;
    }

    private void OverlayGallery_SizeChanged(object sender, SizeChangedEventArgs e) =>
        SyncOverlayToolbarMaxWidth(e.NewSize.Width);

    private void SyncOverlayToolbarMaxWidth(double overlayWidth = 0)
    {
        var materialsOpen = PnlOverlayMeshMaterials.Visibility == Visibility.Visible;
        if (!materialsOpen)
        {
            RestoreOverlayDetailsBesideMaterials();
        }

        var width = overlayWidth > 0 ? overlayWidth : GrdGalleryOverlay.ActualWidth;
        if (width <= 0)
        {
            return;
        }

        GrdViewerLeftChrome.MaxWidth = ViewerOverlayChrome.LeftChromeMaxWidth(
            width,
            materialsPanelOpen: materialsOpen);
        if (materialsOpen)
        {
            SyncOverlayDetailsBesideMaterials(width, materialsOpen);
        }
    }

    private void RestoreOverlayDetailsBesideMaterials()
    {
        CardViewerDetails.Visibility = Visibility.Visible;
        SetOverlayDetailsChromeVisible(
            ViewerOverlayChrome.DetailsChromeVisible(
                ViewModel.OverlayGallery?.ShowDetails == true,
                detailsCardCollapsed: false));
    }

    private void SyncOverlayDetailsBesideMaterials(double overlayWidth, bool materialsOpen)
    {
        var detailsOpen = ViewModel.OverlayGallery?.ShowDetails == true;
        var hide = ViewerOverlayChrome.HideDetailsBesideMaterials(
            overlayWidth,
            materialsOpen,
            detailsOpen,
            ViewerDetailsLayout.PanelWidth);
        CardViewerDetails.Visibility = hide ? Visibility.Collapsed : Visibility.Visible;
        SetOverlayDetailsChromeVisible(
            ViewerOverlayChrome.DetailsChromeVisible(detailsOpen, hide));
    }

    private void SetOverlayDetailsChromeVisible(bool visible)
    {
        if (OverlayDetailsChromeVisible == visible)
        {
            return;
        }

        OverlayDetailsChromeVisible = visible;
        Bindings.Update();
    }

    private void OnMeshNavigationSettingsChanged(object? sender, EventArgs e) =>
        CardViewerDetails.RefreshMeshTouchpadCaption();

    private void SyncOverlayMesh()
    {
        var gallery = ViewModel.OverlayGallery;
        var showMesh = ViewModel.IsGalleryOverlayOpen && gallery is { IsMesh: true };
        if (!showMesh)
        {
            CloseOverlayMeshMaterials();
            SrfViewer.Mesh.ReleaseDevice();
            return;
        }

        GalleryWindow.CloseAllMeshWindows();
        SyncOverlayToolbarMaxWidth();
        var epoch = Interlocked.Increment(ref _overlayMeshEpoch);
        SrfViewer.Mesh.Visibility = Visibility.Visible;
        SrfViewer.Mesh.ShowModel(gallery!.CurrentPath, gallery.Current?.ThumbPath, gallery.Current?.Id);
        if (MeshViewerSession.MaterialsOpen)
        {
            OpenOverlayMeshMaterials();
        }
        else if (PnlOverlayMeshMaterials.Visibility == Visibility.Visible)
        {
            CloseOverlayMeshMaterials();
        }

        BtnGalleryPrev.MinWidth = MeshPaging.ModelNavHitDip;
        BtnGalleryPrev.MinHeight = MeshPaging.ModelNavHitDip;
        BtnGalleryNext.MinWidth = MeshPaging.ModelNavHitDip;
        BtnGalleryNext.MinHeight = MeshPaging.ModelNavHitDip;
        SyncOverlayMeshTouchChrome();
        SyncOverlayMeshToolbar();
        if (epoch == _overlayMeshEpoch)
        {
            CardViewerDetails.RefreshMeshTouchpadCaption();
        }
    }

    private void SyncOverlayMeshToolbar()
    {
        if (ViewModel.OverlayGallery is not { IsMesh: true })
        {
            return;
        }

        BtnGalleryMeshWireframe.IsChecked = MeshViewerSession.Wireframe;
        var turn = MeshViewerSession.Turntable.State;
        var motion = MeshViewerSession.Turntable.EnabledByMotion;
        BtnGalleryMeshTurntable.IsChecked = MeshTurntableChrome.IsChecked(turn);
        BtnGalleryMeshTurntable.IsEnabled = motion;
        ApplyOverlayTurntableLook(turn);
        ToolTipService.SetToolTip(
            BtnGalleryMeshTurntable,
            MeshTurntableChrome.Tooltip(turn, motion));
        BtnGalleryMeshMaterials.IsChecked = PnlOverlayMeshMaterials.Visibility == Visibility.Visible;
    }

    private void ApplyOverlayTurntableLook(MeshTurntableState state)
    {
        BtnGalleryMeshTurntable.ClearValue(Control.BackgroundProperty);
        BtnGalleryMeshTurntable.Opacity = MeshTurntableChrome.Opacity(state);
    }

    private void OnOverlayMeshDetailsReady(string text) =>
        ViewModel.OverlayGallery!.DetailsText = text;

    private void OnOverlayMeshSectionsReady(string geometry, string materials, string textures, string animation)
    {
        ViewModel.OverlayGallery!.ApplyMeshDetails(geometry, materials, textures, animation);
        if (PnlOverlayMeshMaterials.Visibility == Visibility.Visible)
        {
            _ = PnlOverlayMeshMaterials.BindAsync(
                SrfViewer.Mesh,
                ViewModel.OverlayGallery.Current?.Id,
                ViewModel.OverlayGallery.CurrentPath);
        }
    }

    private void OnOverlayMeshDetailsCleared() =>
        ViewModel.OverlayGallery?.ClearMeshDetailsForRefusal();

    private void OnOverlayMeshDetailsFailed() =>
        ViewModel.OverlayGallery?.ClearMeshDetailsForFailure();

    private void BtnGalleryMeshFrame_Click(object sender, RoutedEventArgs e) => SrfViewer.Mesh.FrameModel();

    private void BtnGalleryMeshReset_Click(object sender, RoutedEventArgs e) => SrfViewer.Mesh.ResetView();

    private void BtnGalleryMeshWireframe_Click(object sender, RoutedEventArgs e) => SrfViewer.Mesh.ToggleWireframe();

    private void BtnGalleryMeshTurntable_Click(object sender, RoutedEventArgs e) => SrfViewer.Mesh.ToggleTurntable();

    private void BtnGalleryMeshMaterials_Click(object sender, RoutedEventArgs e) =>
        ToggleOverlayMeshMaterials();

    private void OnOverlayMeshContextMenuRequested(float x, float y)
    {
        if (!SelectMode.ViewerHoldOpensContext(
                ViewModel.IsGalleryOverlayOpen, ViewModel.IsReviewMode))
        {
            return;
        }

        ShowOverlayAssetContextFlyout(SrfViewer.Mesh, new Windows.Foundation.Point(x, y));
    }

    private void OverlayAssetFlyout_Closed(object? sender, object e) =>
        _overlayHoldFlyoutShown = false;

    private void OnOverlayMeshInputModalityChanged()
    {
        CardViewerDetails.RefreshMeshTouchpadCaption();
        SyncOverlayMeshTouchChrome();
    }

    private void SyncOverlayMeshTouchChrome()
    {
        var keep = MeshPaging.KeepDiscsVisibleAtRest(
            ViewModel.OverlayGallery is { IsMesh: true },
            MeshViewerSession.LastInputWasTouch);
        _viewerOverlayAutoHide?.SetKeepVisibleAtRest(keep);
    }

    private void OnOverlayMeshMaterialsChipRequested() => OpenOverlayMeshMaterials(focusMissing: true);

    private void OnOverlayMeshMaterialsNotify(string message)
    {
        Helpers.ErrorReporter.LogOnly("mesh-materials", new InvalidOperationException(message));
    }

    private void ToggleOverlayMeshMaterials()
    {
        if (PnlOverlayMeshMaterials.Visibility == Visibility.Visible)
        {
            CloseOverlayMeshMaterials();
        }
        else
        {
            OpenOverlayMeshMaterials();
        }
    }

    private async void OpenOverlayMeshMaterials(bool focusMissing = false)
    {
        if (ViewModel.OverlayGallery is not { IsMesh: true } gallery)
        {
            return;
        }

        MeshViewerSession.MaterialsOpen = true;
        PnlOverlayMeshMaterials.Visibility = Visibility.Visible;
        BtnGalleryMeshMaterials.IsChecked = true;
        BtnGalleryNext.Visibility = Visibility.Collapsed;
        SrfViewer.Margin = new Thickness(0, 0, 376, 0);
        SyncOverlayToolbarMaxWidth();
        await PnlOverlayMeshMaterials.BindAsync(SrfViewer.Mesh, gallery.Current?.Id, gallery.CurrentPath);
        if (!IsLoaded || ViewModel.OverlayGallery is not { IsMesh: true })
        {
            return;
        }

        if (focusMissing)
        {
            PnlOverlayMeshMaterials.FocusFirstMissing();
        }
        else
        {
            BtnGalleryMeshMaterials.Focus(FocusState.Programmatic);
        }
    }

    private void CloseOverlayMeshMaterials()
    {
        var wasOpen = PnlOverlayMeshMaterials.Visibility == Visibility.Visible;
        MeshViewerSession.MaterialsOpen = false;
        PnlOverlayMeshMaterials.Visibility = Visibility.Collapsed;
        BtnGalleryMeshMaterials.IsChecked = false;
        BtnGalleryNext.ClearValue(UIElement.VisibilityProperty);
        SrfViewer.Margin = new Thickness(0);
        SyncOverlayToolbarMaxWidth();
        if (wasOpen && ViewModel.OverlayGallery is { IsMesh: true })
        {
            BtnGalleryMeshMaterials.Focus(FocusState.Programmatic);
        }
    }

    private bool OverlayMeshMaterialsOpen =>
        PnlOverlayMeshMaterials.Visibility == Visibility.Visible;

    private void OverlayMeshShadingLit_Click(object sender, RoutedEventArgs e) =>
        SrfViewer.Mesh.SetShading(MeshShadingMode.Lit);

    private void OverlayMeshShadingBase_Click(object sender, RoutedEventArgs e) =>
        SrfViewer.Mesh.SetShading(MeshShadingMode.BaseColour);

    private void OverlayMeshShadingToon_Click(object sender, RoutedEventArgs e) =>
        SrfViewer.Mesh.SetShading(MeshShadingMode.Toon);

    private void OverlayMeshBackgroundTheme_Click(object sender, RoutedEventArgs e) =>
        SrfViewer.Mesh.SetBackground(MeshBackgroundMode.ThemeGradient);

    private void OverlayMeshBackgroundNeutral_Click(object sender, RoutedEventArgs e) =>
        SrfViewer.Mesh.SetBackground(MeshBackgroundMode.NeutralGrey);

    private void OverlayMeshBackgroundDark_Click(object sender, RoutedEventArgs e) =>
        SrfViewer.Mesh.SetBackground(MeshBackgroundMode.Dark);

    private void OverlayMeshBackgroundLight_Click(object sender, RoutedEventArgs e) =>
        SrfViewer.Mesh.SetBackground(MeshBackgroundMode.Light);

    private void OverlayMeshBackgroundChecker_Click(object sender, RoutedEventArgs e) =>
        SrfViewer.Mesh.SetBackground(MeshBackgroundMode.Checker);

    private bool TryHandleOverlayMeshKey(KeyRoutedEventArgs e, bool shift, bool control)
    {
        if (ViewModel.OverlayGallery is not { IsMesh: true })
        {
            return false;
        }

        if (FocusIsTextInput(e.OriginalSource))
        {
            return false;
        }

        if (e.Key == VirtualKey.M && !shift && !control)
        {
            ToggleOverlayMeshMaterials();
            return true;
        }

        if (SrfViewer.Mesh.HandleKey(e.Key, shift, control))
        {
            SyncOverlayMeshToolbar();
            return true;
        }

        return false;
    }

    private void OpenGalleryWindowFromLibrary(GalleryViewModel gallery)
    {
        MeshCameraSnapshot? snapshot = null;
        var target = gallery.ItemAt(gallery.CurrentIndex);
        var inlineMeshOpen = ViewModel.IsGalleryOverlayOpen && ViewModel.OverlayGallery is { IsMesh: true };
        var overlayPath = ViewModel.OverlayGallery?.CurrentPath;
        var handOff = Mesh3dSlotPolicy.ShouldHandOffPopOutFromInline(
            inlineMeshOpen,
            overlayPath,
            target?.Kind ?? AssetKind.Other,
            target?.Path);

        if (handOff)
        {
            snapshot = SrfViewer.Mesh.ExportSnapshot();
            ViewModel.CloseOverlayCommand.Execute(null);
        }
        else if (inlineMeshOpen)
        {
            ViewModel.CloseOverlayCommand.Execute(null);
        }

        var existing = GalleryWindow.FindOpenWindow();
        if (existing is not null)
        {
            if (target is not null
                && existing.ShowFromLibrary(
                    target.Id,
                    () => ViewModel.TryCreateGalleryForWindow(target, out var next) ? next : null,
                    snapshot))
            {
                existing.BringForward();
                return;
            }
        }

        GalleryWindow.Show(gallery, snapshot);
    }

}