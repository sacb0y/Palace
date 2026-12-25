using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Palace.Controls;
using Windows.UI.Core;
using Palace.Helpers;
using Palace.ViewModels;
using Windows.Graphics;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage;
using Windows.System;

using Palace.Services;
namespace Palace;

public sealed partial class GalleryWindow : Window
{
    private static readonly List<GalleryWindow> OpenWindows = [];

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hWnd);

    public GalleryViewModel Gallery { get; private set; }

    public static event Action? OpenWindowsChanged;

    private Border? _chipFadeOld;
    private TextBlock? _chipFadeOldTitle;
    private TextBlock? _chipFadeOldPos;

    // ViewerSurfaceHost owns Still / Video / Mesh (D6); keep the old names for call sites.
    private GalleryStillSurface SrfWindowStill => SrfViewer.Still;
    private MediaPlayerElement MpeGallery => SrfViewer.Player;

    private bool PreferLegacyCloudOrOnlinePreview =>
        Gallery.IsCloudPreview || Gallery.Current?.IsOnlineOnly == true;

    private bool UsesSmoothStill =>
        SmoothStillGate.ShouldHostStill(
            Gallery.Surface,
            Gallery.CurrentKind,
            PreferLegacyCloudOrOnlinePreview,
            forceLegacy: _smoothDecodeFailed);

    /// <summary>After terminal Smooth fail, stay on legacy for this path (avoids reload flicker).</summary>
    private bool _smoothDecodeFailed;
    private string? _smoothFailedPath;

    private MeshCameraSnapshot? _meshCameraHandoff;

    public GalleryWindow(GalleryViewModel gallery, MeshCameraSnapshot? meshCameraHandoff = null)
    {
        Gallery = gallery;
        _meshCameraHandoff = meshCameraHandoff;
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(GalleryTitleBar);
        AppWindow.SetIcon("Assets/AppIcon.ico");

        var hwnd = Win32Interop.GetWindowFromWindowId(AppWindow.Id);
        PnlMeshMaterials.OwnerHwnd = hwnd;
        var scale = GetDpiForWindow(hwnd) / 96.0;
        var desiredW = (int)(1280 * scale);
        var desiredH = (int)(840 * scale);
        try
        {
            var work = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
            (desiredW, desiredH) = ViewerMediaChrome.ClampGalleryWindowSize(
                desiredW, desiredH, work.Width, work.Height);
        }
        catch
        {
            // DisplayArea can fail early; still Resize to the DIP-scaled default.
        }

        AppWindow.Resize(new SizeInt32(desiredW, desiredH));
        ViewerMediaElement.SuppressFullWindow(MpeGallery);
        CardViewerDetails.AttachInFlow(GrdGalleryWindow);
        SrfWindowStill.ReviewSwipeCommitted += OnWindowStillSwipe;
        SrfWindowStill.ChipCrossFadeRequested += OnWindowChipCrossFade;
        SrfSmoothStill.ReviewSwipeCommitted += OnWindowStillSwipe;
        SrfSmoothStill.ChipCrossFadeRequested += OnWindowChipCrossFade;
        SrfSmoothStill.PreviewZoomChromeChanged += OnSmoothPreviewZoomChromeChanged;
        MeshGpuSlot.Released += OnGpuSlotReleasedForStill;
        SrfViewer.Mesh.ToolbarChanged += SyncMeshToolbar;
        SrfViewer.Mesh.MaterialsChipRequested += OnMeshMaterialsChipRequested;
        SrfViewer.Mesh.InputModalityChanged += OnMeshInputModalityChanged;
        PnlMeshMaterials.CloseRequested += CloseMeshMaterials;
        PnlMeshMaterials.Notify += OnMeshMaterialsNotify;
        SrfViewer.Mesh.DetailsReady += OnMeshDetailsReady;
        SrfViewer.Mesh.MeshSectionsReady += OnMeshSectionsReady;
        SrfViewer.Mesh.MeshDetailsCleared += OnMeshDetailsCleared;
        SrfViewer.Mesh.MeshDetailsFailed += OnMeshDetailsFailed;

        Gallery.PropertyChanged += Gallery_PropertyChanged;

        SrfSmoothStill.DecodeFailedNeedLegacy += OnSmoothDecodeFailedNeedLegacy;

        OpenWindows.Add(this);
        OpenWindowsChanged?.Invoke();
        Closed += (_, _) =>
        {
            OpenWindows.Remove(this);
            OpenWindowsChanged?.Invoke();
            SrfSmoothStill.DecodeFailedNeedLegacy -= OnSmoothDecodeFailedNeedLegacy;
            Gallery.StopGifPlayback();
            Gallery.ResetImageChannelView();
            SrfWindowStill.ReviewSwipeCommitted -= OnWindowStillSwipe;
            SrfWindowStill.ChipCrossFadeRequested -= OnWindowChipCrossFade;
            SrfSmoothStill.ReviewSwipeCommitted -= OnWindowStillSwipe;
            SrfSmoothStill.ChipCrossFadeRequested -= OnWindowChipCrossFade;
            SrfSmoothStill.PreviewZoomChromeChanged -= OnSmoothPreviewZoomChromeChanged;
            SrfWindowStill.Bind(null);
            SrfSmoothStill.Bind(null);
            SrfViewer.Mesh.ToolbarChanged -= SyncMeshToolbar;
            SrfViewer.Mesh.MaterialsChipRequested -= OnMeshMaterialsChipRequested;
            SrfViewer.Mesh.InputModalityChanged -= OnMeshInputModalityChanged;
            PnlMeshMaterials.CloseRequested -= CloseMeshMaterials;
            PnlMeshMaterials.Notify -= OnMeshMaterialsNotify;
            SrfViewer.Mesh.DetailsReady -= OnMeshDetailsReady;
            SrfViewer.Mesh.MeshSectionsReady -= OnMeshSectionsReady;
            SrfViewer.Mesh.MeshDetailsCleared -= OnMeshDetailsCleared;
            SrfViewer.Mesh.MeshDetailsFailed -= OnMeshDetailsFailed;
            MeshGpuSlot.Released -= OnGpuSlotReleasedForStill;
            SrfViewer.Mesh.Detach();
            MeshGpuSlot.Release(MeshGpuSlot.Still, _stillGpuToken);
            _stillGpuToken = 0;
            MpeGallery.Source = null;
            VolGallery.VolumeChanged -= GalleryVolume_Changed;
        };

        VolGallery.VolumeChanged += GalleryVolume_Changed;
        Activated += (_, _) => GrdGalleryWindow.Focus(Microsoft.UI.Xaml.FocusState.Programmatic);
        UpdateMedia();
    }

    public static void Show(GalleryViewModel gallery) => Show(gallery, null);

    public static void Show(GalleryViewModel gallery, MeshCameraSnapshot? cameraHandoff)
    {
        var window = new GalleryWindow(gallery, cameraHandoff);
        window.Activate();
    }

    public static void CloseAllMeshWindows()
    {
        foreach (var window in OpenWindows.ToArray())
        {
            if (window.Gallery.IsMesh)
            {
                window.Close();
            }
        }
    }

    public void ApplyMeshCameraHandoff(MeshCameraSnapshot snapshot) =>
        SrfViewer.Mesh.ApplyCameraSnapshot(snapshot);

    public static GalleryWindow? FindShowingModel(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        foreach (var window in OpenWindows)
        {
            if (window.Gallery.IsMesh
                && string.Equals(window.Gallery.CurrentPath, path, StringComparison.OrdinalIgnoreCase))
            {
                return window;
            }
        }

        return null;
    }

    public static GalleryWindow? FindOpenWindow()
    {
        foreach (var window in OpenWindows)
        {
            if (window.Gallery.IsMesh)
            {
                return window;
            }
        }

        return null;
    }

    public void BringForward()
    {
        if (AppWindow.Presenter is OverlappedPresenter presenter
            && presenter.State == OverlappedPresenterState.Minimized)
        {
            presenter.Restore();
        }

        Activate();
    }

    /// <summary>
    /// Load a Library model into this window. When the id is already in this
    /// window's list, retarget the live view model so title, position, and paging
    /// stay bound. Otherwise rebuild, refresh bindings, and release the old model.
    /// </summary>
    public bool ShowFromLibrary(string assetId, Func<GalleryViewModel?> rebuild, MeshCameraSnapshot? cameraHandoff = null)
    {
        _meshCameraHandoff = cameraHandoff;
        if (Gallery.ContainsAsset(assetId)
            && Gallery.TryShowAsset(assetId))
        {
            UpdateMedia();
            OpenWindowsChanged?.Invoke();
            return true;
        }

        var next = rebuild();
        if (next is null)
        {
            return false;
        }

        if (!ReferenceEquals(Gallery, next))
        {
            var previous = Gallery;
            previous.PropertyChanged -= Gallery_PropertyChanged;
            previous.StopGifPlayback();
            Gallery = next;
            Gallery.PropertyChanged += Gallery_PropertyChanged;
            Bindings.Update();
        }

        UpdateMedia();
        OpenWindowsChanged?.Invoke();
        return true;
    }

    private void Gallery_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        // Skip CurrentKind — it fires with StillRevision and double-fired UpdateMedia.
        if (e.PropertyName is nameof(GalleryViewModel.StillRevision)
            or nameof(GalleryViewModel.IsVideo)
            or nameof(GalleryViewModel.IsImage)
            or nameof(GalleryViewModel.Surface))
        {
            if (e.PropertyName is nameof(GalleryViewModel.StillRevision))
            {
                // Same-path reload (TryShowAsset / rename / hydrate): keep legacy
                // so Smooth does not remount → fail → flicker (D2).
                var path = Gallery.CurrentPath;
                if (!string.Equals(_smoothFailedPath, path, StringComparison.OrdinalIgnoreCase))
                {
                    _smoothDecodeFailed = false;
                    _smoothFailedPath = null;
                }
            }

            // Smooth owns still→still paging only when already bound. GIF / cloud
            // preview → still must RebindStillSurfaces (UsesSmoothStill flips while
            // SrfSmoothStill is still unbound).
            if (UsesSmoothStill
                && e.PropertyName is nameof(GalleryViewModel.StillRevision)
                && SrfSmoothStill.IsGalleryBound)
            {
                return;
            }

            UpdateMedia();
            OpenWindowsChanged?.Invoke();
        }

        if (e.PropertyName is nameof(GalleryViewModel.LoopVideo))
        {
            ApplyLoop();
        }
    }

    public static void CloseAll()
    {
        foreach (var window in OpenWindows.ToArray())
        {
            window.Close();
        }
    }

    private void BtnGalleryWindowClose_Click(object sender, RoutedEventArgs e) => Close();

    private void BtnGalleryWindowMeshFrame_Click(object sender, RoutedEventArgs e)
    {
        SrfViewer.Mesh.FrameModel();
        SyncMeshToolbar();
    }

    private void BtnGalleryWindowMeshReset_Click(object sender, RoutedEventArgs e)
    {
        SrfViewer.Mesh.ResetView();
        SyncMeshToolbar();
    }

    private void BtnGalleryWindowMeshWireframe_Click(object sender, RoutedEventArgs e)
    {
        SrfViewer.Mesh.ToggleWireframe();
        SyncMeshToolbar();
    }

    private void BtnGalleryWindowMeshTurntable_Click(object sender, RoutedEventArgs e)
    {
        SrfViewer.Mesh.ToggleTurntable();
        SyncMeshToolbar();
    }

    private void BtnGalleryWindowMeshMaterials_Click(object sender, RoutedEventArgs e) =>
        ToggleMeshMaterials();

    private void OnMeshMaterialsChipRequested() => OpenMeshMaterials(focusMissing: true);

    private void OnMeshMaterialsNotify(string message)
    {
        Helpers.ErrorReporter.LogOnly("mesh-materials", new InvalidOperationException(message));
    }

    private void ToggleMeshMaterials()
    {
        if (PnlMeshMaterials.Visibility == Visibility.Visible)
        {
            CloseMeshMaterials();
        }
        else
        {
            OpenMeshMaterials();
        }
    }

    private async void OpenMeshMaterials(bool focusMissing = false)
    {
        if (!Gallery.IsMesh)
        {
            return;
        }

        MeshViewerSession.MaterialsOpen = true;
        PnlMeshMaterials.Visibility = Visibility.Visible;
        BtnGalleryWindowMeshMaterials.IsChecked = true;
        BtnGalleryWindowNext.Visibility = Visibility.Collapsed;
        SrfViewer.Margin = new Thickness(0, 0, 376, 0);
        await PnlMeshMaterials.BindAsync(SrfViewer.Mesh, Gallery.Current?.Id, Gallery.CurrentPath);
        if (focusMissing)
        {
            PnlMeshMaterials.FocusFirstMissing();
        }
        else
        {
            BtnGalleryWindowMeshMaterials.Focus(FocusState.Programmatic);
        }
    }

    private void CloseMeshMaterials()
    {
        MeshViewerSession.MaterialsOpen = false;
        PnlMeshMaterials.Visibility = Visibility.Collapsed;
        BtnGalleryWindowMeshMaterials.IsChecked = false;
        BtnGalleryWindowNext.Visibility = Visibility.Visible;
        SrfViewer.Margin = new Thickness(0);
        if (Gallery.IsMesh)
        {
            BtnGalleryWindowMeshMaterials.Focus(FocusState.Programmatic);
        }
    }

    private void MeshShadingLit_Click(object sender, RoutedEventArgs e) =>
        SrfViewer.Mesh.SetShading(MeshShadingMode.Lit);

    private void MeshShadingBase_Click(object sender, RoutedEventArgs e) =>
        SrfViewer.Mesh.SetShading(MeshShadingMode.BaseColour);

    private void MeshShadingToon_Click(object sender, RoutedEventArgs e) =>
        SrfViewer.Mesh.SetShading(MeshShadingMode.Toon);

    private void MeshBackgroundTheme_Click(object sender, RoutedEventArgs e) =>
        SrfViewer.Mesh.SetBackground(MeshBackgroundMode.ThemeGradient);

    private void MeshBackgroundNeutral_Click(object sender, RoutedEventArgs e) =>
        SrfViewer.Mesh.SetBackground(MeshBackgroundMode.NeutralGrey);

    private void MeshBackgroundDark_Click(object sender, RoutedEventArgs e) =>
        SrfViewer.Mesh.SetBackground(MeshBackgroundMode.Dark);

    private void MeshBackgroundLight_Click(object sender, RoutedEventArgs e) =>
        SrfViewer.Mesh.SetBackground(MeshBackgroundMode.Light);

    private void MeshBackgroundChecker_Click(object sender, RoutedEventArgs e) =>
        SrfViewer.Mesh.SetBackground(MeshBackgroundMode.Checker);

    private void ViewerToolbar_Holding(object sender, HoldingRoutedEventArgs e)
    {
        // Gaps between toolbar buttons must not open the asset context menu.
        e.Handled = true;
    }

    private ViewerFocusZone _viewerFocusZone = ViewerFocusZone.Image;

    private void GalleryRoot_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        var control = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control)
            .HasFlag(CoreVirtualKeyStates.Down);
        var shift = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift)
            .HasFlag(CoreVirtualKeyStates.Down);
        var alt = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Menu)
            .HasFlag(CoreVirtualKeyStates.Down);
        if (Gallery.TryHandleChannelShortcut(shift, (int)e.Key, isReviewMode: false, control, alt))
        {
            e.Handled = true;
            return;
        }

        if (Gallery.TryHandleViewerShortcut(control, alt, (int)e.Key))
        {
            if (GalleryScale.TogglesDetails(control, alt, (int)e.Key))
            {
                if (Gallery.ShowDetails)
                {
                    CardViewerDetails.FocusCard();
                    _viewerFocusZone = ViewerFocusZone.Details;
                }
                else
                {
                    BtnGalleryWindowImageInfo.Focus(Microsoft.UI.Xaml.FocusState.Programmatic);
                    _viewerFocusZone = ViewerFocusZone.Controls;
                }
            }

            e.Handled = true;
            return;
        }

        if (GalleryScale.CyclesViewerFocus((int)e.Key))
        {
            CycleViewerFocus();
            e.Handled = true;
            return;
        }

        if (GalleryScale.PassesViewerSpace(true, (int)e.Key))
        {
            return;
        }

        if (GifFrames.PassesGifSliderArrows(FocusIsGifSlider(e.OriginalSource), (int)e.Key))
        {
            return;
        }

        if (GalleryVolume.PassesVolumeFocusKeys(VolGallery.OwnsFocus(e.OriginalSource), (int)e.Key))
        {
            return;
        }

        if (VolGallery.TryHandleViewerKey(
                Gallery.IsVideo,
                FocusIsTextInput(e.OriginalSource),
                shift,
                e.Key))
        {
            e.Handled = true;
            return;
        }

        // Pixel grid (G) — Smooth-only; hidden on GIF / cloud / legacy fallback.
        if (UsesSmoothStill
            && SrfSmoothStill.IsGalleryBound
            && SmoothZoomHud.TogglesGrid(control, (int)e.Key))
        {
            SrfSmoothStill.TogglePixelGrid();
            e.Handled = true;
            return;
        }

        if (Gallery.IsMesh && !FocusIsTextInput(e.OriginalSource) && e.Key == VirtualKey.M && !shift && !control)
        {
            ToggleMeshMaterials();
            e.Handled = true;
            return;
        }

        if (Gallery.IsMesh && MeshViewerSession.LastInputWasTouch)
        {
            MeshViewerSession.LastInputWasTouch = false;
            CardViewerDetails.RefreshMeshTouchpadCaption();
        }

        if (Gallery.IsMesh && !FocusIsTextInput(e.OriginalSource) && SrfViewer.Mesh.HandleKey(e.Key, shift, control))
        {
            SyncMeshToolbar();
            e.Handled = true;
            return;
        }

        if (Gallery.IsMesh && !FocusIsTextInput(e.OriginalSource) && e.Key is VirtualKey.PageUp or VirtualKey.PageDown)
        {
            if (e.Key == VirtualKey.PageUp)
            {
                Gallery.GoPreviousCommand.Execute(null);
            }
            else
            {
                Gallery.GoNextCommand.Execute(null);
            }

            e.Handled = true;
            return;
        }

        switch (e.Key)
        {
            case VirtualKey.Escape:
                if (PnlMeshMaterials.Visibility == Visibility.Visible)
                {
                    CloseMeshMaterials();
                    e.Handled = true;
                    break;
                }

                if (Gallery.TryCloseDetailsFirst())
                {
                    BtnGalleryWindowImageInfo.Focus(Microsoft.UI.Xaml.FocusState.Programmatic);
                    _viewerFocusZone = ViewerFocusZone.Controls;
                    e.Handled = true;
                    break;
                }

                Close();
                e.Handled = true;
                break;
            case VirtualKey.Left:
                if (ViewerFocusCycle.AllowsArrowNavigate(_viewerFocusZone))
                {
                    Gallery.GoPreviousCommand.Execute(null);
                    e.Handled = true;
                }

                break;
            case VirtualKey.Right:
                if (ViewerFocusCycle.AllowsArrowNavigate(_viewerFocusZone))
                {
                    Gallery.GoNextCommand.Execute(null);
                    e.Handled = true;
                }

                break;
        }
    }

    private void CycleViewerFocus()
    {
        _viewerFocusZone = ViewerFocusCycle.Next(
            _viewerFocusZone,
            Gallery.ShowDetails);
        switch (_viewerFocusZone)
        {
            case ViewerFocusZone.Controls:
                BtnGalleryWindowImageInfo.Focus(Microsoft.UI.Xaml.FocusState.Programmatic);
                break;
            case ViewerFocusZone.Details:
                CardViewerDetails.FocusCard();
                break;
            default:
                GrdGalleryWindow.Focus(Microsoft.UI.Xaml.FocusState.Programmatic);
                break;
        }
    }

    private static bool FocusIsTextInput(object? source)
    {
        for (var current = source as DependencyObject; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (current is Microsoft.UI.Xaml.Controls.TextBox
                or Microsoft.UI.Xaml.Controls.RichEditBox
                or Microsoft.UI.Xaml.Controls.PasswordBox
                or Microsoft.UI.Xaml.Controls.AutoSuggestBox
                or Microsoft.UI.Xaml.Controls.NumberBox)
            {
                return true;
            }

            if (current is Microsoft.UI.Xaml.Controls.ComboBox { IsEditable: true })
            {
                return true;
            }
        }

        return false;
    }

    private static bool FocusIsGifSlider(object? source)
    {
        for (var current = source as DependencyObject; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (current is FrameworkElement element
                && GifFrames.IsGifFrameSlider(AutomationProperties.GetAutomationId(element)))
            {
                return true;
            }
        }

        return false;
    }

    private int _mediaEpoch;

    private void OnSmoothDecodeFailedNeedLegacy(object? sender, EventArgs e)
    {
        // Silent fallback to legacy on any terminal Smooth failure; error only if
        // legacy also has nothing to show (Gooey / D2).
        _smoothDecodeFailed = true;
        _smoothFailedPath = Gallery.CurrentPath;
        RebindStillSurfaces();
    }

    private int _stillGpuToken;
    private bool _rebindingStill;

    private void OnGpuSlotReleasedForStill()
    {
        if (_rebindingStill || Gallery.IsMesh || !UsesSmoothStill || _stillGpuToken != 0)
        {
            return;
        }

        RebindStillSurfaces();
    }

    private void OnMeshDetailsReady(string text) => Gallery.DetailsText = text;

    private void OnMeshSectionsReady(string geometry, string materials, string textures, string animation)
    {
        Gallery.ApplyMeshDetails(geometry, materials, textures, animation);
        if (PnlMeshMaterials.Visibility == Visibility.Visible)
        {
            _ = PnlMeshMaterials.BindAsync(SrfViewer.Mesh, Gallery.Current?.Id, Gallery.CurrentPath);
        }
    }

    private void OnMeshDetailsCleared() => Gallery.ClearMeshDetailsForRefusal();

    private void OnMeshDetailsFailed() => Gallery.ClearMeshDetailsForFailure();

    private void OnMeshInputModalityChanged() => CardViewerDetails.RefreshMeshTouchpadCaption();

    private void SyncMeshToolbar()
    {
        BtnGalleryWindowMeshWireframe.IsChecked = MeshViewerSession.Wireframe;
        var turn = MeshViewerSession.Turntable.State;
        var motion = MeshViewerSession.Turntable.EnabledByMotion;
        BtnGalleryWindowMeshTurntable.IsChecked = MeshTurntableChrome.IsChecked(turn);
        BtnGalleryWindowMeshTurntable.IsEnabled = motion;
        ApplyTurntablePauseLook(turn);
        DispatcherQueue.TryEnqueue(() =>
        {
            var state = MeshViewerSession.Turntable.State;
            BtnGalleryWindowMeshTurntable.IsChecked = MeshTurntableChrome.IsChecked(state);
            ApplyTurntablePauseLook(state);
            ToolTipService.SetToolTip(
                BtnGalleryWindowMeshTurntable,
                MeshTurntableChrome.Tooltip(state, MeshViewerSession.Turntable.EnabledByMotion));
        });
        ToolTipService.SetToolTip(BtnGalleryWindowMeshTurntable, MeshTurntableChrome.Tooltip(turn, motion));
    }

    private void ApplyTurntablePauseLook(MeshTurntableState state)
    {
        BtnGalleryWindowMeshTurntable.ClearValue(Control.BackgroundProperty);
        BtnGalleryWindowMeshTurntable.Opacity = MeshTurntableChrome.Opacity(state);
    }

    private void RebindStillSurfaces()
    {
        if (_rebindingStill)
        {
            return;
        }

        _rebindingStill = true;
        try
        {
            RebindStillSurfacesCore();
        }
        finally
        {
            _rebindingStill = false;
        }
    }

    private void RebindStillSurfacesCore()
    {
        if (Gallery.IsMesh)
        {
            SrfSmoothStill.Bind(null);
            SrfWindowStill.Bind(null);
            MeshGpuSlot.Release(MeshGpuSlot.Still, _stillGpuToken);
            _stillGpuToken = 0;
            SyncMeshToolbar();
            return;
        }

        SrfViewer.Mesh.ReleaseDevice();

        if (UsesSmoothStill)
        {
            _stillGpuToken = MeshGpuSlot.TryClaim(MeshGpuSlot.Still, _stillGpuToken);
            SrfWindowStill.Bind(null);
            SrfSmoothStill.Bind(Gallery);
        }
        else
        {
            SrfSmoothStill.Bind(null);
            MeshGpuSlot.Release(MeshGpuSlot.Still, _stillGpuToken);
            _stillGpuToken = 0;
            SrfWindowStill.Bind(
                SmoothStillGate.ShouldBindLegacyStill(
                    Gallery.Surface,
                    Gallery.CurrentKind,
                    PreferLegacyCloudOrOnlinePreview,
                    forceLegacy: _smoothDecodeFailed)
                    ? Gallery
                    : null);
        }
    }

    private async void UpdateMedia()
    {
        var epoch = Interlocked.Increment(ref _mediaEpoch);
        RebindStillSurfaces();
        if (!Gallery.IsMesh && PnlMeshMaterials.Visibility == Visibility.Visible)
        {
            CloseMeshMaterials();
        }

        if (Gallery.IsMesh)
        {
            var handoff = _meshCameraHandoff;
            _meshCameraHandoff = null;
            SrfViewer.Mesh.ShowModel(Gallery.CurrentPath, Gallery.Current?.ThumbPath, Gallery.Current?.Id, handoff);
            if (MeshViewerSession.MaterialsOpen)
            {
                OpenMeshMaterials();
            }
            else if (PnlMeshMaterials.Visibility == Visibility.Visible)
            {
                CloseMeshMaterials();
            }
            BtnGalleryWindowPrev.MinWidth = MeshPaging.ModelNavHitDip;
            BtnGalleryWindowPrev.MinHeight = MeshPaging.ModelNavHitDip;
            BtnGalleryWindowNext.MinWidth = MeshPaging.ModelNavHitDip;
            BtnGalleryWindowNext.MinHeight = MeshPaging.ModelNavHitDip;
            CardViewerDetails.RefreshMeshTouchpadCaption();
        }

        if (Gallery.IsVideo && Gallery.CurrentPath is not null)
        {
            var wasMaximized = ViewerMediaElement.IsPresenterMaximized(AppWindow);
            try
            {
                if (MpeGallery.MediaPlayer is null)
                {
                    MpeGallery.SetMediaPlayer(new MediaPlayer());
                }

                ViewerMediaElement.SuppressFullWindow(MpeGallery);
                ApplyLoop();
                ApplyVolume();
                VolGallery.AttachTransport(MpeGallery.TransportControls);
                VolGallery.SyncFromStore();
                var file = await StorageFile.GetFileFromPathAsync(Gallery.CurrentPath);
                if (epoch != _mediaEpoch)
                {
                    return;
                }

                MpeGallery.Source = MediaSource.CreateFromStorageFile(file);
                ViewerMediaElement.SuppressFullWindow(MpeGallery);
                ViewerMediaElement.RestoreIfVideoMaximized(AppWindow, wasMaximized);
                HookVideoBrowseSwipe();
            }
            catch
            {
                if (epoch == _mediaEpoch)
                {
                    MpeGallery.Source = null;
                    SyncVideoBrowseSwipeHitTest();
                }
            }
        }
        else
        {
            MpeGallery.Source = null;
            SyncVideoBrowseSwipeHitTest();
        }
    }

    private void ApplyLoop()
    {
        var player = MpeGallery.MediaPlayer;
        if (player is null)
        {
            return;
        }

        player.IsLoopingEnabled = Gallery.LoopVideo;
    }

    private void ApplyVolume() =>
        Controls.VolumeControl.ApplyToPlayer(MpeGallery.MediaPlayer);

    private void GalleryVolume_Changed(object? sender, EventArgs e) => ApplyVolume();

    private VideoBrowseSwipeBinder? _videoBrowseSwipe;

    private void OnSmoothPreviewZoomChromeChanged(string? text, bool visible)
    {
        TxtGalleryWindowPreviewZoom.Text = text ?? "";
        TxtGalleryWindowPreviewZoom.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnWindowStillSwipe(TouchGestures.SwipeAction action)
    {
        switch (action)
        {
            case TouchGestures.SwipeAction.BrowsePrevious:
                Gallery.GoPreviousCommand.Execute(null);
                break;
            case TouchGestures.SwipeAction.BrowseNext:
                Gallery.GoNextCommand.Execute(null);
                break;
        }
    }

    /// <summary>
    /// B4: true old→new title/position cross-fade at pager commit start
    /// (docs/specs/swipe-nav.md). Snapshot runs before navigation.
    /// </summary>
    private void OnWindowChipCrossFade()
    {
        if (!ViewerSettings.TouchGesturesEnabled)
        {
            return;
        }

        EnsureChipFadeOverlay();
        PagerChipCrossFade.Begin(
            DispatcherQueue,
            GalleryTitleBar,
            _chipFadeOld!,
            _chipFadeOldTitle!,
            _chipFadeOldPos!,
            Gallery.Title,
            Gallery.PositionLabel);
    }

    private void EnsureChipFadeOverlay()
    {
        if (_chipFadeOld is not null)
        {
            return;
        }

        _chipFadeOld = PagerChipCrossFade.CreateChip(out _chipFadeOldTitle!, out _chipFadeOldPos!);
        // Float over the gallery content under the title bar.
        if (GrdGalleryWindow.Children is { } children)
        {
            Grid.SetRow(_chipFadeOld, 1);
            children.Add(_chipFadeOld);
        }
    }

    private void HookVideoBrowseSwipe()
    {
        _videoBrowseSwipe ??= new VideoBrowseSwipeBinder(
            MpeGallery,
            VideoBrowseSwipeAllowedNow,
            OnWindowStillSwipe);
        _videoBrowseSwipe.Hook();

        var session = MpeGallery.MediaPlayer?.PlaybackSession;
        if (session is not null)
        {
            session.PlaybackStateChanged -= GalleryPlayback_StateChanged;
            session.PlaybackStateChanged += GalleryPlayback_StateChanged;
        }

        SyncVideoBrowseSwipeHitTest();
    }

    private void GalleryPlayback_StateChanged(MediaPlaybackSession sender, object args) =>
        DispatcherQueue.TryEnqueue(SyncVideoBrowseSwipeHitTest);

    private bool VideoBrowseSwipeAllowedNow()
    {
        // Playing OK — binder routes scrub-bar vs page (docs/specs/swipe-nav.md).
        return Gallery.IsVideo && ViewerSettings.TouchGesturesEnabled;
    }

    private void SyncVideoBrowseSwipeHitTest() => _videoBrowseSwipe?.SyncAllowed();

    private async void BtnGalleryWindowSetThumb_Click(object sender, RoutedEventArgs e)
    {
        if (!Gallery.CanSetVideoThumb)
        {
            return;
        }

        await ErrorReporter.RunAsync(
            "Set mosaic thumbnail",
            null,
            async () =>
            {
                if (MpeGallery.MediaPlayer is null)
                {
                    MpeGallery.SetMediaPlayer(new MediaPlayer());
                }

                var item = Gallery.Current;
                var path = Gallery.CurrentPath;
                var hash = item?.ContentHash;
                if (item is null || string.IsNullOrEmpty(path) || string.IsNullOrEmpty(hash))
                {
                    throw new InvalidOperationException(Gallery.SetVideoThumbTooltip);
                }

                var info = await VideoFrameThumb.CaptureMosaicAsync(
                    MpeGallery.MediaPlayer,
                    path,
                    hash,
                    AppServices.Thumbnails,
                    item.Width,
                    item.Height);
                if (info is null)
                {
                    throw new InvalidOperationException("Could not capture a frame from this video.");
                }

                await UiDispatch.RunAsync(() =>
                {
                    Microsoft.UI.Xaml.Media.Imaging.BitmapImage? image = null;
                    try
                    {
                        image = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage
                        {
                            CreateOptions = Microsoft.UI.Xaml.Media.Imaging.BitmapCreateOptions.IgnoreImageCache,
                            UriSource = new Uri(info.Value.Path, UriKind.Absolute)
                        };
                    }
                    catch
                    {
                        image = null;
                    }

                    Gallery.ApplyMosaicThumb(info.Value.Path, image);
                });
            });
    }

}
