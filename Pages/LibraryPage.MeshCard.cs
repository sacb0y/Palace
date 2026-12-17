using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Palace.Helpers;
using Palace.ViewModels;
using Windows.Foundation;
using Windows.System;
using Windows.UI;

namespace Palace.Pages;

public sealed partial class LibraryPage
{
    private bool _meshSwipeTracking;
    private bool _meshPressOnButton;
    private bool _meshButtonCanceled;
    private bool _meshOpenedFromPointer;
    private Point _meshPressPoint;
    private uint _meshPointerId;
    private long _meshPressTicks;
    private bool _meshCardHooked;

    private void HookLibraryMeshCard()
    {
        if (_meshCardHooked)
        {
            return;
        }

        GalleryWindow.OpenWindowsChanged += OnGalleryWindowsChanged;
        ActualThemeChanged += OnLibraryMeshThemeChanged;
        _meshCardHooked = true;
    }

    private void UnhookLibraryMeshCard()
    {
        if (!_meshCardHooked)
        {
            return;
        }

        GalleryWindow.OpenWindowsChanged -= OnGalleryWindowsChanged;
        ActualThemeChanged -= OnLibraryMeshThemeChanged;
        _meshCardHooked = false;
    }

    private void OnGalleryWindowsChanged() =>
        DispatcherQueue.TryEnqueue(SyncLibraryMeshCard);

    private void OnLibraryMeshThemeChanged(FrameworkElement sender, object args) => SyncLibraryMeshCard();

    private void SyncLibraryMeshCard()
    {
        var gallery = ViewModel.OverlayGallery;
        var show = ViewModel.IsGalleryOverlayOpen && gallery is { IsMesh: true };
        GrdLibraryMeshStage.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        if (!show)
        {
            _meshSwipeTracking = false;
            return;
        }

        // Inline 3D stays in the gallery window. Keep the overlay mesh host from
        // claiming the GPU slot while the card is showing.
        SrfViewer.Mesh.Visibility = Visibility.Collapsed;
        ApplyLibraryMeshGradient();
        ApplyLibraryMeshCardWidth();
        var item = gallery!.Current;
        var fileName = item?.FileName ?? "";
        var contentWidth = Math.Max(0, BrdLibraryMeshCard.Width - 48);
        TxtLibraryMeshName.Text = LibraryMeshCard.DisplayName(fileName, contentWidth);
        ToolTipService.SetToolTip(TxtLibraryMeshName, fileName);
        TxtLibraryMeshMeta.Text = LibraryMeshCard.MetaLine(item?.Path ?? gallery.CurrentPath, item?.FileSize);
        TxtLibraryMeshMeta.Visibility = string.IsNullOrEmpty(TxtLibraryMeshMeta.Text)
            ? Visibility.Collapsed
            : Visibility.Visible;

        var thumb = item?.ThumbImage;
        ImgLibraryMeshThumb.Source = thumb;
        ImgLibraryMeshThumb.Visibility = thumb is null ? Visibility.Collapsed : Visibility.Visible;
        IcnLibraryMeshPlaceholder.Visibility = thumb is null ? Visibility.Visible : Visibility.Collapsed;

        var showing = GalleryWindow.FindShowingModel(gallery.CurrentPath) is not null;
        var label = LibraryMeshCard.Label(showing);
        TxtLibraryMeshOpen.Text = label;
        AutomationProperties.SetName(BtnLibraryMeshOpen, label);
        ToolTipService.SetToolTip(BtnLibraryMeshOpen, LibraryMeshCard.Tooltip(showing));
        ApplyLibraryMeshCardShadow();
    }

    private void ApplyLibraryMeshGradient()
    {
        var light = ActualTheme == ElementTheme.Light;
        var stops = MeshBackground.ThemeGradient(light);
        GrdLibraryMeshStage.Background = new LinearGradientBrush
        {
            StartPoint = new Point(0.5, 0),
            EndPoint = new Point(0.5, 1),
            GradientStops =
            {
                new GradientStop { Color = Color.FromArgb(255, stops.TopR, stops.TopG, stops.TopB), Offset = 0 },
                new GradientStop { Color = Color.FromArgb(255, stops.BottomR, stops.BottomG, stops.BottomB), Offset = 1 }
            }
        };
    }

