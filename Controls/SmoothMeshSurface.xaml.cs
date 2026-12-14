using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Palace.Helpers;
using Windows.Storage;
using Windows.System;
using Windows.UI.Core;
using Microsoft.UI.Dispatching;
using DispatcherQueueTimer = Microsoft.UI.Dispatching.DispatcherQueueTimer;

namespace Palace.Controls;

/// <summary>
/// GalleryWindow 3D surface. Hosts the shared Smooth swapchain panel and
/// presents FBX through palace_mesh3d. Swipe paging is not handled here.
/// </summary>
public sealed partial class SmoothMeshSurface : UserControl
{
    private nint _native;
    private nint _swapChain;
    private string? _path;
    private readonly MeshCamera _camera = new();
    private DispatcherQueueTimer? _timer;
    private bool _dragging;
    private bool _panning;
    private bool _moved;
    private Windows.Foundation.Point _last;
    private uint _pointerId;
    private DateTime _lastTick = DateTime.UtcNow;
    private bool _attached;

    public SmoothMeshSurface()
    {
        InitializeComponent();
        Loaded += SmoothMeshSurface_Loaded;
        Unloaded += SmoothMeshSurface_Unloaded;
    }

    public string? LoadedPath => _path;

    public void ShowModel(string? path, string? thumbPath = null)
    {
        _path = path;
        _thumbPath = thumbPath;
        if (!IsLoaded)
        {
            return;
        }

        LoadCurrent();
    }

    public void ReleaseDevice()
    {
        HostSmooth.UnbindExternalSwapChain();
        if (_native != 0)
        {
            MeshPresenterNative.Destroy(_native);
            _native = 0;
        }

        _swapChain = 0;
        _attached = false;
        MeshGpuSlot.Release(MeshGpuSlot.Mesh);
    }

    private string? _thumbPath;
    private bool _deviceLostRetried;

    public void FrameModel()
    {
        MeshViewerSession.Turntable.PauseFromUser();
        if (_native != 0 && MeshPresenterNative.TryBounds(_native, out var min, out var max))
        {
            _camera.Frame(min[0], min[1], min[2], max[0], max[1], max[2], resetOrientation: false);
        }

        RequestDraw();
    }

    public void ResetView()
    {
        MeshViewerSession.Turntable.OnReset();
        _camera.ResetView();
        RequestDraw();
    }

    public void ToggleWireframe()
    {
        MeshViewerSession.Wireframe = !MeshViewerSession.Wireframe;
        RequestDraw();
    }

    public void ToggleTurntable()
    {
        MeshViewerSession.Turntable.Toggle();
        RequestDraw();
    }

    public void SetShading(MeshShadingMode mode)
    {
        MeshViewerSession.Shading = mode;
        MeshViewerSession.ShadingChangedThisSession = true;
        RequestDraw();
    }

    public void CycleShading()
    {
        var next = MeshViewerSession.Shading switch
        {
            MeshShadingMode.Lit => MeshShadingMode.BaseColour,
            MeshShadingMode.BaseColour => MeshShadingMode.Toon,
            _ => MeshShadingMode.Lit
        };
        SetShading(next);
    }

    public void SetBackground(MeshBackgroundMode mode)
    {
        MeshViewerSession.Background = MeshBackground.ClampPhase1(mode);
        RequestDraw();
    }

    public bool HandleKey(VirtualKey key, bool shift, bool control)
    {
        if (key == VirtualKey.W && !control && !shift)
        {
            ToggleWireframe();
            return true;
        }

        if (key == VirtualKey.T && !control && !shift)
        {
            ToggleTurntable();
            return true;
        }

        if (key == VirtualKey.F && shift)
        {
            ResetView();
            return true;
        }

        if ((key == VirtualKey.F || key == VirtualKey.Number0) && !control)
        {
            FrameModel();
            return true;
        }

        if (key == VirtualKey.R && !control)
        {
            ResetView();
            return true;
        }

        if (key == VirtualKey.S && shift && !control)
        {
            CycleShading();
            return true;
        }

        if (shift && !control && key is VirtualKey.Left or VirtualKey.Right or VirtualKey.Up or VirtualKey.Down)
        {
            MeshViewerSession.Turntable.PauseFromUser();
            var step = 5f;
            if (key == VirtualKey.Left) _camera.OrbitDegrees(-step, 0);
            if (key == VirtualKey.Right) _camera.OrbitDegrees(step, 0);
            if (key == VirtualKey.Up) _camera.OrbitDegrees(0, -step);
            if (key == VirtualKey.Down) _camera.OrbitDegrees(0, step);
            RequestDraw();
            return true;
        }

        if (shift && control && key is VirtualKey.Left or VirtualKey.Right or VirtualKey.Up or VirtualKey.Down)
        {
            MeshViewerSession.Turntable.PauseFromUser();
            var dx = key == VirtualKey.Left ? -24f : key == VirtualKey.Right ? 24f : 0f;
            var dy = key == VirtualKey.Up ? -24f : key == VirtualKey.Down ? 24f : 0f;
            _camera.Pan(dx, dy, (float)Math.Max(1, ActualHeight));
            RequestDraw();
            return true;
        }

        if (key is VirtualKey.Add or (VirtualKey)0xBB)
        {
            MeshViewerSession.Turntable.PauseFromUser();
            _camera.ZoomNotches(1f);
            RequestDraw();
            return true;
        }

        if (key is VirtualKey.Subtract or (VirtualKey)0xBD)
        {
            MeshViewerSession.Turntable.PauseFromUser();
            _camera.ZoomNotches(-1f);
            RequestDraw();
            return true;
        }

        return false;
    }

