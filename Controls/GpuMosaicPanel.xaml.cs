using System.Diagnostics;
using System.Runtime.InteropServices;
using FluentIcons.Common;
using FluentIcons.WinUI;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Palace.Helpers;
using Palace.Models;
using Palace.Services;
using Windows.System;
using Windows.UI;
using Windows.UI.ViewManagement;

namespace Palace.Controls;

/// <summary>
/// Panel-sized premultiplied composition surface for the Library mosaic.
/// Draws visible tiles on the shared palace_gpu device; idle when nothing is dirty.
/// </summary>
public sealed partial class GpuMosaicPanel : UserControl, IDisposable
{
    private readonly GpuCompositionSurface _surface = new();
    private readonly GpuMosaicAtlasLru _atlas = new();
    private readonly Dictionary<string, TileDecode> _decodes = new(StringComparer.Ordinal);
    private readonly DispatcherTimer _fadeTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private IReadOnlyList<AssetItem> _items = [];
    private IReadOnlyList<MosaicSlot> _slots = [];
    private nint _native;
    private double _rowHeight = 140;
    private double _scrollY;
    private double _extent;
    private int _hoverIndex = -1;
    private int _focusIndex = -1;
    private bool _dirty = true;
    private bool _drawing;
    private bool _renderingHooked;
    private bool _disposed;
    private GpuMosaicAnchor _pendingAnchor;
    private bool _restoreAnchor;
    private ScrollBar? _scrollBar;
    private bool _scrollBarHooked;
    private PointerEventHandler? _scrollBarWheelHandler;
    private UISettings? _uiSettings;
    private bool? _animationsEnabled;
    private long _wheelAnimStartMs;
    private double _wheelAnimStartOffset;
    private double _wheelTargetOffset;
    private bool _wheelAnimating;
    private DispatcherTimer? _scrollBarIndicatorHideTimer;
    private bool _scrollBarPointerOver;
    private bool _scrollBarRailPointer;

    private const int SpiGetWheelScrollLines = 0x0068;

    public GpuMosaicPanel()
    {
        InitializeComponent();
        _fadeTimer.Tick += FadeTimer_Tick;
        Loaded += GpuMosaicPanel_Loaded;
        Unloaded += GpuMosaicPanel_Unloaded;
        SizeChanged += GpuMosaicPanel_SizeChanged;
        PointerWheelChanged += GpuMosaicPanel_PointerWheelChanged;
        PointerEntered += GpuMosaicPanel_PointerEntered;
        PointerMoved += GpuMosaicPanel_PointerMoved;
        PointerExited += GpuMosaicPanel_PointerExited;
    }

    public event EventHandler<AssetItem>? HeaderInvoked;
    public event EventHandler<AssetItem>? HeaderCollapseToggled;
    public event EventHandler? ViewportChanged;
    public event EventHandler? GpuFailed;

    public double VerticalOffset => _scrollY;

    public double ViewportWidth => Math.Max(1, ActualWidth);

    public double ViewportHeight => Math.Max(1, ActualHeight);

    public bool IsGpuReady => _surface.IsReady && _native != 0;

    public IReadOnlyList<MosaicSlot> Slots => _slots;

    public int HitTestIndex(double localX, double localY) =>
        GpuMosaicLayout.HitTest(_slots, localX, localY + _scrollY);

    public IReadOnlyList<MosaicHeaderSlot> PinnableHeaderSlots() =>
        MosaicRows.PinnableHeaderSlots(MosaicRows.CollectHeaderSlots(
            _slots,
            i => (uint)i < (uint)_items.Count && _items[i].IsFolderHeader));

    public void NotifySelectionChanged() => RequestDraw();

    public void SetFocusIndex(int index)
    {
        _focusIndex = index;
        RequestDraw();
    }

    public Windows.Foundation.Point ContextMenuPointForAsset(AssetItem item)
    {
        for (var i = 0; i < _items.Count; i++)
        {
            if (!ReferenceEquals(_items[i], item))
            {
                continue;
            }

            if ((uint)i >= (uint)_slots.Count)
            {
                break;
            }

            var slot = _slots[i];
            return new Windows.Foundation.Point(
                slot.X + slot.Width * 0.5,
                slot.Y + slot.Height * 0.5 - _scrollY);
        }

        return default;
    }

    public void ScrollIndexIntoView(int index)
    {
        if ((uint)index >= (uint)_slots.Count)
        {
            return;
        }

        var slot = _slots[index];
        var top = slot.Y;
        var bottom = slot.Y + slot.Height;
        var viewTop = _scrollY;
        var viewBottom = _scrollY + ViewportHeight;
        if (top < viewTop)
        {
            ScrollTo(top);
        }
        else if (bottom > viewBottom)
        {
            ScrollTo(bottom - ViewportHeight);
        }
    }

    public void SetItems(IReadOnlyList<AssetItem> items, double rowHeight)
    {
        _items = items ?? [];
        _rowHeight = rowHeight;
        Relayout(keepAnchor: true);
        RequestDraw();
    }