    private void ApplyLibraryMeshCardWidth()
    {
        var width = GrdLibraryMeshStage.ActualWidth;
        if (width <= 0)
        {
            width = GrdGalleryOverlay.ActualWidth;
        }

        var left = DiscOuterEdge(BtnGalleryPrev, fromLeft: true, width);
        var right = DiscOuterEdge(BtnGalleryNext, fromLeft: false, width);
        BrdLibraryMeshCard.Width = LibraryMeshCard.WidthForViewer(width, left, right);
    }

    private double DiscOuterEdge(Button disc, bool fromLeft, double viewerWidth)
    {
        if (disc.Visibility != Visibility.Visible || viewerWidth <= 0)
        {
            return LibraryMeshCard.DiscMarginDip + LibraryMeshCard.DiscHitDip;
        }

        try
        {
            var transform = disc.TransformToVisual(GrdLibraryMeshStage);
            var origin = transform.TransformPoint(new Point(0, 0));
            var discWidth = disc.ActualWidth > 0 ? disc.ActualWidth : LibraryMeshCard.DiscHitDip;
            return fromLeft
                ? origin.X + discWidth
                : viewerWidth - origin.X;
        }
        catch
        {
            return LibraryMeshCard.DiscMarginDip + LibraryMeshCard.DiscHitDip;
        }
    }

    private void ApplyLibraryMeshCardShadow()
    {
        try
        {
            BrdLibraryMeshCard.Shadow = new ThemeShadow();
            BrdLibraryMeshCard.Translation = new System.Numerics.Vector3(0, 0, 24);
        }
        catch
        {
            // ThemeShadow is unavailable in some hosts.
        }
    }

    private void LibraryMeshStage_SizeChanged(object sender, SizeChangedEventArgs e) => SyncLibraryMeshCard();

    private void BtnLibraryMeshOpen_Click(object sender, RoutedEventArgs e)
    {
        if (_meshButtonCanceled || _meshOpenedFromPointer)
        {
            _meshButtonCanceled = false;
            _meshOpenedFromPointer = false;
            return;
        }

        OpenLibraryMeshWindow();
    }

    private void OpenLibraryMeshWindow()
    {
        var gallery = ViewModel.OverlayGallery;
        if (gallery is not { IsMesh: true } || gallery.Current is not { IsFolderHeader: false } current)
        {
            return;
        }

        var showing = GalleryWindow.FindShowingModel(gallery.CurrentPath);
        var open = showing ?? GalleryWindow.FindOpenWindow();
        switch (LibraryMeshCard.ResolveReopen(open is not null, showing is not null))
        {
            case LibraryMeshCard.ReopenAction.BringToFront:
                open!.BringForward();
                break;
            case LibraryMeshCard.ReopenAction.LoadIntoWindow:
                if (!open!.ShowFromLibrary(current.Id, () =>
                    ViewModel.TryCreateGalleryForWindow(current, out var next) ? next : null))
                {
                    return;
                }

                open.BringForward();
                break;
            default:
                ViewModel.OpenInNewWindowCommand.Execute(current);
                break;
        }

        SyncLibraryMeshCard();
    }

    private bool LibraryMeshFlyoutOpen() =>
        FlyOverlayAsset.IsOpen || BtnGalleryMore.Flyout?.IsOpen == true;

    private bool TryHandleLibraryMeshOpenKey(KeyRoutedEventArgs e, bool controlDown)
    {
        if (ViewModel.OverlayGallery is not { IsMesh: true })
        {
            return false;
        }

        var focused = FocusManager.GetFocusedElement(XamlRoot) as DependencyObject;
        var viewerFocused = IsInsideLibraryViewer(focused) || ReferenceEquals(focused, GrdGalleryOverlay);
        if (!LibraryMeshCard.ShouldOpenFromKey(
                viewerFocused,
                FocusIsTextInput(focused) || FocusIsTextInput(e.OriginalSource),
                LibraryMeshFlyoutOpen(),
                controlDown,
                (int)e.Key))
        {
            return false;
        }

        OpenLibraryMeshWindow();
        return true;
    }

    private bool IsInsideLibraryViewer(DependencyObject? node)
    {
        for (var current = node; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (ReferenceEquals(current, GrdGalleryOverlay))
            {
                return true;
            }
        }

        return false;
    }