    private void SmoothMeshSurface_Loaded(object sender, RoutedEventArgs e)
    {
        _timer = DispatcherQueue.CreateTimer();
        _timer.Interval = TimeSpan.FromMilliseconds(16);
        _timer.Tick += MeshTimer_Tick;
        _timer.Start();
        LoadCurrent();
    }

    private void SmoothMeshSurface_Unloaded(object sender, RoutedEventArgs e)
    {
        if (_timer is not null)
        {
            _timer.Stop();
            _timer.Tick -= MeshTimer_Tick;
            _timer = null;
        }

        ReleaseDevice();
    }

    private void MeshTimer_Tick(DispatcherQueueTimer sender, object args)
    {
        var now = DateTime.UtcNow;
        var dt = (float)(now - _lastTick).TotalSeconds;
        _lastTick = now;
        var yaw = MeshViewerSession.Turntable.Advance(dt);
        if (yaw != 0f)
        {
            _camera.AddYaw(yaw);
            RequestDraw();
        }
    }

    private void LoadCurrent()
    {
        if (string.IsNullOrWhiteSpace(_path))
        {
            return;
        }

        if (!MeshPresenterNative.IsAvailable)
        {
            ShowPlaceholder("3D preview");
            return;
        }

        try
        {
            if (!MeshGpuSlot.TryClaim(MeshGpuSlot.Mesh))
            {
                ShowPlaceholder("3D preview");
                return;
            }

            EnsureAttached();
            if (_native == 0)
            {
                ShowPlaceholder("3D preview");
                return;
            }

            var ext = Path.GetExtension(_path);
            if (!ext.Equals(".fbx", StringComparison.OrdinalIgnoreCase))
            {
                ShowPlaceholder("Couldn't open this model");
                ReleaseDevice();
                return;
            }

            TxtMeshStatus.Text = "Loading model";
            PnlMeshPlaceholder.Visibility = Visibility.Visible;
            var status = MeshPresenterNative.LoadFbx(_native, _path);
            if (status != 0)
            {
                ShowPlaceholder("Couldn't open this model");
                ReleaseDevice();
                return;
            }

            if (MeshPresenterNative.TryBounds(_native, out var min, out var max))
            {
                _camera.Aspect = (float)(Math.Max(1, ActualWidth) / Math.Max(1, ActualHeight));
                _camera.Frame(min[0], min[1], min[2], max[0], max[1], max[2], resetOrientation: true);
            }

            MeshViewerSession.Turntable.OnModelOpened();
            PnlMeshPlaceholder.Visibility = Visibility.Collapsed;
            ImgMeshThumb.Visibility = Visibility.Collapsed;
            _deviceLostRetried = false;
            PersistSession();
            RequestDraw();
        }
        catch (DllNotFoundException)
        {
            ShowPlaceholder("3D preview");
            ReleaseDevice();
        }
        catch (Exception ex)
        {
            ShowPlaceholder("Couldn't open this model");
            ReleaseDevice();
            Helpers.ErrorReporter.LogOnly("mesh-load", ex);
        }
    }

    private void ShowPlaceholder(string message)
    {
        TxtMeshStatus.Text = message;
        PnlMeshPlaceholder.Visibility = Visibility.Visible;
        if (!string.IsNullOrWhiteSpace(_thumbPath) && File.Exists(_thumbPath))
        {
            try
            {
                ImgMeshThumb.Source = new BitmapImage(new Uri(_thumbPath));
                ImgMeshThumb.Visibility = Visibility.Visible;
            }
            catch
            {
                ImgMeshThumb.Visibility = Visibility.Collapsed;
            }
        }
        else
        {
            ImgMeshThumb.Visibility = Visibility.Collapsed;
        }
    }