    public bool TryStart()
    {
        if (_disposed)
        {
            return false;
        }

        var laidOut = GpuMosaicEnsurePolicy.IsLaidOut(
            _disposed,
            XamlRoot is not null,
            ActualWidth,
            ActualHeight);
        var initOk = laidOut && TryEnsureSurface();
        if (GpuMosaicEnsurePolicy.ShouldFallbackAfterTryStart(laidOut, initOk))
        {
            GpuFailed?.Invoke(this, EventArgs.Empty);
            return false;
        }

        if (initOk)
        {
            RequestDraw();
        }

        return true;
    }

    public GpuMosaicAnchor CaptureAnchor() =>
        GpuMosaicScrollAnchor.Capture(_slots, _scrollY);

    public void RestoreAnchor(GpuMosaicAnchor anchor)
    {
        CancelWheelAnimation();
        _pendingAnchor = anchor;
        _restoreAnchor = true;
        Relayout(keepAnchor: true);
        RequestDraw();
    }

    public void AttachScrollBar(ScrollBar scrollBar)
    {
        if (ReferenceEquals(_scrollBar, scrollBar))
        {
            return;
        }

        DetachScrollBar();
        _scrollBar = scrollBar;
        _scrollBar.Scroll += ScrMosaic_Scroll;
        _scrollBarWheelHandler = ScrMosaic_PointerWheelChanged;
        _scrollBar.AddHandler(UIElement.PointerWheelChangedEvent, _scrollBarWheelHandler, handledEventsToo: true);
        _scrollBar.PointerEntered += ScrMosaic_PointerEntered;
        _scrollBar.PointerExited += ScrMosaic_PointerExited;
        _scrollBar.IndicatorMode = ScrollingIndicatorMode.None;
        _scrollBarHooked = true;
        SyncScrollBar();
    }

    public void DetachScrollBar()
    {
        if (_scrollBar is not null && _scrollBarHooked)
        {
            _scrollBar.Scroll -= ScrMosaic_Scroll;
            if (_scrollBarWheelHandler is not null)
            {
                _scrollBar.RemoveHandler(UIElement.PointerWheelChangedEvent, _scrollBarWheelHandler);
                _scrollBarWheelHandler = null;
            }

            _scrollBar.PointerEntered -= ScrMosaic_PointerEntered;
            _scrollBar.PointerExited -= ScrMosaic_PointerExited;
            StopScrollBarIndicatorHideTimer();
            _scrollBar.IndicatorMode = ScrollingIndicatorMode.None;
            _scrollBarPointerOver = false;
            _scrollBarRailPointer = false;
            _scrollBarHooked = false;
        }

        _scrollBar = null;
    }

    public void ScrollTo(double offset)
    {
        CancelWheelAnimation();
        ApplyScrollOffset(offset);
    }

    private void ApplyScrollOffset(double offset)
    {
        _scrollY = ClampScroll(offset);
        SyncScrollBar();
        NotifyOverlayScrollBarActivity();
        RequestDraw();
        ViewportChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        UnhookAnimationSettings();
        DetachScrollBar();
        CancelWheelAnimation();
        StopFadeTimer();
        UnhookRendering();
        TearDownGpu();
        _surface.Dispose();
    }

    private void GpuMosaicPanel_Loaded(object sender, RoutedEventArgs e)
    {
        if (XamlRoot is not null)
        {
            XamlRoot.Changed -= XamlRoot_Changed;
            XamlRoot.Changed += XamlRoot_Changed;
        }

        HookAnimationSettings();

        if (Visibility == Visibility.Visible)
        {
            TryStart();
        }
    }

    private void GpuMosaicPanel_Unloaded(object sender, RoutedEventArgs e)
    {
        if (XamlRoot is not null)
        {
            XamlRoot.Changed -= XamlRoot_Changed;
        }

        UnhookAnimationSettings();
        DetachScrollBar();
        CancelWheelAnimation();
        StopFadeTimer();
        UnhookRendering();
        TearDownGpu();
        _surface.Dispose();
    }

    private void XamlRoot_Changed(XamlRoot sender, XamlRootChangedEventArgs args)
    {
        TrySizedEnsure();
        Relayout(keepAnchor: true);
        RequestDraw();
    }

