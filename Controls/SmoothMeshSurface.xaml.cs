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
        _loadEpoch++;
        ReleaseDeviceCore();
    }

    private void ReleaseDeviceCore()
    {
        HostSmooth.UnbindExternalSwapChain();
        _swapChain = 0;
        if (_native != 0)
        {
            MeshPresenterNative.Destroy(_native);
            _native = 0;
        }

        _attached = false;
        MeshGpuSlot.Release(MeshGpuSlot.Mesh, _gpuToken);
        _gpuToken = 0;
        _drawDirty = false;
        CancelSlotWait();
        _timer?.Stop();
        BrdMeshWarning.Visibility = Visibility.Collapsed;
    }

    private void AbandonLoad(string message)
    {
        ReleaseDeviceCore();
        MeshDetailsFailed?.Invoke();
        ShowPlaceholder(message);
    }

    public void Detach()
    {
        MeshGpuSlot.Released -= OnGpuSlotReleased;
        if (_timer is not null)
        {
            _timer.Stop();
            _timer.Tick -= MeshTimer_Tick;
            _timer = null;
        }

        CancelSlotWait();
        ImgMeshThumb.Source = null;
        ReleaseDevice();
        UnsubscribeAppTheme();
    }

    private string? _thumbPath;
    private bool _deviceLostRetried;
    private int _gpuToken;
    private int _loadEpoch;
    private uint _drawW;
    private uint _drawH;
    private bool _drawDirty;
    public event Action? ToolbarChanged;
    public event Action<string>? DetailsReady;
    public event Action<string, string, string, string>? MeshSectionsReady;
    public event Action? MeshDetailsCleared;
    public event Action? MeshDetailsFailed;

    private static bool AppThemeIsLight()
    {
        if (App.Window?.Content is FrameworkElement root)
        {
            return root.ActualTheme == ElementTheme.Light;
        }

        return Application.Current?.RequestedTheme == ApplicationTheme.Light;
    }

    public void ApplyMotionPreference()
    {
        var enabled = true;
        try
        {
            enabled = new Windows.UI.ViewManagement.UISettings().AnimationsEnabled;
        }
        catch
        {
            enabled = true;
        }

        MeshViewerSession.Turntable.EnabledByMotion = enabled;
        if (!enabled)
        {
            MeshViewerSession.Turntable.PauseFromUser();
        }
    }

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
        ToolbarChanged?.Invoke();
        RequestDraw();
    }

    public void ToggleTurntable()
    {
        ApplyMotionPreference();
        MeshViewerSession.Turntable.Toggle();
        ToolbarChanged?.Invoke();
        SyncTimer();
        RequestDraw();
    }

    public void SetShading(MeshShadingMode mode)
    {
        MeshViewerSession.Shading = mode;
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
        if (_timer is not null)
        {
            _timer.Stop();
            _timer.Tick -= MeshTimer_Tick;
        }

        MeshGpuSlot.Released -= OnGpuSlotReleased;
        MeshGpuSlot.Released += OnGpuSlotReleased;
        _timer = DispatcherQueue.CreateTimer();
        _timer.Interval = TimeSpan.FromMilliseconds(16);
        _timer.Tick += MeshTimer_Tick;
        ApplyMotionPreference();
        SubscribeAppTheme();
        LoadCurrent();
    }

    private FrameworkElement? _themeRoot;

    private void SubscribeAppTheme()
    {
        UnsubscribeAppTheme();
        if (App.Window?.Content is FrameworkElement root)
        {
            _themeRoot = root;
            _themeRoot.ActualThemeChanged += OnAppThemeChanged;
        }
    }

    private void UnsubscribeAppTheme()
    {
        if (_themeRoot is not null)
        {
            _themeRoot.ActualThemeChanged -= OnAppThemeChanged;
            _themeRoot = null;
        }
    }

    private void OnAppThemeChanged(FrameworkElement sender, object args) => RequestDraw();

    private void SmoothMeshSurface_Unloaded(object sender, RoutedEventArgs e)
    {
        if (_timer is not null)
        {
            _timer.Stop();
            _timer.Tick -= MeshTimer_Tick;
            _timer = null;
        }

        MeshGpuSlot.Released -= OnGpuSlotReleased;
        CancelSlotWait();
        ImgMeshThumb.Source = null;
        UnsubscribeAppTheme();
        ReleaseDevice();
    }

    private void OnGpuSlotReleased()
    {
        if (!_waitingForSlot)
        {
            return;
        }

        _waitingForSlot = false;
        var token = MeshGpuSlot.ClaimWaitingMesh();
        if (token == 0)
        {
            BeginSlotWait();
            return;
        }

        _gpuToken = token;
        LoadCurrent();
    }

    private void BeginSlotWait()
    {
        if (_waitingForSlot)
        {
            return;
        }

        _waitingForSlot = true;
        MeshGpuSlot.WaitForMesh();
    }

    private void CancelSlotWait()
    {
        if (!_waitingForSlot)
        {
            return;
        }

        _waitingForSlot = false;
        MeshGpuSlot.CancelMeshWait();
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
            _drawDirty = true;
        }

        if (_drawDirty)
        {
            _drawDirty = false;
            DrawNow();
        }

        SyncTimer();
    }

    private void SyncTimer()
    {
        if (_timer is null)
        {
            return;
        }

        if (MeshViewerSession.Turntable.State == MeshTurntableState.Running || _drawDirty)
        {
            if (!_timer.IsRunning)
            {
                _lastTick = DateTime.UtcNow;
                _timer.Start();
            }
        }
        else if (_timer.IsRunning)
        {
            _timer.Stop();
        }
    }

    private bool _waitingForSlot;
    private DateTime _slotPollAt;

    private async void LoadCurrent()
    {
        var epoch = ++_loadEpoch;
        CancelSlotWait();
        var dllAvailable = false;
        try
        {
            dllAvailable = MeshPresenterNative.IsAvailable;
        }
        catch (DllNotFoundException)
        {
            dllAvailable = false;
        }

        var live = _native != 0 && _attached && MeshPresenterNative.IsHealthy(_native);
        if (_native != 0 && !live)
        {
            ReleaseDeviceCore();
        }

        var keep = MeshDeviceReuse.KeepsLiveDevice(live, _path, dllAvailable);
        if (!keep)
        {
            ReleaseDeviceCore();
        }
        else
        {
            BrdMeshWarning.Visibility = Visibility.Collapsed;
        }

        if (string.IsNullOrWhiteSpace(_path))
        {
            AbandonLoad("3D preview");
            return;
        }

        var ext = Path.GetExtension(_path);
        if (!ext.Equals(".fbx", StringComparison.OrdinalIgnoreCase))
        {
            AbandonLoad("3D preview");
            return;
        }

        if (!dllAvailable)
        {
            AbandonLoad("3D preview");
            return;
        }

        var path = _path;
        try
        {
            _gpuToken = MeshGpuSlot.TryClaim(MeshGpuSlot.Mesh, _gpuToken);
            if (_gpuToken == 0)
            {
                ShowPlaceholder("Close the other 3D view to preview here");
                MeshDetailsCleared?.Invoke();
                BeginSlotWait();
                return;
            }

            if (!EnsureAttached() || _native == 0 || !_attached)
            {
                AbandonLoad("3D preview");
                return;
            }

            var parseTask = Task.Run(() =>
            {
                var parsed = MeshPresenterNative.ParseFbx(path!, out var info, out var error);
                return (parsed, info, error);
            });

            var finished = await Task.WhenAny(parseTask, Task.Delay(400));
            if (epoch != _loadEpoch)
            {
                var early = await parseTask;
                MeshPresenterNative.FreeParsed(early.parsed);
                return;
            }

            if (finished != parseTask)
            {
                TxtMeshStatus.Text = "Loading model";
                PnlMeshPlaceholder.Visibility = Visibility.Visible;
            }

            var result = await parseTask;
            if (epoch != _loadEpoch || !IsLoaded)
            {
                MeshPresenterNative.FreeParsed(result.parsed);
                return;
            }

            if (result.parsed == 0)
            {
                var message = result.info.LoadStatus == 7 || (result.error?.Contains("too large", StringComparison.OrdinalIgnoreCase) ?? false)
                    ? "Model too large to preview"
                    : "Couldn't open this model";
                AbandonLoad(message);
                return;
            }

            if (!_attached || _native == 0)
            {
                MeshPresenterNative.FreeParsed(result.parsed);
                AbandonLoad("3D preview");
                return;
            }

            var attach = MeshPresenterNative.AttachMesh(_native, result.parsed);
            MeshPresenterNative.FreeParsed(result.parsed);
            if (MeshAttachResult.NeedsDeviceRecovery(attach))
            {
                RecoverDeviceLost();
                return;
            }

            if (attach != 0)
            {
                AbandonLoad(attach == MeshAttachResult.TooLarge ? "Model too large to preview" : "Couldn't open this model");
                return;
            }

            if (MeshPresenterNative.TryBounds(_native, out var min, out var max))
            {
                _camera.Aspect = (float)(Math.Max(1, ActualWidth) / Math.Max(1, ActualHeight));
                _camera.Frame(min[0], min[1], min[2], max[0], max[1], max[2], resetOrientation: true);
            }

            if (MeshPresenterNative.TryInfo(_native, out var loaded))
            {
                DetailsReady?.Invoke(loaded.AxisUnits);
                MeshSectionsReady?.Invoke(
                    MeshDetailsFormat.Geometry(
                        loaded.Triangles,
                        loaded.Vertices,
                        loaded.Meshes,
                        loaded.MaxX - loaded.MinX,
                        loaded.MaxY - loaded.MinY,
                        loaded.MaxZ - loaded.MinZ),
                    MeshDetailsFormat.Materials(loaded.Materials),
                    MeshDetailsFormat.Textures(loaded.Textures, loaded.MissingTextures, loaded.MissingNames),
                    MeshDetailsFormat.Animation(loaded.Animations));
                string? warning = null;
                if (loaded.MissingTextures > 0)
                {
                    var noun = loaded.MissingTextures == 1 ? "texture" : "textures";
                    warning = $"{loaded.MissingTextures} {noun} missing · shown with defaults";
                }

                if (loaded.Large != 0)
                {
                    var large = $"Large model · {loaded.Triangles / 1000000.0:0.0}M triangles · may be slow";
                    warning = warning is null ? large : warning + " · " + large;
                }

                if (warning is null)
                {
                    BrdMeshWarning.Visibility = Visibility.Collapsed;
                }
                else
                {
                    ShowWarning(warning);
                }
            }

            MeshViewerSession.Turntable.OnModelOpened();
            PnlMeshPlaceholder.Visibility = Visibility.Collapsed;
            ImgMeshThumb.Visibility = Visibility.Collapsed;
            _deviceLostRetried = false;
            ToolbarChanged?.Invoke();
            RequestDraw();
        }
        catch (DllNotFoundException)
        {
            if (epoch == _loadEpoch)
            {
                AbandonLoad("3D preview");
            }
        }
        catch (Exception ex)
        {
            if (epoch == _loadEpoch)
            {
                AbandonLoad("Couldn't open this model");
                Helpers.ErrorReporter.LogOnly("mesh-load", ex);
            }
        }
    }

    private void ShowWarning(string text)
    {
        TxtMeshWarning.Text = text;
        BrdMeshWarning.Visibility = Visibility.Visible;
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
            ImgMeshThumb.Source = null;
            ImgMeshThumb.Visibility = Visibility.Collapsed;
        }
    }

    private bool EnsureAttached()
    {
        if (_attached && _native != 0)
        {
            return true;
        }

        if (_native != 0)
        {
            HostSmooth.UnbindExternalSwapChain();
            MeshPresenterNative.Destroy(_native);
            _native = 0;
            _swapChain = 0;
            _attached = false;
        }

        _native = MeshPresenterNative.Create();
        if (_native == 0 || !MeshPresenterNative.IsReady(_native))
        {
            return false;
        }

        var scale = (float)(XamlRoot?.RasterizationScale ?? 1.0);
        var w = (uint)Math.Max(2, ActualWidth * scale);
        var h = (uint)Math.Max(2, ActualHeight * scale);
        if (MeshPresenterNative.CreateSwapchain(_native, w, h, out _swapChain) != 0 || _swapChain == 0)
        {
            TxtMeshStatus.Text = MeshPresenterNative.LastError(_native);
            return false;
        }

        _drawW = w;
        _drawH = h;
        _attached = HostSmooth.BindExternalSwapChain(_swapChain, scale, scale);
        return _attached;
    }

    private void RequestDraw()
    {
        _drawDirty = true;
        SyncTimer();
        if (_timer is null || !_timer.IsRunning)
        {
            _drawDirty = false;
            DrawNow();
        }
    }

    private void DrawNow()
    {
        if (_native == 0 || !_attached)
        {
            return;
        }

        var scale = (float)(XamlRoot?.RasterizationScale ?? 1.0);
        var w = (uint)Math.Max(2, ActualWidth * scale);
        var h = (uint)Math.Max(2, ActualHeight * scale);
        if (w != _drawW || h != _drawH)
        {
            var resized = MeshPresenterNative.Resize(_native, w, h);
            if (resized == 5)
            {
                RecoverDeviceLost();
                return;
            }

            if (resized != 0)
            {
                AbandonLoad("Couldn't open this model");
                return;
            }

            _drawW = w;
            _drawH = h;
        }
        _camera.Aspect = (float)(Math.Max(1, ActualWidth) / Math.Max(1, ActualHeight));
        var m = new float[16];
        _camera.ViewProj(m);
        _camera.Eye(out var ex, out var ey, out var ez);
        _ = MeshPresenterNative.SetCamera(_native, m, ex, ey, ez);
        var light = AppThemeIsLight();
        var gradient = MeshBackground.ThemeGradient(light);
        _ = MeshPresenterNative.SetGradient(_native, gradient);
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
            return;
        }

        if (result != 0)
        {
            AbandonLoad("Couldn't open this model");
        }
    }

    private void RecoverDeviceLost()
    {
        if (_deviceLostRetried)
        {
            AbandonLoad("Graphics device lost");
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

    private void Mesh_SizeChanged(object sender, SizeChangedEventArgs e) => RequestDraw();

    private void EndDrag()
    {
        _dragging = false;
        _pointerId = 0;
    }

    private void Mesh_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (_dragging)
        {
            return;
        }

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
        if (e.Pointer.PointerId != _pointerId)
        {
            return;
        }

        EndDrag();
        ReleasePointerCapture(e.Pointer);
        e.Handled = true;
    }

    private void Mesh_PointerCanceled(object sender, PointerRoutedEventArgs e) => EndDrag();

    private void Mesh_PointerCaptureLost(object sender, PointerRoutedEventArgs e) => EndDrag();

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