    private void EnsureAttached()
    {
        if (_attached && _native != 0)
        {
            return;
        }

        _native = MeshPresenterNative.Create();
        if (_native == 0)
        {
            return;
        }

        var scale = (float)(XamlRoot?.RasterizationScale ?? 1.0);
        var w = (uint)Math.Max(2, ActualWidth * scale);
        var h = (uint)Math.Max(2, ActualHeight * scale);
        if (MeshPresenterNative.CreateSwapchain(_native, w, h, out _swapChain) != 0 || _swapChain == 0)
        {
            TxtMeshStatus.Text = MeshPresenterNative.LastError(_native);
            return;
        }

        _attached = HostSmooth.BindExternalSwapChain(_swapChain, scale, scale);
    }

    private void RequestDraw()
    {
        if (_native == 0 || !_attached)
        {
            return;
        }

        var scale = (float)(XamlRoot?.RasterizationScale ?? 1.0);
        var w = (uint)Math.Max(2, ActualWidth * scale);
        var h = (uint)Math.Max(2, ActualHeight * scale);
        _ = MeshPresenterNative.Resize(_native, w, h);
        _camera.Aspect = (float)(Math.Max(1, ActualWidth) / Math.Max(1, ActualHeight));
        var m = new float[16];
        _camera.ViewProj(m);
        _camera.Eye(out var ex, out var ey, out var ez);
        _ = MeshPresenterNative.SetCamera(_native, m, ex, ey, ez);
        var light = ActualTheme == ElementTheme.Light;
        _ = MeshPresenterNative.SetView(
            _native,
            (int)MeshViewerSession.Shading,
            MeshViewerSession.Wireframe,
            (int)MeshBackground.ClampPhase1(MeshViewerSession.Background),
            light);
        var result = MeshPresenterNative.Render(_native);
        if (result == 5)
        {
            RecoverDeviceLost();
        }
    }

    private void RecoverDeviceLost()
    {
        if (_deviceLostRetried)
        {
            ShowPlaceholder("Graphics device lost");
            ReleaseDevice();
            return;
        }

        _deviceLostRetried = true;
        var path = _path;
        var thumb = _thumbPath;
        ReleaseDevice();
        _path = path;
        _thumbPath = thumb;
        LoadCurrent();
    }

    private const string LastEnvironmentKey = "MeshLastEnvironment";

    private void PersistSession()
    {
        try
        {
            var values = ApplicationData.Current.LocalSettings.Values;
            if (values[LastEnvironmentKey] is string stored)
            {
                MeshViewerSession.LastEnvironment = MeshViewerSession.EnvironmentForNewSession(stored);
            }

            values[LastEnvironmentKey] = MeshViewerSession.LastEnvironment;
        }
        catch
        {
            // Settings persistence must not blank the stage.
        }
    }

    private void Mesh_SizeChanged(object sender, SizeChangedEventArgs e) => RequestDraw();

    private void Mesh_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        var pt = e.GetCurrentPoint(this);
        _pointerId = pt.PointerId;
        _last = pt.Position;
        _dragging = true;
        _moved = false;
        _panning = pt.Properties.IsMiddleButtonPressed || pt.Properties.IsRightButtonPressed;
        CapturePointer(e.Pointer);
        e.Handled = true;
    }

    private void Mesh_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_dragging || e.Pointer.PointerId != _pointerId)
        {
            return;
        }

        var pt = e.GetCurrentPoint(this);
        var dx = (float)(pt.Position.X - _last.X);
        var dy = (float)(pt.Position.Y - _last.Y);
        var threshold = e.Pointer.PointerDeviceType == Microsoft.UI.Input.PointerDeviceType.Mouse ? 4f : 8f;
        if (!_moved && MathF.Sqrt(dx * dx + dy * dy) < threshold)
        {
            return;
        }

        _moved = true;
        _last = pt.Position;
        MeshViewerSession.Turntable.PauseFromUser();
        if (_panning)
        {
            _camera.Pan(dx, dy, (float)Math.Max(1, ActualHeight));
        }
        else
        {
            _camera.Orbit(dx, dy, (float)Math.Max(1, ActualWidth), (float)Math.Max(1, ActualHeight));
        }

        RequestDraw();
        e.Handled = true;
    }

    private void Mesh_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        _dragging = false;
        ReleasePointerCapture(e.Pointer);
        e.Handled = true;
    }

    private void Mesh_PointerWheelChanged(object sender, PointerRoutedEventArgs e)
    {
        var delta = e.GetCurrentPoint(this).Properties.MouseWheelDelta;
        MeshViewerSession.Turntable.PauseFromUser();
        _camera.ZoomNotches(delta / 120f);
        RequestDraw();
        e.Handled = true;
    }

    private void Mesh_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        FrameModel();
        e.Handled = true;
    }
}