    private void GpuMosaicPanel_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        TrySizedEnsure();
        Relayout(keepAnchor: true);
        RequestDraw();
        ViewportChanged?.Invoke(this, EventArgs.Empty);
    }

    private void GpuMosaicPanel_PointerWheelChanged(object sender, PointerRoutedEventArgs e)
    {
        var delta = e.GetCurrentPoint(this).Properties.MouseWheelDelta;
        if (delta == 0)
        {
            return;
        }

        if (ProcessPointerWheel(delta, e.Pointer.PointerDeviceType))
        {
            e.Handled = true;
        }
    }

    private void ScrMosaic_PointerWheelChanged(object sender, PointerRoutedEventArgs e)
    {
        if (_scrollBar is null || !ReferenceEquals(sender, _scrollBar))
        {
            return;
        }

        var delta = e.GetCurrentPoint(_scrollBar).Properties.MouseWheelDelta;
        if (delta == 0)
        {
            return;
        }

        if (ProcessPointerWheel(delta, e.Pointer.PointerDeviceType))
        {
            e.Handled = true;
        }
    }

    private bool ProcessPointerWheel(int delta, PointerDeviceType deviceType)
    {
        if (delta == 0)
        {
            return false;
        }

        var wheelDevice = MapWheelDevice(deviceType);
        if (GpuMosaicScroll.IsTouchpadScroll(wheelDevice, delta))
        {
            CancelWheelAnimation();
            ApplyScrollOffset(_scrollY - delta);
            return true;
        }

        if (!SystemAnimationsEnabled())
        {
            CancelWheelAnimation();
            var jump = GpuMosaicScroll.MouseNotchOffsetDelta(
                delta,
                QueryWheelScrollLines(),
                ViewportHeight);
            ApplyScrollOffset(_scrollY + jump);
            return true;
        }

        ContinueWheelAnimation(delta);
        return true;
    }

    private static GpuMosaicWheelDevice MapWheelDevice(PointerDeviceType type) => type switch
    {
        PointerDeviceType.Mouse => GpuMosaicWheelDevice.Mouse,
        PointerDeviceType.Touchpad => GpuMosaicWheelDevice.Touchpad,
        PointerDeviceType.Touch => GpuMosaicWheelDevice.Touch,
        PointerDeviceType.Pen => GpuMosaicWheelDevice.Pen,
        _ => GpuMosaicWheelDevice.Other,
    };

    private void GpuMosaicPanel_PointerEntered(object sender, PointerRoutedEventArgs e)
    {
        UpdateOverlayScrollBarRailHover(e.GetCurrentPoint(this).Position);
    }

    private void GpuMosaicPanel_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        var pt = e.GetCurrentPoint(this).Position;
        UpdateOverlayScrollBarRailHover(pt);

        var hit = GpuMosaicLayout.HitTest(_slots, pt.X, pt.Y + _scrollY);
        if (hit != _hoverIndex)
        {
            _hoverIndex = hit;
            RequestDraw();
        }
    }

    private void GpuMosaicPanel_PointerExited(object sender, PointerRoutedEventArgs e)
    {
        if (_scrollBarRailPointer)
        {
            _scrollBarRailPointer = false;
            if (!_scrollBarPointerOver)
            {
                ScheduleOverlayScrollBarHide();
            }
        }

        if (_hoverIndex < 0)
        {
            return;
        }

        _hoverIndex = -1;
        RequestDraw();
    }

    private void UpdateOverlayScrollBarRailHover(Windows.Foundation.Point pt)
    {
        if (_scrollBar is null || _scrollBar.Visibility != Visibility.Visible)
        {
            _scrollBarRailPointer = false;
            return;
        }

        var inRail = GpuMosaicOverlayScrollBarIndicator.IsPointerInOverlayScrollRail(pt.X, ActualWidth);
        if (inRail)
        {
            _scrollBarRailPointer = true;
            RevealOverlayScrollBar();
            return;
        }

        if (!_scrollBarRailPointer)
        {
            return;
        }

        _scrollBarRailPointer = false;
        if (!_scrollBarPointerOver)
        {
            ScheduleOverlayScrollBarHide();
        }
    }

    private void ScrMosaic_Scroll(object sender, ScrollEventArgs e)
    {
        CancelWheelAnimation();
        ApplyScrollOffset(e.NewValue);
    }

    private void ScrMosaic_PointerEntered(object sender, PointerRoutedEventArgs e)
    {
        _scrollBarPointerOver = true;
        RevealOverlayScrollBar();
    }

    private void ScrMosaic_PointerExited(object sender, PointerRoutedEventArgs e)
    {
        _scrollBarPointerOver = false;
        ScheduleOverlayScrollBarHide();
    }

    private void NotifyOverlayScrollBarActivity()
    {
        if (_scrollBar is null || _scrollBar.Visibility != Visibility.Visible)
        {
            return;
        }

        RevealOverlayScrollBar();
        ScheduleOverlayScrollBarHide();
    }

    private void RevealOverlayScrollBar()
    {
        if (_scrollBar is null || _scrollBar.Visibility != Visibility.Visible)
        {
            return;
        }

        _scrollBar.IndicatorMode = ScrollingIndicatorMode.MouseIndicator;
        StopScrollBarIndicatorHideTimer();
    }

    private void ScheduleOverlayScrollBarHide()
    {
        if (_scrollBar is null
            || _scrollBar.Visibility != Visibility.Visible
            || _scrollBarPointerOver
            || _scrollBarRailPointer)
        {
            return;
        }

        _scrollBarIndicatorHideTimer ??= new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(GpuMosaicOverlayScrollBarIndicator.MouseHideDelayMs),
        };
        _scrollBarIndicatorHideTimer.Tick -= ScrollBarIndicatorHideTimer_Tick;
        _scrollBarIndicatorHideTimer.Tick += ScrollBarIndicatorHideTimer_Tick;
        _scrollBarIndicatorHideTimer.Stop();
        _scrollBarIndicatorHideTimer.Start();
    }

    private void StopScrollBarIndicatorHideTimer()
    {
        if (_scrollBarIndicatorHideTimer is null)
        {
            return;
        }

        _scrollBarIndicatorHideTimer.Tick -= ScrollBarIndicatorHideTimer_Tick;
        _scrollBarIndicatorHideTimer.Stop();
    }

    private void ScrollBarIndicatorHideTimer_Tick(object? sender, object e)
    {
        StopScrollBarIndicatorHideTimer();
        if (_scrollBar is null || _scrollBar.Visibility != Visibility.Visible || _scrollBarPointerOver)
        {
            return;
        }

        _scrollBar.IndicatorMode = ScrollingIndicatorMode.None;
    }

    private void FadeTimer_Tick(object? sender, object e) => RequestDraw();

    private void TrySizedEnsure()
    {
        var laidOut = GpuMosaicEnsurePolicy.IsLaidOut(
            _disposed,
            XamlRoot is not null,
            ActualWidth,
            ActualHeight);
        if (!laidOut)
        {
            return;
        }

        if (!TryEnsureSurface()
            && GpuMosaicEnsurePolicy.ShouldRaiseGpuFailedWhenSized(laidOut, false))
        {
            GpuFailed?.Invoke(this, EventArgs.Empty);
        }
    }

    private bool EnsureSurface() =>
        GpuMosaicEnsurePolicy.IsLaidOut(_disposed, XamlRoot is not null, ActualWidth, ActualHeight)
        && TryEnsureSurface();

    private bool TryEnsureSurface()
    {
        if (_disposed || XamlRoot is null || ActualWidth < 1 || ActualHeight < 1)
        {
            return false;
        }

        var compositor = ElementCompositionPreview.GetElementVisual(SurfaceHost).Compositor;
        var scale = (float)XamlRoot.RasterizationScale;
        var pxW = GpuMosaicLayout.SurfacePixels(ActualWidth, scale);
        var pxH = GpuMosaicLayout.SurfacePixels(ActualHeight, scale);
        if (_surface.IsReady && GpuNativeDeviceLost())
        {
            TearDownGpu();
            _surface.Dispose();
            if (!_surface.TryRecover(compositor, pxW, pxH))
            {
                LogGpuInitFailure("TryRecover");
                return false;
            }

            if (!AttachNative())
            {
                LogGpuInitFailure("AttachNative after recover");
                return false;
            }
        }
        else if (!_surface.IsReady)
        {
            if (!_surface.TryCreate(compositor, pxW, pxH))
            {
                LogGpuInitFailure("TryCreate");
                TearDownGpu();
                return false;
            }

            if (!AttachNative())
            {
                LogGpuInitFailure("AttachNative");
                TearDownGpu();
                return false;
            }
        }
        else if (!_surface.TryResize(pxW, pxH))
        {
            if (!_surface.TryCreate(compositor, pxW, pxH))
            {
                LogGpuInitFailure("TryCreate after resize fail");
                TearDownGpu();
                return false;
            }

            if (!AttachNative())
            {
                LogGpuInitFailure("AttachNative after resize");
                TearDownGpu();
                return false;
            }
        }

        BindVisual();
        return _surface.IsReady && _native != 0;
    }

    private static void LogGpuInitFailure(string step) =>
        GpuCompositionDiag.LogFailure(step);

    private bool AttachNative()
    {
        if (_native != 0)
        {
            return true;
        }

        try
        {
            var status = GpuMosaicNative.Create(out _native);
            if (status != GpuMosaicNative.Ok || _native == 0)
            {
                GpuCompositionDiag.LogFailure("GpuMosaicNative.Create", status);
                _native = 0;
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            Trace.WriteLine($"Palace.GpuComposition GpuMosaicNative.Create exception: {ex.Message}");
            ErrorReporter.LogOnly("GpuComposition.GpuMosaicNative.Create", ex);
            _native = 0;
            return false;
        }
    }

    private void BindVisual()
    {
        if (_surface.Surface is null)
        {
            return;
        }

        var compositor = ElementCompositionPreview.GetElementVisual(SurfaceHost).Compositor;
        var visual = compositor.CreateSpriteVisual();
        visual.Size = new System.Numerics.Vector2((float)ActualWidth, (float)ActualHeight);
        var brush = compositor.CreateSurfaceBrush(_surface.Surface);
        brush.Stretch = Microsoft.UI.Composition.CompositionStretch.Fill;
        visual.Brush = brush;
        ElementCompositionPreview.SetElementChildVisual(SurfaceHost, visual);
    }

    private void ClearTileUploadState()
    {
        _decodes.Clear();
        _atlas.Reset();
        if (_native != 0)
        {
            GpuMosaicNative.Reset(_native);
        }
    }

    private void TearDownGpu()
    {
        ClearTileUploadState();
        if (_native != 0)
        {
            GpuMosaicNative.Destroy(_native);
            _native = 0;
        }
    }

    private static bool GpuNativeDeviceLost()
    {
        try
        {
            return GpuMosaicNative.SharedCookie() == 0;
        }
        catch
        {
            return true;
        }
    }

    private void Relayout(bool keepAnchor)
    {
        var anchor = keepAnchor
            ? (_restoreAnchor ? _pendingAnchor : CaptureAnchor())
            : new GpuMosaicAnchor(0, 0);
        _restoreAnchor = false;
        var specs = new MosaicSpec[_items.Count];
        for (var i = 0; i < _items.Count; i++)
        {
            var asset = _items[i];
            specs[i] = asset.IsFolderHeader
                ? new MosaicSpec(
                    MosaicSlotKind.FullHeader,
                    0,
                    asset.IsFolderCollapsed,
                    MosaicRows.MiniHeaderWidth(asset.FolderGroupTitle, asset.FolderItemCount))
                : new MosaicSpec(MosaicSlotKind.Asset, MosaicRows.ClampTileAspect(asset.AspectRatio));
        }

        _slots = GpuMosaicLayout.Layout(specs, ActualWidth, _rowHeight);
        _extent = GpuMosaicLayout.ExtentHeight(_slots);
        _scrollY = GpuMosaicScrollAnchor.Restore(_slots, anchor, ViewportHeight, _extent);
        SyncScrollBar();
        RebuildHeaders();
    }

    private void SyncScrollBar()
    {
        if (_scrollBar is null)
        {
            return;
        }

        var lines = QueryWheelScrollLines();
        var maximum = Math.Max(0, _extent - ViewportHeight);
        _scrollBar.Minimum = 0;
        _scrollBar.Maximum = maximum;
        _scrollBar.ViewportSize = ViewportHeight;
        _scrollBar.LargeChange = ViewportHeight;
        _scrollBar.SmallChange = GpuMosaicScroll.SmallChangeDip(lines);
        var display = _wheelAnimating
            ? GpuMosaicScroll.AnimatedOffset(
                _wheelAnimStartOffset,
                _wheelTargetOffset,
                NowMs() - _wheelAnimStartMs,
                SystemAnimationsEnabled())
            : _scrollY;
        _scrollBar.Value = GpuMosaicScroll.ScrollBarValue(display, 0, maximum);
        var showBar = _extent > ViewportHeight + 1;
        _scrollBar.Visibility = showBar ? Visibility.Visible : Visibility.Collapsed;
        if (!showBar)
        {
            StopScrollBarIndicatorHideTimer();
            _scrollBar.IndicatorMode = ScrollingIndicatorMode.None;
        }
    }

    private double ClampScroll(double offset)
    {
        var max = Math.Max(0, _extent - ViewportHeight);
        return Math.Clamp(offset, 0, max);
    }

    private void RebuildHeaders()
    {
        HeaderLayer.Children.Clear();
        var visible = GpuMosaicLayout.VisibleIndices(_slots, _scrollY, ViewportHeight);
        foreach (var i in visible)
        {
            if ((uint)i >= (uint)_items.Count || !_items[i].IsFolderHeader)
            {
                continue;
            }

            var item = _items[i];
            var slot = _slots[i];
            var row = new Grid
            {
                Width = slot.Width,
                Height = slot.Height,
                Background = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0))
            };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var collapse = new Button
            {
                Padding = new Thickness(2),
                Background = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)),
                BorderThickness = new Thickness(0),
                Content = new FluentIcon
                {
                    Icon = item.IsFolderCollapsed ? Icon.ChevronRight : Icon.ChevronDown,
                    IconSize = IconSize.Size16,
                    IconVariant = IconVariant.Regular
                }
            };
            AutomationProperties.SetName(collapse, item.FolderCollapseAutomationName);
            collapse.Click += (_, _) => HeaderCollapseToggled?.Invoke(this, item);
            var title = new Button
            {
                Padding = new Thickness(2, 0, 2, 0),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Background = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)),
                BorderThickness = new Thickness(0),
                Content = item.FolderGroupTitle
            };
            AutomationProperties.SetName(title, item.FolderGroupTitle);
            AutomationProperties.SetAutomationId(title, item.FolderGroupAutomationId);
            title.Click += (_, _) => HeaderInvoked?.Invoke(this, item);
            Grid.SetColumn(title, 1);
            row.Children.Add(collapse);
            row.Children.Add(title);
            Canvas.SetLeft(row, slot.X);
            Canvas.SetTop(row, slot.Y - _scrollY);
            HeaderLayer.Children.Add(row);
        }
    }

    private void RequestDraw()
    {
        _dirty = true;
        HookRendering();
    }

    private void HookRendering()
    {
        if (_renderingHooked)
        {
            return;
        }

        Microsoft.UI.Xaml.Media.CompositionTarget.Rendering += CompositionTarget_Rendering;
        _renderingHooked = true;
    }

    private void UnhookRendering()
    {
        if (!_renderingHooked)
        {
            return;
        }

        Microsoft.UI.Xaml.Media.CompositionTarget.Rendering -= CompositionTarget_Rendering;
        _renderingHooked = false;
    }

    private void CompositionTarget_Rendering(object? sender, object e)
    {
        if (_wheelAnimating)
        {
            TickWheelAnimation();
        }

        if (!_dirty && !_wheelAnimating)
        {
            if (!AnyFadeActive())
            {
                UnhookRendering();
                StopFadeTimer();
            }

            return;
        }

        DrawFrame();
    }

    private bool AnyFadeActive()
    {
        var now = NowMs();
        foreach (var decode in _decodes.Values)
        {
            if (decode.CrossFade && GpuMosaicPlaceholder.FadeActive(now - decode.FadeStartMs, true))
            {
                return true;
            }
        }

        return false;
    }

    private void DrawFrame()
    {
        if (_drawing || _disposed)
        {
            return;
        }

        _drawing = true;
        try
        {
            if (!EnsureSurface() || _surface.Surface is null || _native == 0)
            {
                _dirty = false;
                return;
            }

            EnsureVisibleDecodes();
            var tiles = BuildDrawTiles();
            if (!_surface.TryBeginDraw(out var texture, out var ox, out var oy))
            {
                if (GpuNativeDeviceLost())
                {
                    TearDownGpu();
                    _surface.Dispose();
                    var laidOut = GpuMosaicEnsurePolicy.IsLaidOut(
                        _disposed,
                        XamlRoot is not null,
                        ActualWidth,
                        ActualHeight);
                    if (laidOut
                        && !TryEnsureSurface()
                        && GpuMosaicEnsurePolicy.ShouldRaiseGpuFailedWhenSized(laidOut, false))
                    {
                        GpuFailed?.Invoke(this, EventArgs.Empty);
                    }
                }

                return;
            }

            try
            {
                var scale = XamlRoot?.RasterizationScale ?? 1;
                var status = GpuMosaicNative.Draw(
                    _native,
                    texture,
                    ox,
                    oy,
                    (int)_surface.PixelWidth,
                    (int)_surface.PixelHeight,
                    tiles,
                    tiles.Length,
                    ThemeRgba("CardBackgroundFillColorDefaultBrush", 0.95f, 0.95f, 0.95f, 1),
                    ThemeRgba("SubtleFillColorSecondaryBrush", 0.2f, 0.2f, 0.2f, 1),
                    ThemeRgba("AccentFillColorDefaultBrush", 0f, 0.47f, 0.84f, 1),
                    GpuMosaicLayout.SnapStrokePx(GpuMosaicLayout.SelectionOutlineDip, scale),
                    GpuMosaicLayout.SnapStrokePx(GpuMosaicLayout.SelectionInnerDip, scale));
                if (status != GpuMosaicNative.Ok)
                {
                    GpuMosaicNative.Reset(_native);
                    _atlas.Reset();
                    if (status == 3)
                    {
                        GpuFailed?.Invoke(this, EventArgs.Empty);
                    }
                }
            }
            finally
            {
                _surface.EndDraw();
                MarshalRelease(texture);
            }

            RebuildHeaders();
            _dirty = AnyFadeActive();
            if (_dirty)
            {
                StartFadeTimer();
            }
            else
            {
                StopFadeTimer();
            }
        }
        finally
        {
            _drawing = false;
        }
    }

    private GpuMosaicTile[] BuildDrawTiles()
    {
        var scale = XamlRoot?.RasterizationScale ?? 1;
        var radius = (float)(GpuMosaicLayout.CornerRadiusDip * scale);
        var visible = GpuMosaicLayout.VisibleIndices(_slots, _scrollY, ViewportHeight);
        var list = new List<GpuMosaicTile>(visible.Count);
        var now = NowMs();
        _atlas.ClearPins();
        foreach (var i in visible)
        {
            if ((uint)i >= (uint)_items.Count)
            {
                continue;
            }

            var item = _items[i];
            if (item.IsFolderHeader)
            {
                continue;
            }

            var slot = _slots[i];
            _decodes.TryGetValue(item.Id, out var decode);
            var cached = decode is { Ready: true } || _atlas.TryGetSlot(item.Id, out _);
            var waitMs = decode is null ? 0 : now - decode.WaitStartMs;
            var showPlace = GpuMosaicPlaceholder.ShouldShowPlaceholder(waitMs, cached, onScreen: true);
            var crossFade = decode is { CrossFade: true };
            var fadeMs = decode is null ? GpuMosaicPlaceholder.FadeMs : now - decode.FadeStartMs;
            var thumbOpacity = cached
                ? (float)GpuMosaicPlaceholder.ThumbOpacity(fadeMs, crossFade)
                : 0f;
            var placeOpacity = (float)GpuMosaicPlaceholder.PlaceholderOpacity(
                fadeMs,
                showPlace || (decode is { Waited: true } && thumbOpacity < 1),
                crossFade && thumbOpacity < 1);

            var atlasSlot = -1;
            float u0 = 0, v0 = 0, u1 = 1, v1 = 1;
            if (decode is { Ready: true } && _atlas.TryGetSlot(item.Id, out atlasSlot))
            {
                _atlas.Pin(item.Id, true);
                var topWeighted = GalleryMedia.UsesTopWeightedCrop(false, item.AspectRatio);
                GpuMosaicLayout.UniformToFillSlotUv(
                    decode.Width,
                    decode.Height,
                    decode.Width,
                    decode.Height,
                    slot.Width,
                    slot.Height,
                    topWeighted,
                    out u0,
                    out v0,
                    out u1,
                    out v1);
            }

            var flags = 0;
            if (item.IsSelected)
            {
                flags |= GpuMosaicNative.FlagSelected;
            }

            if (i == _hoverIndex)
            {
                flags |= GpuMosaicNative.FlagHover;
            }

            list.Add(new GpuMosaicTile
            {
                X = (float)(slot.X * scale),
                Y = (float)((slot.Y - _scrollY) * scale),
                W = (float)(slot.Width * scale),
                H = (float)(slot.Height * scale),
                U0 = u0,
                V0 = v0,
                U1 = u1,
                V1 = v1,
                RadiusPx = radius,
                ThumbOpacity = thumbOpacity,
                PlaceholderOpacity = placeOpacity,
                Slot = atlasSlot,
                Flags = flags
            });
        }

        return [.. list];
    }

    private void EnsureVisibleDecodes()
    {
        var visible = GpuMosaicLayout.VisibleIndices(_slots, _scrollY, ViewportHeight);
        foreach (var i in visible)
        {
            if ((uint)i >= (uint)_items.Count)
            {
                continue;
            }

            var item = _items[i];
            if (item.IsFolderHeader || string.IsNullOrEmpty(item.Id))
            {
                continue;
            }

            if (_atlas.TryGetSlot(item.Id, out _))
            {
                continue;
            }

            if (_decodes.TryGetValue(item.Id, out var existing) && (existing.Ready || existing.InFlight))
            {
                continue;
            }

            var decode = existing ?? new TileDecode { WaitStartMs = NowMs() };
            decode.InFlight = true;
            _decodes[item.Id] = decode;
            _ = DecodeTileAsync(item, decode);
        }
    }

    private async Task DecodeTileAsync(AssetItem item, TileDecode decode)
    {
        try
        {
            var path = item.ThumbPath;
            if (string.IsNullOrEmpty(path)
                && GalleryMedia.ShouldRequestMosaicThumb(
                    item.IsOrphan,
                    item.Path,
                    item.ContentHash,
                    item.ThumbPath,
                    item.IsOnlineOnly))
            {
                var generated = await AppServices.Thumbnails
                    .EnsureThumbnailAsync(item.Path, item.ContentHash, item.Kind)
                    .ConfigureAwait(true);
                path = generated?.Path ?? path;
                if (!string.IsNullOrEmpty(path))
                {
                    item.ThumbPath = path;
                }
            }

            if (string.IsNullOrEmpty(path) || AppServices.Thumbnails is null)
            {
                decode.InFlight = false;
                return;
            }

            var bgra = await AppServices.Thumbnails
                .DecodeCappedBgraAsync(path, GpuMosaicNative.SlotSize, GpuMosaicNative.SlotSize, CancellationToken.None)
                .ConfigureAwait(true);
            if (bgra is null || _native == 0)
            {
                decode.InFlight = false;
                return;
            }

            var pixels = bgra.Value;
            if (!_atlas.TryReserveSlot(item.Id, out var slot, out var evicted))
            {
                decode.InFlight = false;
                return;
            }

            var upload = GpuMosaicNative.Upload(
                _native,
                slot,
                pixels.Width,
                pixels.Height,
                pixels.Bgra,
                pixels.Width * 4);
            if (upload != GpuMosaicNative.Ok)
            {
                _atlas.AbortReserve(slot, evicted);
                decode.InFlight = false;
                return;
            }

            _atlas.CommitInsert(item.Id, slot);

            if (evicted is not null)
            {
                _decodes.Remove(evicted);
            }

            var waited = NowMs() - decode.WaitStartMs >= GpuMosaicPlaceholder.WaitMs;
            decode.Ready = true;
            decode.InFlight = false;
            decode.Width = pixels.Width;
            decode.Height = pixels.Height;
            decode.Waited = waited;
            decode.CrossFade = GpuMosaicPlaceholder.ShouldCrossFade(waited, cached: false, onScreen: true);
            decode.FadeStartMs = NowMs();
            RequestDraw();
        }
        catch
        {
            decode.InFlight = false;
        }
    }

    private bool HasPendingDecodes()
    {
        foreach (var decode in _decodes.Values)
        {
            if (decode.InFlight)
            {
                return true;
            }
        }

        return false;
    }

    private void StartFadeTimer()
    {
        if (!_fadeTimer.IsEnabled)
        {
            _fadeTimer.Start();
        }
    }

    private void StopFadeTimer()
    {
        if (_fadeTimer.IsEnabled)
        {
            _fadeTimer.Stop();
        }
    }

    private static long NowMs() => Stopwatch.GetTimestamp() * 1000 / Stopwatch.Frequency;

    private void HookAnimationSettings()
    {
        try
        {
            _uiSettings ??= new UISettings();
        }
        catch
        {
            _animationsEnabled = true;
            return;
        }

        _uiSettings.AnimationsEnabledChanged -= UiSettings_AnimationsEnabledChanged;
        _uiSettings.AnimationsEnabledChanged += UiSettings_AnimationsEnabledChanged;
        _animationsEnabled = _uiSettings.AnimationsEnabled;
    }

    private void UnhookAnimationSettings()
    {
        if (_uiSettings is not null)
        {
            _uiSettings.AnimationsEnabledChanged -= UiSettings_AnimationsEnabledChanged;
        }

        _uiSettings = null;
        _animationsEnabled = null;
    }

    private void UiSettings_AnimationsEnabledChanged(UISettings sender, object args) =>
        _animationsEnabled = sender.AnimationsEnabled;

    private bool SystemAnimationsEnabled()
    {
        if (_animationsEnabled is { } cached)
        {
            return cached;
        }

        try
        {
            return new UISettings().AnimationsEnabled;
        }
        catch
        {
            return true;
        }
    }

    private static int QueryWheelScrollLines()
    {
        var lines = 0;
        try
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
                && SystemParametersInfo(SpiGetWheelScrollLines, 0, ref lines, 0))
            {
                return lines;
            }
        }
        catch
        {
        }

        return GpuMosaicScroll.WheelScrollLinesWhenSpiUnavailable;
    }

    private void ContinueWheelAnimation(int delta)
    {
        var jump = GpuMosaicScroll.MouseNotchOffsetDelta(
            delta,
            QueryWheelScrollLines(),
            ViewportHeight);
        if (Math.Abs(jump) < 0.01)
        {
            return;
        }

        var now = NowMs();
        if (_wheelAnimating)
        {
            _wheelAnimStartOffset = GpuMosaicScroll.AnimatedOffset(
                _wheelAnimStartOffset,
                _wheelTargetOffset,
                now - _wheelAnimStartMs,
                animationsEnabled: true);
        }
        else
        {
            _wheelAnimStartOffset = _scrollY;
            _wheelTargetOffset = _scrollY;
            _wheelAnimating = true;
        }

        _wheelTargetOffset = ClampScroll(_wheelTargetOffset + jump);
        _wheelAnimStartMs = now;
        SyncScrollBar();
        NotifyOverlayScrollBarActivity();
        _dirty = true;
        HookRendering();
    }

    private void TickWheelAnimation()
    {
        var animationsEnabled = SystemAnimationsEnabled();
        var elapsed = NowMs() - _wheelAnimStartMs;

        if (!animationsEnabled)
        {
            _scrollY = _wheelTargetOffset;
            _wheelAnimating = false;
            SyncScrollBar();
            _dirty = true;
            ViewportChanged?.Invoke(this, EventArgs.Empty);
            return;
        }

        var next = GpuMosaicScroll.AnimatedOffset(
            _wheelAnimStartOffset,
            _wheelTargetOffset,
            elapsed,
            animationsEnabled: true);
        _scrollY = next;
        SyncScrollBar();
        NotifyOverlayScrollBarActivity();
        _dirty = true;
        ViewportChanged?.Invoke(this, EventArgs.Empty);

        if (GpuMosaicScroll.IsWheelAnimationActive(
                elapsed,
                animationsEnabled: true,
                _wheelAnimStartOffset,
                _wheelTargetOffset))
        {
            return;
        }

        _wheelAnimating = false;
        _scrollY = _wheelTargetOffset;
        SyncScrollBar();
    }

    private void CancelWheelAnimation()
    {
        if (!_wheelAnimating)
        {
            return;
        }

        var elapsed = NowMs() - _wheelAnimStartMs;
        _scrollY = GpuMosaicScroll.AnimatedOffset(
            _wheelAnimStartOffset,
            _wheelTargetOffset,
            elapsed,
            animationsEnabled: true);
        _wheelAnimating = false;
        _wheelTargetOffset = _scrollY;
    }

    [DllImport("user32.dll")]
    private static extern bool SystemParametersInfo(int uiAction, int uiParam, ref int pvParam, int fWinIni);

    private static float[] ThemeRgba(string key, float r, float g, float b, float a)
    {
        try
        {
            if (TryFindBrush(Application.Current.Resources, key, out var brush))
            {
                var c = brush.Color;
                return [c.R / 255f, c.G / 255f, c.B / 255f, c.A / 255f];
            }
        }
        catch
        {
        }

        return [r, g, b, a];
    }

    private static bool TryFindBrush(ResourceDictionary dict, string key, out SolidColorBrush brush)
    {
        brush = null!;
        if (dict.TryGetValue(key, out var value) && value is SolidColorBrush found)
        {
            brush = found;
            return true;
        }

        foreach (var merged in dict.MergedDictionaries)
        {
            if (TryFindBrush(merged, key, out brush))
            {
                return true;
            }
        }

        foreach (var theme in dict.ThemeDictionaries.Values)
        {
            if (theme is ResourceDictionary themeDict && TryFindBrush(themeDict, key, out brush))
            {
                return true;
            }
        }

        return false;
    }

    private static void MarshalRelease(nint texture)
    {
        if (texture != 0)
        {
            System.Runtime.InteropServices.Marshal.Release(texture);
        }
    }

    private sealed class TileDecode
    {
        public long WaitStartMs;
        public long FadeStartMs;
        public int Width;
        public int Height;
        public bool InFlight;
        public bool Ready;
        public bool Waited;
        public bool CrossFade;
    }
}
