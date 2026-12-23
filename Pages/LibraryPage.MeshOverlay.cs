using System.Threading;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Palace.Helpers;
using Palace.ViewModels;
using Windows.System;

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
        MeshNavigationSettings.Changed += OnMeshNavigationSettingsChanged;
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
        MeshNavigationSettings.Changed -= OnMeshNavigationSettingsChanged;
        _meshOverlayHooked = false;
    }

    private void OnMeshNavigationSettingsChanged(object? sender, EventArgs e) =>
        CardViewerDetails.RefreshMeshTouchpadCaption();

    private void SyncOverlayMesh()
    {
        var gallery = ViewModel.OverlayGallery;
        var showMesh = ViewModel.IsGalleryOverlayOpen && gallery is { IsMesh: true };
        if (!showMesh)
        {
            SrfViewer.Mesh.ReleaseDevice();
            return;
        }

        GalleryWindow.CloseAllMeshWindows();
        var epoch = Interlocked.Increment(ref _overlayMeshEpoch);
        SrfViewer.Mesh.Visibility = Visibility.Visible;
        SrfViewer.Mesh.ShowModel(gallery!.CurrentPath, gallery.Current?.ThumbPath);
        BtnGalleryPrev.MinWidth = MeshPaging.ModelNavHitDip;
        BtnGalleryPrev.MinHeight = MeshPaging.ModelNavHitDip;
        BtnGalleryNext.MinWidth = MeshPaging.ModelNavHitDip;
        BtnGalleryNext.MinHeight = MeshPaging.ModelNavHitDip;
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
    }

    private void ApplyOverlayTurntableLook(MeshTurntableState state)
    {
        BtnGalleryMeshTurntable.ClearValue(Control.BackgroundProperty);
        BtnGalleryMeshTurntable.Opacity = MeshTurntableChrome.Opacity(state);
    }

    private void OnOverlayMeshDetailsReady(string text) =>
        ViewModel.OverlayGallery!.DetailsText = text;

    private void OnOverlayMeshSectionsReady(string geometry, string materials, string textures, string animation) =>
        ViewModel.OverlayGallery!.ApplyMeshDetails(geometry, materials, textures, animation);

    private void OnOverlayMeshDetailsCleared() =>
        ViewModel.OverlayGallery?.ClearMeshDetailsForRefusal();

    private void OnOverlayMeshDetailsFailed() =>
        ViewModel.OverlayGallery?.ClearMeshDetailsForFailure();

    private void BtnGalleryMeshFrame_Click(object sender, RoutedEventArgs e) => SrfViewer.Mesh.FrameModel();

    private void BtnGalleryMeshReset_Click(object sender, RoutedEventArgs e) => SrfViewer.Mesh.ResetView();

    private void BtnGalleryMeshWireframe_Click(object sender, RoutedEventArgs e) => SrfViewer.Mesh.ToggleWireframe();

    private void BtnGalleryMeshTurntable_Click(object sender, RoutedEventArgs e) => SrfViewer.Mesh.ToggleTurntable();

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
        var inlineMeshOpen = ViewModel.IsGalleryOverlayOpen && ViewModel.OverlayGallery is { IsMesh: true };
        var overlayPath = ViewModel.OverlayGallery?.CurrentPath;
        var samePath = inlineMeshOpen
            && gallery.IsMesh
            && !string.IsNullOrEmpty(gallery.CurrentPath)
            && string.Equals(overlayPath, gallery.CurrentPath, StringComparison.OrdinalIgnoreCase);

        if (Mesh3dSlotPolicy.ResolvePopOut(inlineMeshOpen, samePath) == Mesh3dSlotPolicy.PopOutFromInline.HandOffToWindow)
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
            var current = gallery.Current;
            if (current is not null
                && existing.ShowFromLibrary(
                    current.Id,
                    () => ViewModel.TryCreateGalleryForWindow(current, out var next) ? next : null,
                    snapshot))
            {
                existing.BringForward();
                return;
            }
        }

        GalleryWindow.Show(gallery, snapshot);
    }

}