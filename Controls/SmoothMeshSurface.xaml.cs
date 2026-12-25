using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Media.Imaging;
using Palace.Helpers;
using Palace.Services;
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
    private readonly MeshTouchNavigation _nav = new();
    private readonly MeshCameraMotion _cameraMotion = new();
    private DateTime _lastTick = DateTime.UtcNow;
    private bool _hasFocusPoint;
    private float _focusX;
    private float _focusY;
    private float _focusZ;
    private bool _pinchTargetLocked;
    private float _pinchTargetX;
    private float _pinchTargetY;
    private float _pinchTargetZ;
    private float _lastPointerX;
    private float _lastPointerY;
    private bool _reducedMotion;
    private bool _attached;
    private readonly MeshSlotClient _slot = new();
    private readonly MeshModelViewState _viewState = new();
    private readonly MeshLoadRefCount _meshLoads = new();

    public SmoothMeshSurface()
    {
        InitializeComponent();
        // SmoothSwapChainHost keeps Translate/Scale for stills. The mesh
        // surface owns touch itself, so the child panel must not start a
        // WinUI Manipulation and cancel the pointer.
        HostSmooth.ManipulationMode = ManipulationModes.None;
        HostSmooth.Panel.ManipulationMode = ManipulationModes.None;
        Loaded += SmoothMeshSurface_Loaded;
        Unloaded += SmoothMeshSurface_Unloaded;
    }

    public string? LoadedPath => _path;

    public nint NativeHost => _native;

    public int LoadEpoch => _loadEpoch;

    public int AttachedEpoch => _attachedEpoch;

    public string? AssetId => _assetId;

    public bool SlotsReady => MeshMaterialCatalog.SlotsReady(_loadEpoch, _attachedEpoch, _native != 0);

    public event Action? MaterialsChipRequested;

    public event Action<float, float>? ContextMenuRequested;

    public event Action? InputModalityChanged;

    public bool LastInputWasTouch => _nav.LastInputWasTouch;

    public IReadOnlyList<MeshMaterialSlotRecord> ListMaterialSlots()
    {
        if (!SlotsReady)
        {
            return [];
        }

        var count = MeshPresenterNative.HostSlotCount(_native);
        var slots = new List<MeshMaterialSlotRecord>(count);
        for (var i = 0; i < count; i++)
        {
            if (MeshPresenterNative.TryHostSlot(_native, i, out var slot))
            {
                slots.Add(MeshMaterialCatalog.FromNative(slot));
            }
        }

        return slots;
    }

    public bool ApplyMaterialTexture(int materialIndex, int channel, string? path)
    {
        if (!SlotsReady)
        {
            return false;
        }

        var status = string.IsNullOrWhiteSpace(path)
            ? MeshPresenterNative.ClearSlotTexture(_native, materialIndex, channel)
            : MeshPresenterNative.SetSlotTexture(_native, materialIndex, channel, path);
        if (status == 0)
        {
            RequestDraw();
            return true;
        }

        return false;
    }

    public byte[]? MaterialSlotThumb(int index, out int width, out int height)
    {
        width = 0;
        height = 0;
        return SlotsReady ? MeshPresenterNative.HostSlotThumb(_native, index, out width, out height) : null;
    }

    public MeshCameraSnapshot ExportSnapshot() => MeshCameraSnapshot.From(_camera);

    public void ApplyCameraSnapshot(MeshCameraSnapshot snapshot)
    {
        _camera.ApplySnapshot(snapshot, resetOrientation: false);
        RequestDraw();
    }

    private bool MeshDeviceLive()
    {
        if (_native == 0 || !_attached)
        {
            return false;
        }

        try
        {
            return MeshPresenterNative.IsHealthy(_native);
        }
        catch (DllNotFoundException)
        {
            return false;
        }
        catch (EntryPointNotFoundException)
        {
            return false;
        }
    }

    public void ShowModel(
        string? path,
        string? thumbPath = null,
        string? assetId = null,
        MeshCameraSnapshot? cameraHandoff = null)
    {
        var swapping = !string.Equals(_path, path, StringComparison.OrdinalIgnoreCase);
        _path = path;
        _thumbPath = thumbPath;
        _assetId = assetId;
        if (swapping)
        {
            ClearInteractionState();
        }

        var deviceLive = MeshDeviceLive();
        var skipReload = _viewState.ShowModel(
            path,
            cameraHandoff,
            deviceLive,
            _meshLoads.InFlight,
            IsLoaded);
        if (skipReload && cameraHandoff is { } liveHandoff && deviceLive)
        {
            ApplyCameraSnapshot(liveHandoff);
            return;
        }

        if (skipReload)
        {
            return;
        }

        if (!IsLoaded)
        {
            return;
        }

        LoadCurrent();
    }

    public async Task ApplyDefaultOverridesAsync()
    {
        var epoch = _loadEpoch;
        var assetId = _assetId;
        if (!SlotsReady || string.IsNullOrWhiteSpace(assetId))
        {
            return;
        }

        var native = ListMaterialSlots();
        await AppServices.Catalog.SyncMeshMaterialSlotsAsync(assetId, native);
        if (!ApplyStillCurrent(epoch, assetId))
        {
            return;
        }

        var overrides = await AppServices.Catalog.GetMeshMaterialOverridesAsync(assetId);
        if (!ApplyStillCurrent(epoch, assetId))
        {
            return;
        }

        foreach (var decision in MeshMaterialCatalog.PlanDefaultApplies(native, overrides, CloudFile.IsOnlineOnly))
        {
            if (!ApplyStillCurrent(epoch, assetId))
            {
                return;
            }

            if (decision.Kind == MeshMaterialApplyKind.Skip)
            {
                continue;
            }

            ApplyMaterialTexture(
                decision.MaterialIndex,
                (int)decision.Channel,
                decision.Kind == MeshMaterialApplyKind.Apply ? decision.Path : null);
        }
    }

    private bool ApplyStillCurrent(int epoch, string? assetId) =>
        MeshMaterialCatalog.ApplyStillCurrent(epoch, _loadEpoch, assetId, _assetId, _native != 0, _attachedEpoch);

    public void ReleaseDevice()
    {
        _loadEpoch++;
        ReleaseDeviceCore();
    }

    private void ReleaseDeviceCore()
    {
        ReleaseNativeOnly();
        _slot.ReleaseSlot();
        _drawDirty = false;
        _timer?.Stop();
        BrdMeshWarning.Visibility = Visibility.Collapsed;
        _viewState.ResetHandoffState();
    }

    private void ReleaseNativeOnly()
    {
        HostSmooth.UnbindExternalSwapChain();
        _swapChain = 0;
        _drawW = 0;
        _drawH = 0;
        if (_native != 0)
        {
            MeshPresenterNative.Destroy(_native);
            _native = 0;
        }

        _attached = false;
        _attachedEpoch = 0;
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
        MeshNavigationSettings.Changed -= OnMeshNavigationSettingsChanged;
        if (_timer is not null)
        {
            _timer.Stop();
            _timer.Tick -= MeshTimer_Tick;
            _timer = null;
        }

        _slot.CancelWait();
        ImgMeshThumb.Source = null;
        ReleaseDevice();
        UnsubscribeAppTheme();
    }

    private string? _thumbPath;
    private string? _assetId;
    private bool _deviceLostRetried;
    private int _loadEpoch;
    private int _attachedEpoch;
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
        _reducedMotion = !enabled;
        if (!enabled)
        {
            PauseTurntable();
        }
    }

    public void FrameModel()
    {
        PauseTurntable();
        _hasFocusPoint = false;
        if (_native != 0 && MeshPresenterNative.TryBounds(_native, out var min, out var max))
        {
            var from = MeshCameraSnapshot.From(_camera);
            _camera.Frame(min[0], min[1], min[2], max[0], max[1], max[2], resetOrientation: false);
            BeginCameraMotion(from);
        }

        RequestDraw();
    }

    public void ResetView()
    {
        MeshViewerSession.Turntable.OnReset();
        ToolbarChanged?.Invoke();
        _hasFocusPoint = false;
        var from = MeshCameraSnapshot.From(_camera);
        _camera.ResetView();
        BeginCameraMotion(from);
        RequestDraw();
    }

    private void PauseTurntable()
    {
        var before = MeshViewerSession.Turntable.State;
        MeshViewerSession.Turntable.PauseFromUser();
        if (MeshViewerSession.Turntable.State != before)
        {
            ToolbarChanged?.Invoke();
        }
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
            PauseTurntable();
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
            PauseTurntable();
            var dx = key == VirtualKey.Left ? -24f : key == VirtualKey.Right ? 24f : 0f;
            var dy = key == VirtualKey.Up ? -24f : key == VirtualKey.Down ? 24f : 0f;
            _camera.Pan(dx, dy, (float)Math.Max(1, ActualHeight));
            RequestDraw();
            return true;
        }

        if (key is VirtualKey.Add or (VirtualKey)0xBB)
        {
            PauseTurntable();
            _camera.ZoomNotches(1f);
            RequestDraw();
            return true;
        }

        if (key is VirtualKey.Subtract or (VirtualKey)0xBD)
        {
            PauseTurntable();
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
        MeshNavigationSettings.Changed -= OnMeshNavigationSettingsChanged;
        MeshNavigationSettings.Changed += OnMeshNavigationSettingsChanged;
        RefreshMeshNarratorHelp();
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
        MeshNavigationSettings.Changed -= OnMeshNavigationSettingsChanged;
        _slot.CancelWait();
        ImgMeshThumb.Source = null;
        UnsubscribeAppTheme();
        ClearInteractionState();
        ReleaseDevice();
    }

    private void OnGpuSlotReleased()
    {
        if (_slot.OnReleased())
        {
            LoadCurrent();
        }
    }

    private void OnMeshNavigationSettingsChanged(object? sender, EventArgs e)
    {
        RefreshMeshNarratorHelp();
        RequestDraw();
    }

    private void RefreshMeshNarratorHelp() =>
        AutomationProperties.SetHelpText(
            GrdMeshRoot,
            MeshTouchpadCaption.NarratorHelp(MeshViewerSession.LastInputWasTouch));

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

        var navTick = _nav.Tick(Environment.TickCount64, NavOptions());
        ApplyNavOutput(navTick);
        if (_cameraMotion.Tick(_camera, dt * 1000f, _reducedMotion))
        {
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

        if (MeshViewerSession.Turntable.State == MeshTurntableState.Running
            || _drawDirty
            || _nav.Phase is MeshNavPhase.Pending or MeshNavPhase.Inertia
            || _cameraMotion.Active)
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

    private async void LoadCurrent()
    {
        _meshLoads.Enter();
        var epoch = ++_loadEpoch;
        _attachedEpoch = 0;
        try
        {
            await LoadCurrentCore(epoch);
        }
        finally
        {
            _meshLoads.Exit();
        }
    }

    private async Task LoadCurrentCore(int epoch)
    {
        var dllAvailable = false;
        var live = false;
        try
        {
            dllAvailable = MeshPresenterNative.IsAvailable;
            live = _native != 0 && _attached && MeshPresenterNative.IsHealthy(_native);
        }
        catch (DllNotFoundException)
        {
            dllAvailable = false;
            live = false;
        }
        catch (EntryPointNotFoundException)
        {
            dllAvailable = false;
            live = false;
        }

        if (_slot.PrepareLoad(_native != 0, live, _path, dllAvailable, out var keep))
        {
            ReleaseNativeOnly();
        }

        if (keep)
        {
            BrdMeshWarning.Visibility = Visibility.Collapsed;
        }

        var blocked = MeshPlaceholder.ForPath(_path);
        if (blocked.Length > 0)
        {
            AbandonLoad(blocked);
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
            _slot.ClaimForLoad();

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
                Helpers.ErrorReporter.LogOnly(
                    "mesh-load",
                    new InvalidOperationException(string.IsNullOrWhiteSpace(result.error) ? "FBX load failed" : result.error));
                AbandonLoad(MeshPlaceholder.ForLoadError(result.info.LoadStatus, result.error));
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
                Helpers.ErrorReporter.LogOnly(
                    "mesh-load",
                    new InvalidOperationException(MeshPresenterNative.LastError(_native)));
                AbandonLoad(attach == MeshAttachResult.TooLarge ? "Model too large to preview" : "Couldn't open this model");
                return;
            }

            _attachedEpoch = epoch;
            try
            {
                await ApplyDefaultOverridesAsync();
            }
            catch (Exception ex)
            {
                Helpers.ErrorReporter.LogOnly("mesh-materials", ex);
            }

            if (epoch != _loadEpoch || !IsLoaded || _native == 0)
            {
                return;
            }

            if (MeshPresenterNative.TryBounds(_native, out var min, out var max))
            {
                _camera.Aspect = (float)(Math.Max(1, ActualWidth) / Math.Max(1, ActualHeight));
                if (_viewState.PendingHandoff is { } handoff)
                {
                    _camera.Frame(min[0], min[1], min[2], max[0], max[1], max[2], resetOrientation: false);
                    _camera.ApplySnapshot(handoff, resetOrientation: false);
                    _viewState.OnHandoffAppliedAfterFrame();
                }
                else
                {
                    var reset = _viewState.ShouldResetOrientationOnFrame;
                    _camera.Frame(min[0], min[1], min[2], max[0], max[1], max[2], resetOrientation: reset);
                    _viewState.OnFramedWithoutHandoff();
                }
            }
            else
            {
                _viewState.ResetHandoffState();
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
        BtnMeshWarningMaterials.Visibility = text.Contains("missing", StringComparison.OrdinalIgnoreCase)
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void MeshWarning_Tapped(object sender, TappedRoutedEventArgs e)
    {
        if (BtnMeshWarningMaterials.Visibility == Visibility.Visible)
        {
            MaterialsChipRequested?.Invoke();
        }
    }

    private void MeshWarningMaterials_Click(object sender, RoutedEventArgs e) =>
        MaterialsChipRequested?.Invoke();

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
        _loadEpoch++;
        ReleaseNativeOnly();
        BrdMeshWarning.Visibility = Visibility.Collapsed;
        _drawDirty = false;
        _drawW = 0;
        _drawH = 0;
        _timer?.Stop();
        _path = path;
        _thumbPath = thumb;
        LoadCurrent();
    }

    private void Mesh_SizeChanged(object sender, SizeChangedEventArgs e) => RequestDraw();

    private void Mesh_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (PointerStartsOnChrome(e))
        {
            return;
        }

        var sample = SampleFrom(e);
        _lastPointerX = sample.X;
        _lastPointerY = sample.Y;
        NoteInputModality(sample.Kind);
        var output = _nav.PointerDown(sample, NavOptions());
        if (!output.Consumed)
        {
            return;
        }

        GrdMeshRoot.CapturePointer(e.Pointer);
        if (_nav.Phase == MeshNavPhase.PanZoom)
        {
            LockPinchTarget(output.PinchCenterX, output.PinchCenterY);
        }

        ApplyNavOutput(output);
        e.Handled = true;
        SyncTimer();
    }

    private void Mesh_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        var sample = SampleFrom(e);
        _lastPointerX = sample.X;
        _lastPointerY = sample.Y;
        var output = _nav.PointerMove(sample, NavOptions());
        if (!output.Consumed)
        {
            return;
        }

        ApplyNavOutput(output);
        e.Handled = true;
    }

    private void Mesh_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        var output = _nav.PointerUp(SampleFrom(e), NavOptions());
        GrdMeshRoot.ReleasePointerCapture(e.Pointer);
        if (!output.Consumed)
        {
            return;
        }

        ApplyNavOutput(output);
        e.Handled = true;
        SyncTimer();
    }

    private void Mesh_PointerCanceled(object sender, PointerRoutedEventArgs e)
    {
        ClearInteractionState();
    }

    private void Mesh_PointerCaptureLost(object sender, PointerRoutedEventArgs e)
    {
        // Intentional ReleasePointerCapture after the last finger lifts must
        // not cancel release inertia. Only drop contacts that are still live.
        if (_nav.ContactCount > 0)
        {
            _nav.CancelActiveContacts();
            ClearPinchTarget();
        }
    }

    private void Mesh_PointerWheelChanged(object sender, PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(this);
        var props = point.Properties;
        var delta = props.MouseWheelDelta;
        if (delta == 0)
        {
            return;
        }

        _nav.CancelInertia();
        _cameraMotion.Cancel();
        ClearPinchTarget();

        var control = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control)
            .HasFlag(CoreVirtualKeyStates.Down);
        var shift = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift)
            .HasFlag(CoreVirtualKeyStates.Down);
        var isTouchpad = MeshWheelInput.IsTouchpadScroll(
            e.Pointer.PointerDeviceType == PointerDeviceType.Touchpad,
            control);

        PauseTurntable();

        if (control || MeshWheelInput.IsCtrlPinch(delta, control))
        {
            _camera.ZoomNotches(MeshWheelInput.WheelNotches(delta));
        }
        else if (isTouchpad)
        {
            var scrollDip = (float)delta / 120f * 12f;

            if (shift)
            {
                var panDx = props.IsHorizontalMouseWheel ? scrollDip : 0f;
                var panDy = props.IsHorizontalMouseWheel ? 0f : -scrollDip;
                _camera.Pan(panDx, panDy, (float)Math.Max(1, ActualHeight));
            }
            else if (MeshNavigationSettings.Style == TouchpadNavigationStyle.Blender)
            {
                var h = props.IsHorizontalMouseWheel ? scrollDip : 0f;
                var v = props.IsHorizontalMouseWheel ? 0f : -scrollDip;
                _camera.OrbitTouchpadScroll(h, v, MeshNavigationSettings.InvertOrbit);
            }
            else
            {
                _camera.ZoomNotches(MeshWheelInput.WheelNotches(delta));
            }
        }
        else
        {
            _camera.ZoomNotches(MeshWheelInput.WheelNotches(delta));
        }

        RequestDraw();
        e.Handled = true;
    }

    private void Mesh_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if (_nav.SuppressTap)
        {
            e.Handled = true;
            return;
        }

        var pt = e.GetPosition(this);
        HandleDoubleTap((float)pt.X, (float)pt.Y);
        e.Handled = true;
    }

    private void Mesh_RightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        if (ContextMenuRequested is null)
        {
            return;
        }

        ContextMenuRequested.Invoke(_lastPointerX, _lastPointerY);
        e.Handled = true;
    }

    private void Mesh_Holding(object sender, HoldingRoutedEventArgs e)
    {
        // MeshTouchNavigation owns the 500 ms / 8 DIP long-press. System
        // Holding can fire during a slow orbit or a two-finger hold.
        e.Handled = true;
    }

    private MeshNavOptions NavOptions() => new()
    {
        TouchGesturesEnabled = ViewerSettings.TouchGesturesEnabled,
        ReducedMotion = _reducedMotion,
        HasContextMenu = ContextMenuRequested is not null,
        ViewportWidth = (float)Math.Max(1, ActualWidth),
        ViewportHeight = (float)Math.Max(1, ActualHeight)
    };

    private MeshPointerSample SampleFrom(PointerRoutedEventArgs e)
    {
        var pt = e.GetCurrentPoint(this);
        var props = pt.Properties;
        return new MeshPointerSample
        {
            Id = pt.PointerId,
            X = (float)pt.Position.X,
            Y = (float)pt.Position.Y,
            TimeMs = Environment.TickCount64,
            Kind = e.Pointer.PointerDeviceType switch
            {
                PointerDeviceType.Touch => MeshPointerKind.Touch,
                PointerDeviceType.Pen => MeshPointerKind.Pen,
                PointerDeviceType.Touchpad => MeshPointerKind.Touchpad,
                _ => MeshPointerKind.Mouse
            },
            Barrel = props.IsBarrelButtonPressed,
            Eraser = props.IsEraser,
            MiddleButton = props.IsMiddleButtonPressed,
            RightButton = props.IsRightButtonPressed
        };
    }

    private bool PointerStartsOnChrome(PointerRoutedEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source)
        {
            return false;
        }

        for (var node = source; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (ReferenceEquals(node, BrdMeshWarning) || ReferenceEquals(node, BtnMeshWarningMaterials))
            {
                return true;
            }

            if (ReferenceEquals(node, GrdMeshRoot))
            {
                break;
            }
        }

        return false;
    }

    private void NoteInputModality(MeshPointerKind kind)
    {
        var touch = kind == MeshPointerKind.Touch;
        if (MeshViewerSession.LastInputWasTouch == touch && _nav.LastKind == kind)
        {
            MeshViewerSession.LastInputWasTouch = touch;
            return;
        }

        MeshViewerSession.LastInputWasTouch = touch;
        RefreshMeshNarratorHelp();
        InputModalityChanged?.Invoke();
    }

    private void ApplyNavOutput(in MeshNavOutput output)
    {
        if (output.StopInertia)
        {
            _cameraMotion.Cancel();
        }

        if (output.OpenContextMenu)
        {
            ContextMenuRequested?.Invoke(_lastPointerX, _lastPointerY);
        }

        if (_nav.Phase is MeshNavPhase.Idle && !_nav.HasInertia)
        {
            ClearPinchTarget();
        }

        if (!output.HasCameraDelta)
        {
            return;
        }

        PauseTurntable();
        var w = (float)Math.Max(1, ActualWidth);
        var h = (float)Math.Max(1, ActualHeight);
        if (output.OrbitDxDip != 0f || output.OrbitDyDip != 0f)
        {
            _camera.Orbit(output.OrbitDxDip, output.OrbitDyDip, w, h);
        }

        if (output.PanDxDip != 0f || output.PanDyDip != 0f)
        {
            _camera.Pan(output.PanDxDip, output.PanDyDip, h);
        }

        var zoom = output.ZoomFactor == 0f ? 1f : output.ZoomFactor;
        if (MathF.Abs(zoom - 1f) > 0.0001f)
        {
            if (!_pinchTargetLocked)
            {
                LockPinchTarget(output.PinchCenterX, output.PinchCenterY);
            }

            if (_pinchTargetLocked)
            {
                _camera.ZoomToward(zoom, _pinchTargetX, _pinchTargetY, _pinchTargetZ);
            }
            else
            {
                _camera.ZoomByFactor(zoom);
            }
        }

        RequestDraw();
    }

    private void HandleDoubleTap(float x, float y)
    {
        var hit = TryHitModel(x, y, out var hx, out var hy, out var hz);
        var action = MeshHitTest.ClassifyDoubleTap(
            hit,
            _hasFocusPoint,
            hx, hy, hz,
            _focusX, _focusY, _focusZ,
            _camera.BoundsRadius);
        if (action == MeshDoubleTapAction.Frame)
        {
            FrameModel();
            return;
        }

        PauseTurntable();
        _hasFocusPoint = true;
        _focusX = hx;
        _focusY = hy;
        _focusZ = hz;
        var from = MeshCameraSnapshot.From(_camera);
        _camera.FocusPoint(hx, hy, hz);
        BeginCameraMotion(from);
        RequestDraw();
    }

    private bool TryHitModel(float x, float y, out float hx, out float hy, out float hz)
    {
        hx = hy = hz = 0f;
        _camera.Aspect = (float)(Math.Max(1, ActualWidth) / Math.Max(1, ActualHeight));
        _camera.ScreenRay(
            x, y,
            (float)Math.Max(1, ActualWidth),
            (float)Math.Max(1, ActualHeight),
            out var ox, out var oy, out var oz,
            out var dx, out var dy, out var dz);
        return _native != 0
            && MeshPresenterNative.TryRaycast(_native, ox, oy, oz, dx, dy, dz, out hx, out hy, out hz);
    }

    private bool TryHitOrPlane(float x, float y, out float hx, out float hy, out float hz)
    {
        if (TryHitModel(x, y, out hx, out hy, out hz))
        {
            return true;
        }

        _camera.PivotPlanePoint(
            x, y,
            (float)Math.Max(1, ActualWidth),
            (float)Math.Max(1, ActualHeight),
            out hx, out hy, out hz);
        return true;
    }

    private void BeginCameraMotion(MeshCameraSnapshot from)
    {
        var to = MeshCameraSnapshot.From(_camera);
        if (_reducedMotion)
        {
            _cameraMotion.Cancel();
            return;
        }

        _camera.ApplySnapshot(from, resetOrientation: false);
        _cameraMotion.Begin(from, to, reducedMotion: false);
        SyncTimer();
    }

    private void ClearInteractionState()
    {
        _nav.Reset();
        _cameraMotion.Cancel();
        _hasFocusPoint = false;
        ClearPinchTarget();
    }

    private void LockPinchTarget(float x, float y)
    {
        if (TryHitOrPlane(x, y, out _pinchTargetX, out _pinchTargetY, out _pinchTargetZ))
        {
            _pinchTargetLocked = true;
        }
    }

    private void ClearPinchTarget()
    {
        _pinchTargetLocked = false;
        _pinchTargetX = 0f;
        _pinchTargetY = 0f;
        _pinchTargetZ = 0f;
    }
}