    private void LibraryMeshStage_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (ViewModel.OverlayGallery is not { IsMesh: true })
        {
            return;
        }

        var point = e.GetCurrentPoint(GrdLibraryMeshStage);
        _meshPointerId = e.Pointer.PointerId;
        _meshPressPoint = point.Position;
        _meshPressTicks = Environment.TickCount64;
        _meshButtonCanceled = false;
        _meshOpenedFromPointer = false;
        _meshPressOnButton = IsInsideMeshOpenButton(e.OriginalSource as DependencyObject);
        var touchOrPen = e.Pointer.PointerDeviceType is PointerDeviceType.Touch or PointerDeviceType.Pen;
        _meshSwipeTracking = touchOrPen && !_meshPressOnButton;
        if (_meshPressOnButton || _meshSwipeTracking)
        {
            GrdLibraryMeshStage.CapturePointer(e.Pointer);
        }
    }

    private void LibraryMeshStage_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (e.Pointer.PointerId != _meshPointerId)
        {
            return;
        }

        var point = e.GetCurrentPoint(GrdLibraryMeshStage).Position;
        if (_meshPressOnButton
            && LibraryMeshCard.CancelsButton(point.X - _meshPressPoint.X, point.Y - _meshPressPoint.Y))
        {
            _meshButtonCanceled = true;
        }
    }

    private void LibraryMeshStage_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (e.Pointer.PointerId != _meshPointerId)
        {
            return;
        }

        var point = e.GetCurrentPoint(GrdLibraryMeshStage).Position;
        var dx = point.X - _meshPressPoint.X;
        var dy = point.Y - _meshPressPoint.Y;
        if (_meshPressOnButton && LibraryMeshCard.CancelsButton(dx, dy))
        {
            _meshButtonCanceled = true;
        }
        else if (_meshPressOnButton && !_meshButtonCanceled)
        {
            _meshOpenedFromPointer = true;
            OpenLibraryMeshWindow();
        }

        if (_meshSwipeTracking && !_meshPressOnButton)
        {
            var elapsedMs = Math.Max(1, Environment.TickCount64 - _meshPressTicks);
            var velocity = dx / elapsedMs;
            var action = SwipeNav.ClassifyBrowseCommit(
                dx,
                velocity,
                Math.Max(1, GrdLibraryMeshStage.ActualWidth),
                ViewModel.OverlayGallery?.CanGoPrevious == true,
                ViewModel.OverlayGallery?.CanGoNext == true,
                dy);
            if (action is TouchGestures.SwipeAction.BrowsePrevious or TouchGestures.SwipeAction.BrowseNext)
            {
                OnOverlayReviewSwipe(action);
            }
        }

        // A canceled press released off the button never raises Click, so a
        // leftover cancel flag would swallow the next keyboard activation.
        if (_meshPressOnButton && !ReleaseHitsOpenButton(point))
        {
            _meshButtonCanceled = false;
            _meshOpenedFromPointer = false;
        }

        _meshSwipeTracking = false;
        _meshPressOnButton = false;
        GrdLibraryMeshStage.ReleasePointerCapture(e.Pointer);
    }

    private void LibraryMeshStage_PointerCanceled(object sender, PointerRoutedEventArgs e)
    {
        if (e.Pointer.PointerId != _meshPointerId)
        {
            return;
        }

        _meshSwipeTracking = false;
        _meshPressOnButton = false;
        _meshButtonCanceled = false;
        _meshOpenedFromPointer = false;
    }

    private bool ReleaseHitsOpenButton(Point stagePoint)
    {
        try
        {
            var origin = BtnLibraryMeshOpen.TransformToVisual(GrdLibraryMeshStage).TransformPoint(new Point(0, 0));
            var width = BtnLibraryMeshOpen.ActualWidth;
            var height = BtnLibraryMeshOpen.ActualHeight;
            return stagePoint.X >= origin.X
                && stagePoint.X <= origin.X + width
                && stagePoint.Y >= origin.Y
                && stagePoint.Y <= origin.Y + height;
        }
        catch
        {
            return false;
        }
    }

    private bool IsInsideMeshOpenButton(DependencyObject? node)
    {
        for (var current = node; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (ReferenceEquals(current, BtnLibraryMeshOpen))
            {
                return true;
            }
        }

        return false;
    }
}
