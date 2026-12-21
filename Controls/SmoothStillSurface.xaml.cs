using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Palace.Helpers;
using Palace.Imaging;
using Palace.Models;
using Palace.Services;
using Palace.ViewModels;
using CoreVirtualKeyStates = Windows.UI.Core.CoreVirtualKeyStates;
using DispatcherQueueTimer = Microsoft.UI.Dispatching.DispatcherQueueTimer;
using VirtualKey = Windows.System.VirtualKey;

namespace Palace.Controls;

/// <summary>
/// In-window Smooth still stage for GalleryWindow (PR C). Binds a gallery still
/// path to <see cref="SmoothSwapChainHost"/> + Diligent still presenter.
/// Zoom HUD stays bottom-center so Info open/close does not jump it.
/// </summary>
public sealed partial class SmoothStillSurface : UserControl
{
    private SmoothDiligentPresenter? _presenter;
    private SmoothTileSession? _tiles;
    private SmoothWorkingDecode? _workingDecode;
    private SmoothWorkingDecodeResult? _working;
    private DispatcherQueueTimer? _timer;
    private CancellationTokenSource? _buildCts;
    private Task? _buildTask;
    private bool _hostStarted;
    private SmoothTilePoolPrepMachine _poolPrep = SmoothTilePoolPrepMachine.Reset;
    private int _deviceLostRetryCount;
    private long _nextRecreateDueQpc;
    private bool _gpuUnavailable;
    private int _hostStartFailCount;
    /// <summary>Bind epoch for which a legacy fallback was already armed.</summary>
    private int _legacyFallbackEpoch = int.MinValue;
    /// <summary>True when this epoch's arm was the transient Retry pill, not legacy.</summary>
    private bool _legacyFallbackWasRetryPill;
    private readonly SwipeZoomRestore _zoomRestore = new();
    private SwipeZoomRestore.Snapshot? _pendingZoomRestore;
    private bool _browseSwipeActive;
    private double _browseSwipeDx;
    private double _browseSwipeDy;
    private double _browseSwipeVx;
    private double _browseSwipeVy;
    private bool _afterPinchAwaitingLift;
    /// <summary>Non-zero = that bind epoch's Working decode is in flight.</summary>
    private int _decodeInFlightEpoch;
    private long _armingWatchSinceQpc;
    private int _armingReloadCount;
    private int _loadClaimedRevision = int.MinValue;
    private string? _loadClaimedPath;
    private CancellationTokenSource? _loadCts;
    private Task? _loadTask;
    private SmoothStillLifecycleState _life = SmoothStillLifecycle.Idle;

    private readonly SmoothPreviewView _view = new();
    private readonly SmoothDecodeGate _workingDecodeGate = new();
    private readonly SmoothArmPreviewCache _armPreviewCache = new();
    private readonly object _armPreviewCacheGate = new();
    private readonly SemaphoreSlim _prefetchGate = new(1, 1);
    private CancellationTokenSource? _prefetchCts;
    private int _lastPrefetchIndex = -1;
    private long _decodeStartedQpc;
    private float _zoom { get => _view.Zoom; set => _view.Zoom = value; }
    private float _tx { get => _view.Tx; set => _view.Tx = value; }
    private float _ty { get => _view.Ty; set => _view.Ty = value; }
    private float _targetZoom { get => _view.TargetZoom; set => _view.TargetZoom = value; }
    private float _fitZoom { get => _view.FitZoom; set => _view.FitZoom = value; }
    private bool _panning;
    private bool _pinching;
    private uint? _panPointerId;
    private float _lastPanX;
    private float _lastPanY;
    private bool _transformDirty;
    private bool _panSnapApplied = true;
    private float _panelDevW { get => _view.PanelDevW; set => _view.PanelDevW = value; }
    private float _panelDevH { get => _view.PanelDevH; set => _view.PanelDevH = value; }
    private bool _previewFramePending => _view.PendingFrame;
    private int _exifOrientation = 1;
    private int _storedW = 1;
    private int _storedH = 1;
    private int _previewBmpW;
    private int _previewBmpH;
    private int _probedOrientation = 1;
    private int _probedStorageW;
    private int _probedStorageH;
    private bool _previewViewEstablished => _view.Established;
    private bool _preArmRotated;
    private long _previewShownQpc;
    private long _loadStartedQpc;
    private long _indicatorShownQpc;
    private bool _indicatorShown;
    private bool _indicatorFadingOut;
    private long _indicatorFadeOutQpc;
    private bool _loadingAnnounced;
    private bool _previewFailed;
    private bool _crossfadeActive;
    private long _crossfadeStartQpc;
    private bool _pendingArmReveal;
    private string? _sourcePath;
    private long _lastEaseQpc;

    private readonly SmoothZoomHudFade _hudFade = new();
    private bool _pixelGridArmed;
    private float _lastAnnouncedZoom = float.NaN;
    private float _zoomAtGestureStart = 1f;
    private bool _hudPointerOver;
    private bool _hudFocusWithin;
    private long _lastHudQpc;

    private GalleryViewModel? _gallery;
    private int _bindEpoch;
    private int _histEpoch;
    private CancellationTokenSource? _histCts;
    private bool _debugMode;
    private bool _showDebugToolbar;
    private Windows.UI.ViewManagement.UISettings? _uiSettings;
    private Windows.Foundation.TypedEventHandler<Windows.UI.ViewManagement.UISettings, Windows.UI.ViewManagement.UISettingsAnimationsEnabledChangedEventArgs>? _animationsChangedHandler;
    private bool _animationsEnabled = true;

    /// <summary>Debug / status line for the debug host shell.</summary>
    public event Action<string>? StatusChanged;

    public event Action<string>? TilesChanged;

    /// <summary>
    /// Terminal Smooth failure (decode / tile-pool / GPU / host-start) —
    /// GalleryWindow should fall back to legacy silently when possible (D2 / Gooey).
    /// </summary>
    public event EventHandler? DecodeFailedNeedLegacy;

    /// <summary>Browse / Review swipe commit (same contract as GalleryStillSurface).</summary>
    /// <summary>Toolbar zoom % while the arm preview is interactive. Text, visible.</summary>
    public event Action<string?, bool>? PreviewZoomChromeChanged;

    public event Action<TouchGestures.SwipeAction>? ReviewSwipeCommitted;

    /// <summary>Title-chip cross-fade at pager commit (docs/specs/swipe-nav.md).</summary>
    public event Action? ChipCrossFadeRequested;

    private SwapChainPanel ScpSmooth => HostSmooth.Panel;

    /// <summary>True while a GalleryViewModel is bound (not debug-only).</summary>
    public bool IsGalleryBound => _gallery is not null;

    /// <summary>
    /// Lifecycle phase (Idle / Arming / Armed / Failed) for a future loading
    /// indicator over the arm preview — no indicator UI until Gooey.
    /// </summary>
    public SmoothStillViewportPhase SmoothPhase => _life.ViewportPhase;

    public bool IsSmoothArming => _life.IsArming;

    public bool IsSmoothArmed => _life.IsArmed;

    public bool IsSmoothFailed => _life.IsFailed;

    /// <summary>Show Fit/1:1/Grid debug toolbar (debug host only).</summary>
    public bool ShowDebugToolbar
    {
        get => _showDebugToolbar;
        set
        {
            _showDebugToolbar = value;
            if (BrdSmoothToolbar is not null)
            {
                BrdSmoothToolbar.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            }
        }
    }

    public SmoothStillSurface()
    {
        InitializeComponent();
        Loaded += SmoothStillSurface_Loaded;
        Unloaded += SmoothStillSurface_Unloaded;
        ActualThemeChanged += (_, _) => ApplyHudTheme();
        if (BrdSmoothToolbar is not null)
        {
            BrdSmoothToolbar.Visibility = _showDebugToolbar ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void SmoothStillSurface_Loaded(object sender, RoutedEventArgs e)
    {
        HookSmoothPanel();
        EnsureUiSettings();
        ApplyHudTheme();
        if (BrdSmoothToolbar is not null)
        {
            BrdSmoothToolbar.Visibility = _showDebugToolbar ? Visibility.Visible : Visibility.Collapsed;
        }

        // Unloaded TearDown leaves gallery bound; Bind-before-Loaded defers Start
        // until here (persisted Smooth ON first-open / Unloaded→Loaded).
        ApplyLifecycle(SmoothStillLifecycle.Loaded(_life));
    }

    private void SmoothStillSurface_Unloaded(object sender, RoutedEventArgs e)
    {
        UnhookUiSettings();
        UnhookSmoothPanel();
        SmoothPresenterLog.AppendNote(
            CatalogStore.DataDir(),
            $"smooth_life Unloaded galleryBound={_life.GalleryBound} sessionLive={_life.SessionLive} phase={_life.ViewportPhase} presenter={_presenter is not null}");
        ApplyLifecycle(SmoothStillLifecycle.Unloaded(_life));
    }

    /// <summary>
    /// Apply a pure lifecycle transition; StartSession re-arms presenter + decode.
    /// </summary>
    private void ApplyLifecycle((SmoothStillLifecycleState Next, SmoothStillLifecycleEffect Effect) step)
    {
        _life = step.Next;
        switch (step.Effect)
        {
            case SmoothStillLifecycleEffect.StartSession:
                RestartBoundSessionIfNeeded();
                break;
            case SmoothStillLifecycleEffect.TearDownSession:
                TearDownSession();
                break;
            case SmoothStillLifecycleEffect.None:
                break;
        }
    }

    /// <summary>
    /// Bind / debug start can run after WinUI Loaded; drive PanelLoaded through
    /// the lifecycle SM (may StartSession when gallery is already bound).
    /// </summary>
    private void SyncPanelLoadedFromControl()
    {
        if (IsLoaded && !_life.PanelLoaded)
        {
            ApplyLifecycle(SmoothStillLifecycle.Loaded(_life));
        }
    }

    /// <summary>
    /// StartSession effect only — lifecycle already set SessionLive + Arming.
    /// Starts / restarts presenter + decode (Loaded after Bind-before-Loaded,
    /// Unloaded→Loaded, or Bind while loaded).
    /// </summary>
    private void RestartBoundSessionIfNeeded()
    {
        var dataDir = CatalogStore.DataDir();
        if (_debugMode)
        {
            SmoothPresenterLog.AppendNote(
                dataDir,
                $"smooth_life Restart debug sessionLive={_life.SessionLive} phase={_life.ViewportPhase} presenter={_presenter is not null}");
            EnsureSession();
            var epoch = Interlocked.Increment(ref _bindEpoch);
            var sourceDir = Environment.GetEnvironmentVariable("PALACE_DATA_DIR");
            _ = StartDebugDecodeAsync(epoch, string.IsNullOrWhiteSpace(sourceDir) ? null : sourceDir);
            return;
        }

        if (_gallery is null || !MayHostGalleryStill(_gallery))
        {
            SmoothPresenterLog.AppendNote(
                dataDir,
                $"smooth_life Restart skipped galleryNull={_gallery is null} presenter={_presenter is not null}");
            ApplyLifecycle(SmoothStillLifecycle.Suspend(_life));
            return;
        }

        SmoothPresenterLog.AppendNote(
            dataDir,
            $"smooth_life Restart gallery sessionLive={_life.SessionLive} phase={_life.ViewportPhase} presenter={_presenter is not null} path={_gallery.CurrentPath}");
        _armingReloadCount = 0;
        ClaimLoadIdentity(_gallery.StillRevision, _gallery.CurrentPath);
        EnsureSession();
        // R11/R13: Surface→Bind during LoadCurrentAsync must not begin Working —
        // wait for end-of-block settled StillRevision. Unloaded→Loaded revive
        // already has StillChromeSettled and starts here. If apply throws,
        // settled restores without StillRevision — arm watchdog so defer
        // cannot sit black with no rescue (R13).
        if (!_gallery.StillChromeSettled)
        {
            ApplyLifecycle((
                SmoothStillLifecycle.BeginArming(_life),
                SmoothStillLifecycleEffect.None));
            if (_armingWatchSinceQpc == 0)
            {
                _armingWatchSinceQpc = System.Diagnostics.Stopwatch.GetTimestamp();
            }

            SmoothPresenterLog.AppendNote(
                dataDir,
                $"smooth_decode defer_until_settled rev={_gallery.StillRevision} path={Path.GetFileName(_gallery.CurrentPath)}");
            return;
        }

        var restartEpoch = Interlocked.Increment(ref _bindEpoch);
        // Preview/chrome kickoff happens inside StartGalleryLoadAsync (before prior await).
        _ = StartGalleryLoadAsync(restartEpoch);
    }

    private void ClaimLoadIdentity(int stillRevision, string? path)
    {
        _loadClaimedRevision = stillRevision;
        _loadClaimedPath = path;
    }

    /// <summary>
    /// Bind the current gallery still. Null or non-image clears the stage.
    /// GIF stays on legacy <see cref="GalleryStillSurface"/>.
    /// Same-gallery rebind is a no-op — <see cref="GalleryViewModel.StillRevision"/>
    /// drives paging via <see cref="Gallery_PropertyChanged"/>.
    /// Bind before Loaded defers EnsureSession until Loaded (state machine).
    /// </summary>
    public void Bind(GalleryViewModel? gallery)
    {
        SyncPanelLoadedFromControl();
        if (gallery is null)
        {
            if (_gallery is not null)
            {
                _gallery.PropertyChanged -= Gallery_PropertyChanged;
            }

            _gallery = null;
            _debugMode = false;
            Interlocked.Increment(ref _bindEpoch);
            ApplyLifecycle(SmoothStillLifecycle.BindClear(_life));
            Visibility = Visibility.Collapsed;
            return;
        }

        if (!MayHostGalleryStill(gallery))
        {
            if (_gallery is not null)
            {
                _gallery.PropertyChanged -= Gallery_PropertyChanged;
            }

            _gallery = null;
            Interlocked.Increment(ref _bindEpoch);
            ApplyLifecycle(SmoothStillLifecycle.BindClear(_life));
            Visibility = Visibility.Collapsed;
            return;
        }

        if (ReferenceEquals(_gallery, gallery))
        {
            Visibility = Visibility.Visible;
            // Same gallery after Unloaded TearDown — lifecycle restarts if dead.
            ApplyLifecycle(SmoothStillLifecycle.Bind(_life));
            return;
        }

        if (_gallery is not null)
        {
            _gallery.PropertyChanged -= Gallery_PropertyChanged;
        }

        _gallery = gallery;
        _debugMode = false;
        Interlocked.Increment(ref _bindEpoch);
        Visibility = Visibility.Visible;
        gallery.PropertyChanged += Gallery_PropertyChanged;
        ApplyHudTheme(); // GalleryWindow: force dark Zoom HUD (Isiac 2026-11-30)
        ApplyLifecycle(SmoothStillLifecycle.Bind(_life));
    }

    /// <summary>Debug window: load from <c>PALACE_DATA_DIR</c> (or synthetic strip).</summary>
    public void StartDebugFromDataDir()
    {
        _debugMode = true;
        if (_gallery is not null)
        {
            _gallery.PropertyChanged -= Gallery_PropertyChanged;
            _gallery = null;
        }

        Visibility = Visibility.Visible;
        BrdZoomHud.RequestedTheme = ElementTheme.Default; // follow debug host theme
        SyncArmedStageChrome(); // debug keeps host visible (test pattern OK while loading)
        ApplyHudTheme();
        // Clear any gallery session, sync PanelLoaded, Bind via SM (debug hosts as bound).
        ApplyLifecycle(SmoothStillLifecycle.BindClear(_life));
        SyncPanelLoadedFromControl();
        ApplyLifecycle(SmoothStillLifecycle.Bind(_life));
    }

    public void RefreshHudTheme() => ApplyHudTheme();

    private void Gallery_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(GalleryViewModel.ImageChannelPresentMode))
        {
            _presenter?.SetImageChannelMode(_gallery?.ImageChannelPresentMode ?? ImageChannelMode.Rgb);
            _ = _presenter?.Tick();
            return;
        }

        // StillRevision covers paging; skip CurrentKind (fires with it → double decode).
        if (e.PropertyName is nameof(GalleryViewModel.StillRevision)
            or nameof(GalleryViewModel.CurrentPath)
            or nameof(GalleryViewModel.Surface))
        {
            if (_gallery is null || !MayHostGalleryStill(_gallery))
            {
                Interlocked.Increment(ref _bindEpoch);
                ApplyLifecycle(SmoothStillLifecycle.Suspend(_life));
                Visibility = Visibility.Collapsed;
                return;
            }

            Visibility = Visibility.Visible;
            // Session dead → Bind → StartSession (Restart claims final StillRevision).
            if (!_life.SessionLive)
            {
                ApplyLifecycle(SmoothStillLifecycle.Bind(_life));
                return;
            }

            // Session live: only StillRevision starts a Working load (paging).
            // CurrentPath/Surface fire earlier in LoadCurrentAsync and must not
            // BeginArming — R10 stop-at-source with StillRevision-before-Surface.
            if (e.PropertyName is not nameof(GalleryViewModel.StillRevision))
            {
                return;
            }

            // Restart already claimed this identity on first open — skip dup.
            if (!SmoothStillLoadGate.ShouldStartPropertyChangedLoad(
                    sessionLive: true,
                    stillRevision: _gallery.StillRevision,
                    currentPath: _gallery.CurrentPath,
                    loadClaimedRevision: _loadClaimedRevision,
                    loadClaimedPath: _loadClaimedPath))
            {
                SmoothPresenterLog.AppendNote(
                    CatalogStore.DataDir(),
                    $"smooth_decode skip_dup_open rev={_gallery.StillRevision} path={Path.GetFileName(_gallery.CurrentPath)}");
                return;
            }

            ClaimLoadIdentity(_gallery.StillRevision, _gallery.CurrentPath);
            _armingReloadCount = 0;
            QueueZoomRestoreForCurrent();
            ApplyLifecycle((
                SmoothStillLifecycle.BeginArming(_life),
                SmoothStillLifecycleEffect.None));
            var epoch = Interlocked.Increment(ref _bindEpoch);
            EnsureSession();
            _ = StartGalleryLoadAsync(epoch);
            return;
        }

        if (e.PropertyName is nameof(GalleryViewModel.Scaling)
            or nameof(GalleryViewModel.DisplayScaling))
        {
            ApplyGalleryScaling();
        }
    }

    /// <summary>Gallery toolbar Fit / 1:1 / Fill → Smooth viewport + HUD sync.</summary>
    public void ApplyGalleryScaling()
    {
        if (_gallery is null || _presenter is null)
        {
            return;
        }

        if (!_presenter.IsViewportArmed && !_life.ShowsArmPreview)
        {
            return;
        }

        switch (_gallery.DisplayScaling)
        {
            case ImageScaling.Actual:
                ApplyActualZoom();
                break;
            case ImageScaling.Fill:
                ApplyCoverZoom();
                break;
            default:
                ApplyFitZoom();
                break;
        }

        ApplyPendingZoomRestore();
        SyncZoomHudChrome();
    }

    private void RaiseStatus(string text) => StatusChanged?.Invoke(text);

    private void RaiseTiles(string text) => TilesChanged?.Invoke(text);

    private void ApplyHudTheme()
    {
        // GalleryWindow: always dark HUD (forced-dark stage + Info card). Light
        // rest opacity only when debug host follows Palace light theme.
        var light = _debugMode && ActualTheme == ElementTheme.Light;
        if (!_debugMode)
        {
            BrdZoomHud.RequestedTheme = ElementTheme.Dark;
        }

        _hudFade.SetTheme(isLightTheme: light);
        if (_hudFade.IsResting)
        {
            BrdZoomHud.Opacity = SmoothZoomHud.RestOpacity(light);
        }
    }

    private bool _panelHooked;

    private void HookSmoothPanel()
    {
        if (_panelHooked)
        {
            return;
        }

        _panelHooked = true;
        var panel = ScpSmooth;
        panel.CompositionScaleChanged += ScpSmooth_CompositionScaleChanged;
        panel.SizeChanged += ScpSmooth_SizeChanged;
        panel.PointerWheelChanged += ScpSmooth_PointerWheelChanged;
        panel.PointerPressed += ScpSmooth_PointerPressed;
        panel.PointerMoved += ScpSmooth_PointerMoved;
        panel.PointerReleased += ScpSmooth_PointerReleased;
        panel.PointerCanceled += ScpSmooth_PointerReleased;
        panel.PointerCaptureLost += ScpSmooth_PointerReleased;
        panel.ManipulationStarted += ScpSmooth_ManipulationStarted;
        panel.ManipulationDelta += ScpSmooth_ManipulationDelta;
        panel.ManipulationCompleted += ScpSmooth_ManipulationCompleted;
        panel.ManipulationInertiaStarting += ScpSmooth_ManipulationInertiaStarting;
        panel.DoubleTapped += ScpSmooth_DoubleTapped;
        panel.IsDoubleTapEnabled = true;
    }

    private void EnsureSession()
    {
        // SessionLive is lifecycle ownership; presenter null means hardware not up yet.
        if (_presenter is not null)
        {
            return;
        }

        SmoothSourceAppLoad.Register();
        var dataDir = CatalogStore.DataDir();
        _workingDecode = new SmoothWorkingDecode();
        _presenter = new SmoothDiligentPresenter(HostSmooth, dataDir);
        _presenter.SetImageChannelMode(_gallery?.ImageChannelPresentMode ?? ImageChannelMode.Rgb);
        TryStartWhenPanelSized();

        _timer = DispatcherQueue.CreateTimer();
        _timer.Interval = TimeSpan.FromMilliseconds(16);
        _timer.Tick += (_, _) =>
        {
            if (_presenter is null)
            {
                return;
            }

            if (!_hostStarted)
            {
                TryStartWhenPanelSized();
                // Fallback may have torn the session down (deferred, but also
                // guard if TearDown raced); never NRE on Status.
                if (_presenter is null)
                {
                    return;
                }

                RaiseStatus(_presenter.Status);
                return;
            }

            TryRetryTilePoolPrep();
            if (_presenter is null)
            {
                return;
            }

            TickArmingWatchdog();
            if (_presenter is null)
            {
                return;
            }

            TickTransformEase();
            TickZoomHud();
            TickLoadingChrome();
            SyncArmPreviewTransform();
            TickArmPreviewCrossfade();

            if (_gpuUnavailable)
            {
                RaiseStatus(SmoothDeviceLostRecreatePolicy.ExhaustedMessage);
                // Per-epoch arm dedups; re-raise after a dropped fallback on page.
                RaiseNeedLegacyFallback(CatalogStore.DataDir(), SmoothArmPreview.LoadFailureReason.GpuUnavailable);
                return;
            }

            if (_presenter.Lifecycle.NeedsRecreate)
            {
                HandleNeedsRecreate();
                if (_presenter is null)
                {
                    return;
                }
            }
            else if (_debugMode || _presenter.IsViewportArmed)
            {
                if (_transformDirty)
                {
                    _presenter.SetViewportTransform(_zoom, _tx, _ty);
                    _transformDirty = false;
                }

                _ = _presenter.Tick();
            }
            // Gallery unarmed: skip RenderFrame (native draws HDR test pattern).

            RaiseStatus(_presenter.Status);
            if (_poolPrep.PoolReady && _tiles is not null && !_gpuUnavailable)
            {
                RaiseTiles(TilesStatusLine() + " · " + _presenter.TileStatus);
            }
        };
        _timer.Start();
    }

    private void LogDecodeExit(string reason, int epoch, string? detail = null)
    {
        var cur = Volatile.Read(ref _bindEpoch);
        var msg = $"smooth_decode exit reason={reason} epoch={epoch} currentEpoch={cur}";
        if (!string.IsNullOrEmpty(detail))
        {
            msg += " " + detail;
        }

        SmoothPresenterLog.AppendNote(CatalogStore.DataDir(), msg);
    }

    /// <summary>
    /// Starts a gallery Working load under a per-load CTS. Cancels the prior
    /// load task (incl. size probe) without a shared bool in-flight flag.
    /// </summary>
    private Task StartGalleryLoadAsync(int epoch)
    {
        var cts = new CancellationTokenSource();
        var prevCts = _loadCts;
        var prevTask = _loadTask;
        _loadCts = cts;
        // Cancel prior Working immediately, then seed the new arm preview before
        // awaiting the prior load (M3 — do not wait on stale_after_decode).
        prevCts?.Cancel();
        BeginArmPreviewForCurrentStill();
        var task = SmoothStillGalleryLoad.StartAsync(
            prevCts,
            prevTask,
            CancelBuildOnlyAsync,
            async loadToken =>
            {
                try
                {
                    await LoadGalleryPathCoreAsync(epoch, loadToken).ConfigureAwait(true);
                }
                finally
                {
                    ClearDecodeInFlight(epoch);
                }
            },
            cts);
        _loadTask = task;
        return task;
    }

    /// <summary>
    /// Clear prior preview chrome, reset per-load dims, and queue the new still's
    /// reduced Fit preview immediately (does not wait on Working cancel).
    /// </summary>
    private void BeginArmPreviewForCurrentStill()
    {
        ClearArmPreview();
        ResetLoadingChrome();
        _loadStartedQpc = System.Diagnostics.Stopwatch.GetTimestamp();
        _storedW = 1;
        _storedH = 1;
        _exifOrientation = 1;
        _probedOrientation = 1;
        _probedStorageW = 0;
        _probedStorageH = 0;
        _preArmRotated = false;
        UnarmViewport();
        _working = null;
        QueueArmPreviewAndAnalysis();
        PrefetchNeighborThumbs();
    }

    private void SetDecodeInFlight(int epoch)
    {
        _decodeStartedQpc = System.Diagnostics.Stopwatch.GetTimestamp();
        Interlocked.Exchange(ref _decodeInFlightEpoch, epoch);
    }

    private void ClearDecodeInFlight(int epoch) =>
        Interlocked.CompareExchange(ref _decodeInFlightEpoch, 0, epoch);

    private bool IsDecodeInFlightForCurrent()
    {
        var inflight = Volatile.Read(ref _decodeInFlightEpoch);
        return inflight != 0 && inflight == Volatile.Read(ref _bindEpoch);
    }

    private void LogDecodeStage(string stage, int epoch, long startQpc)
    {
        var ms = (System.Diagnostics.Stopwatch.GetTimestamp() - startQpc) * 1000.0
            / System.Diagnostics.Stopwatch.Frequency;
        SmoothPresenterLog.AppendNote(
            CatalogStore.DataDir(),
            $"smooth_decode stage={stage} ms={ms.ToString("F1", CultureInfo.InvariantCulture)} epoch={epoch}");
    }

    private async Task LoadGalleryPathCoreAsync(int epoch, CancellationToken loadToken)
    {
        var dataDir = CatalogStore.DataDir();
        if (_workingDecode is null || _gallery?.CurrentPath is null)
        {
            LogDecodeExit(
                "no_decode_or_path",
                epoch,
                $"workingDecode={_workingDecode is not null} pathNull={_gallery?.CurrentPath is null}");
            return;
        }

        if (epoch != _bindEpoch || _gallery is null || loadToken.IsCancellationRequested)
        {
            LogDecodeExit(
                "stale_after_cancel",
                epoch,
                $"galleryNull={_gallery is null} canceled={loadToken.IsCancellationRequested}");
            return;
        }

        ApplyLifecycle((
            SmoothStillLifecycle.BeginArming(_life),
            SmoothStillLifecycleEffect.None));
        // Preview already queued in StartGalleryLoadAsync (BeginArmPreviewForCurrentStill).
        // Do not ClearArmPreview / QueueArmPreview here — that would cancel the new hist.
        UnarmViewport();
        _tiles = null;
        _poolPrep = SmoothTilePoolPrepMachine.Reset;
        _armingWatchSinceQpc = System.Diagnostics.Stopwatch.GetTimestamp();

        RaiseTiles("decoding Working…");
        _sourcePath = _gallery.CurrentPath;
        if (_sourcePath is null)
        {
            LogDecodeExit("path_null_after_arming", epoch);
            MarkDecodeFailed(dataDir, SmoothArmPreview.ReasonForDecodeFailure("path_null"));
            return;
        }

        SmoothPresenterLog.AppendNote(
            dataDir,
            $"smooth_decode begin path={Path.GetFileName(_sourcePath)} epoch={epoch} currentEpoch={_bindEpoch}");
        SetDecodeInFlight(epoch);
        try
        {
            var (decoded, fatal) = await DecodeFileSourceAsync(
                _sourcePath, epoch, loadToken).ConfigureAwait(true);
            if (epoch != _bindEpoch || loadToken.IsCancellationRequested || fatal)
            {
                decoded?.ReleaseRetainedBuffers();
                LogDecodeExit(
                    fatal ? "decode_fatal" : "stale_after_decode",
                    epoch,
                    $"fatal={fatal} decodedNull={decoded is null} canceled={loadToken.IsCancellationRequested}");
                if (fatal && epoch == _bindEpoch && !loadToken.IsCancellationRequested)
                {
                    MarkDecodeFailed(dataDir, SmoothArmPreview.ReasonForDecodeFailure("decode_fatal"));
                }

                return;
            }

            if (decoded is null)
            {
                RaiseTiles("Working decode failed: " + Path.GetFileName(_sourcePath));
                SmoothPresenterLog.AppendNote(
                    dataDir,
                    "smooth_pool decode_done failed path=" + Path.GetFileName(_sourcePath));
                LogDecodeExit("decode_null", epoch);
                MarkDecodeFailed(dataDir, SmoothArmPreview.ReasonForDecodeFailure("decode_null"));
                return;
            }

            SmoothPresenterLog.AppendNote(
                dataDir,
                $"smooth_pool decode_done {decoded.Width}x{decoded.Height} path={Path.GetFileName(_sourcePath)}");
            var applyQpc = System.Diagnostics.Stopwatch.GetTimestamp();
            await ApplyWorkingResultAsync(decoded).ConfigureAwait(true);
            LogDecodeStage("apply_working", epoch, applyQpc);
            _armingWatchSinceQpc = 0;
            _armingReloadCount = 0;
        }
        catch (OperationCanceledException)
        {
            // TearDown / newer load bumps bind epoch before cancel — stale exit.
            // Watchdog covers true stalls; no current-epoch retry path.
            LogDecodeExit("canceled", epoch);
        }
        catch (Exception ex)
        {
            RaiseTiles("Working decode error: " + ex.Message);
            LogDecodeExit("exception", epoch, ex.GetType().Name + ":" + ex.Message);
            if (epoch == _bindEpoch)
            {
                MarkDecodeFailed(dataDir, SmoothArmPreview.ReasonForDecodeFailure("exception"));
            }
        }
        finally
        {
            ClearDecodeInFlight(epoch);
        }
    }

    private async Task StartDebugDecodeAsync(int epoch, string? sourceDir)
    {
        await CancelPriorLoadAndBuildAsync().ConfigureAwait(true);
        UnarmViewport();
        _tiles = null;
        _poolPrep = SmoothTilePoolPrepMachine.Reset;
        _working = null;
        _armingWatchSinceQpc = System.Diagnostics.Stopwatch.GetTimestamp();
        RaiseTiles("decoding Working…");
        SetDecodeInFlight(epoch);
        var cts = new CancellationTokenSource();
        _loadCts?.Cancel();
        _loadCts?.Dispose();
        _loadCts = cts;
        try
        {
            SmoothWorkingDecodeResult? result = null;
            _exifOrientation = 1;
            _sourcePath = sourceDir is null ? null : FindSmoothSource(sourceDir);
            if (_sourcePath is not null)
            {
                var (decoded, fatal) = await DecodeFileSourceAsync(
                    _sourcePath, epoch, cts.Token).ConfigureAwait(true);
                if (epoch != _bindEpoch || fatal)
                {
                    LogDecodeExit(
                        fatal ? "debug_decode_fatal" : "debug_stale_after_decode",
                        epoch);
                    return;
                }

                result = decoded;
            }

            if (result is null && epoch == _bindEpoch)
            {
                const int w = 10000;
                const int h = 7000;
                result = await _workingDecode!.DecodeStripToRgba16FAsync(
                    w,
                    h,
                    (x, y) =>
                    {
                        var u = x / (float)Math.Max(1, w - 1);
                        var v = y / (float)Math.Max(1, h - 1);
                        var cell = ((x / 64) + (y / 64)) & 1;
                        var baseC = cell == 0 ? 0.2f : 0.55f;
                        return (baseC + 0.3f * u, baseC * 0.8f + 0.2f * v, 0.25f + 0.4f * (1f - u) * v, 1f);
                    },
                    cts.Token).ConfigureAwait(true);
            }

            if (epoch != _bindEpoch || result is null)
            {
                if (result is null)
                {
                    RaiseTiles("Working decode failed");
                    LogDecodeExit("debug_decode_null", epoch);
                }
                else
                {
                    LogDecodeExit("debug_stale_before_apply", epoch);
                }

                return;
            }

            var applyQpc = System.Diagnostics.Stopwatch.GetTimestamp();
            await ApplyWorkingResultAsync(result).ConfigureAwait(true);
            LogDecodeStage("apply_working", epoch, applyQpc);
            _armingWatchSinceQpc = 0;
            _armingReloadCount = 0;
        }
        catch (OperationCanceledException)
        {
            LogDecodeExit("debug_canceled", epoch);
        }
        catch (Exception ex)
        {
            RaiseTiles("Working decode error: " + ex.Message);
            LogDecodeExit("debug_exception", epoch, ex.GetType().Name);
        }
        finally
        {
            ClearDecodeInFlight(epoch);
        }
    }

    private static string? FindSmoothSource(string dataDir)
    {
        if (!Directory.Exists(dataDir))
        {
            return null;
        }

        foreach (var ext in new[] { "*.png", "*.jpg", "*.jpeg", "*.jxl", "*.avif", "*.exr", "*.hdr", "*.bmp", "*.tif" })
        {
            foreach (var path in Directory.EnumerateFiles(dataDir, ext))
            {
                if (SmoothTileDecodeGate.MayDecodePath(path))
                {
                    return path;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Cancel pyramid build only. Working decode is owned by the per-load CTS —
    /// do not call <c>_workingDecode.Cancel()</c> here (stale would kill current).
    /// </summary>
    private Task CancelBuildOnlyAsync()
    {
        var buildTask = _buildTask;
        return SmoothStillGalleryLoad.CancelBuildOnlyAsync(
            cancelBuildCts: () => _buildCts?.Cancel(),
            awaitBuildTask: buildTask is null || buildTask.IsCompleted
                ? null
                : async () => await buildTask.ConfigureAwait(true),
            onBuildCleared: () =>
            {
                _buildTask = null;
                if (_presenter is not null)
                {
                    _presenter.PyramidBuildRunning = false;
                }
            });
    }

    /// <summary>Tear-down / debug restart: cancel load (incl. size probe) + build + decoder.</summary>
    private async Task CancelPriorLoadAndBuildAsync()
    {
        _loadCts?.Cancel();
        var load = _loadTask;
        if (load is not null && !load.IsCompleted)
        {
            try
            {
                await load.ConfigureAwait(true);
            }
            catch
            {
                // cancelled / faulted
            }
        }

        _loadTask = null;
        await CancelBuildOnlyAsync().ConfigureAwait(true);
        _workingDecode?.Cancel();
    }

    private void UnarmViewport()
    {
        _presenter?.DisarmViewport();
        SyncArmedStageChrome();
    }

    /// <summary>
    /// Gallery: opacity-0 swap-chain + hide Zoom HUD until V2 is armed; low-res
    /// ImgArmPreview shows under the host while arming. Host stays Visible so
    /// the panel can size. Debug window keeps host opaque.
    /// </summary>
    private void SyncArmedStageChrome()
    {
        var chrome = SmoothArmPreview.ResolveStageChrome(
            _debugMode,
            viewportArmed: _presenter?.IsViewportArmed == true,
            pendingArmReveal: _pendingArmReveal,
            crossfadeActive: _crossfadeActive,
            previewFailed: _previewFailed,
            hasPreviewSource: ImgArmPreview?.Source is not null,
            showsArmPreview: _life.ShowsArmPreview,
            previewReady: _view.ShouldShowPreview);

        // Crossfade owns HostSmooth.Opacity (TickArmPreviewCrossfade) — do not snap it.
        if (!_crossfadeActive)
        {
            HostSmooth.Opacity = chrome.HostOpacity;
        }

        BrdZoomHud.Visibility = chrome.ShowHud ? Visibility.Visible : Visibility.Collapsed;
        SetArmPreviewVisible(chrome.ShowPreview);
        if (CnvArmPreviewHost is not null)
        {
            Canvas.SetZIndex(
                CnvArmPreviewHost,
                SmoothArmPreview.PreviewDrawsAboveHost(chrome.ShowPreview, _crossfadeActive) ? 1 : 0);
        }

        SyncArmPreviewTransform();
        PublishPreviewZoomChrome();

        if (!chrome.ShowHud)
        {
            TxtZoomHudPercent.Text = "—";
            BtnZoomHudFit.IsChecked = false;
            BtnZoomHudActual.IsChecked = false;
        }
    }

    private void SetArmPreviewVisible(bool visible)
    {
        if (ImgArmPreview is null)
        {
            return;
        }

        ImgArmPreview.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ClearArmPreview()
    {
        if (ImgArmPreview is null)
        {
            return;
        }

        ImgArmPreview.Source = null;
        ImgArmPreview.Visibility = Visibility.Collapsed;
        ImgArmPreview.Opacity = 1;
        _previewBmpW = 0;
        _previewBmpH = 0;
        _view.Reset();
    }

    private void TearDownSession()
    {
        // Bump bind epoch first so in-flight cancel is stale (not current-epoch retry).
        Interlocked.Increment(ref _bindEpoch);
        _loadCts?.Cancel();
        _loadCts?.Dispose();
        _loadCts = null;
        _loadTask = null;
        _buildCts?.Cancel();
        _workingDecode?.Cancel();
        _buildTask = null;
        _histCts?.Cancel();
        _histCts = null;
        _prefetchCts?.Cancel();
        _prefetchCts = null;
        Interlocked.Increment(ref _histEpoch);
        _gallery?.ClearHistogram();
        ClearArmPreview();
        ResetLoadingChrome();
        _timer?.Stop();
        _timer = null;
        _presenter?.Dispose();
        _presenter = null;
        _tiles = null;
        _working = null;
        _workingDecode = null;
        _hostStarted = false;
        _poolPrep = SmoothTilePoolPrepMachine.Reset;
        Interlocked.Exchange(ref _decodeInFlightEpoch, 0);
        _armingWatchSinceQpc = 0;
        _armingReloadCount = 0;
        _loadClaimedRevision = int.MinValue;
        _loadClaimedPath = null;
        _gpuUnavailable = false;
        _hostStartFailCount = 0;
        _legacyFallbackEpoch = int.MinValue;
        _legacyFallbackWasRetryPill = false;
        _browseSwipeActive = false;
        _afterPinchAwaitingLift = false;
        _pendingZoomRestore = null;
        _deviceLostRetryCount = 0;
        ClearGestureStateAfterDeviceLost();
        SyncArmedStageChrome();
    }

    /// <summary>
    /// One reduced Fit Scrgb decode for arm preview + Info hist (never Working
    /// floats). Cancelled on paging via <see cref="_histCts"/> / hist epoch.
    /// </summary>
    private void QueueArmPreviewAndAnalysis()
    {
        var gallery = _gallery;
        if (gallery is null)
        {
            return;
        }

        var item = gallery.Current;
        var path = gallery.CurrentPath;
        var original = item is not null
            && path is not null
            && string.Equals(path, item.Path, StringComparison.OrdinalIgnoreCase);
        var onlineOnly = item is null
            || GalleryMedia.IsLiveOnlineOnly(
                item.IsOnlineOnly,
                CloudFile.IsOnlineOnly(item.Path),
                AssetItemMapper.IsApiOnly(item),
                GalleryMedia.CanShowPreview(item.Path));
        var buildHist = GalleryHistogram.ShouldBuild(
            gallery.IsImage,
            onlineOnly,
            item is not null && AssetItemMapper.IsApiOnly(item),
            item?.IsOrphan ?? true,
            original);

        if (path is null || !CloudFile.Exists(path) || CloudFile.IsOnlineOnly(path))
        {
            Interlocked.Increment(ref _histEpoch);
            _histCts?.Cancel();
            gallery.ClearHistogram();
            return;
        }

        if (!buildHist)
        {
            gallery.ClearHistogram();
        }

        var epoch = Interlocked.Increment(ref _histEpoch);
        var probe = gallery.CurrentProbe;
        var hdr = probe.CanPresentHdr;
        var filePath = path;
        var analysisProbe = hdr ? probe : GalleryHistogram.SdrDecodeProbe(probe);
        // Reduced-size Fit into the panel (legacy QueueFileHistogram) — never full ≥64MP.
        var (dipW, dipH, sx, sy) = PanelMetrics();
        if (dipW < 2 || dipH < 2)
        {
            dipW = ActualWidth > 1 ? ActualWidth : 1920;
            dipH = ActualHeight > 1 ? ActualHeight : 1080;
        }

        var viewPxW = Math.Max(1, (int)Math.Round(dipW * sx));
        var viewPxH = Math.Max(1, (int)Math.Round(dipH * sy));
        _histCts?.Cancel();
        _histCts = new CancellationTokenSource();
        var token = _histCts.Token;
        QueueCachedArmPreviewThumb(gallery, item, filePath, epoch, token);
        _ = Task.Run(async () =>
        {
            float[]? scrgb = null;
            var fw = 0;
            var fh = 0;
            HdrAnalysisResult bins = HdrAnalysisResult.Empty;
            byte[]? bgra = null;
            try
            {
                var loaded = await HdrWicDecode.TryLoadAsync(
                    filePath,
                    analysisProbe,
                    viewportPixelWidth: viewPxW,
                    viewportPixelHeight: viewPxH,
                    scaling: ImageScaling.Fit,
                    token,
                    buildWorking: false).ConfigureAwait(false);
                var frame = loaded.Frame;
                if (frame is not null)
                {
                    scrgb = frame.ScrgbRgba;
                    fw = frame.Width;
                    fh = frame.Height;
                    bins = GalleryHistogramDecode.AnalyzeScrgb(scrgb, fw, fh, analysisProbe);
                    // Absolute scRGB (1.0 = 80 nits) — matches armed present path;
                    // ToneMap.ScrgbToBgra8 alone reads too bright vs Smooth (R8 09/10).
                    var mapped = ImagingThumbToneMap.FromScrgb(
                        scrgb,
                        fw,
                        fh,
                        maxSide: Math.Max(fw, fh),
                        metadataPeakNits: null,
                        token,
                        absoluteScrgb: true);
                    bgra = mapped.Bgra;
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch
            {
                bins = HdrAnalysisResult.Empty;
                bgra = null;
            }

            _ = DispatcherQueue.TryEnqueue(() =>
            {
                if (epoch != Volatile.Read(ref _histEpoch) || !ReferenceEquals(_gallery, gallery))
                {
                    return;
                }

                if (buildHist)
                {
                    gallery.SetAnalysis(bins);
                }

                if (bgra is null || fw <= 0 || fh <= 0 || !_life.ShowsArmPreview)
                {
                    return;
                }

                ApplyArmPreviewBitmap(bgra, fw, fh, upgrade: ImgArmPreview.Source is not null);
            });
        }, token);
    }

    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, long> _fallbackSourceLength =
        new(StringComparer.OrdinalIgnoreCase);
    private const int FallbackSourceLengthCap = 64;
    private List<int> _prefetchNavigable = [];

    private bool FallbackIsFresh(string sourcePath, string thumbPath)
    {
        long recorded;
        try
        {
            var hasRecorded = _fallbackSourceLength.TryGetValue(sourcePath, out var known);
            long? cachedLength = null;
            if (!hasRecorded)
            {
                lock (_armPreviewCacheGate)
                {
                    if (_armPreviewCache.TryGetStoredLength(sourcePath, out var stored))
                    {
                        cachedLength = stored;
                    }
                }
            }

            var currentLength = hasRecorded ? known : new FileInfo(sourcePath).Length;
            recorded = SmoothArmPreview.RecordedLengthForFreshness(
                hasRecorded, known, currentLength, cachedLength);
        }
        catch
        {
            return false;
        }

        return SmoothArmPreview.FallbackThumbIsCurrent(sourcePath, thumbPath, recorded);
    }

    private void RememberSourceLength(string sourcePath, long length)
    {
        _ = Task.Run(() =>
        {
            try
            {
                _fallbackSourceLength[sourcePath] = length;
                if (_fallbackSourceLength.Count <= FallbackSourceLengthCap)
                {
                    return;
                }

                foreach (var key in _fallbackSourceLength.Keys)
                {
                    if (_fallbackSourceLength.Count <= FallbackSourceLengthCap)
                    {
                        break;
                    }

                    if (!string.Equals(key, sourcePath, StringComparison.OrdinalIgnoreCase))
                    {
                        _fallbackSourceLength.TryRemove(key, out _);
                    }
                }
            }
            catch
            {
            }
        });
    }

    private bool TryShowCachedArmPreview(
        string filePath,
        GalleryViewModel gallery,
        AssetItem? item,
        int epoch,
        CancellationToken token)
    {
        lock (_armPreviewCacheGate)
        {
            if (!_armPreviewCache.Contains(filePath))
            {
                return false;
            }
        }

        _ = Task.Run(() =>
        {
            var stamp = SmoothArmPreviewCache.ReadStamp(filePath);
            _ = DispatcherQueue.TryEnqueue(() =>
            {
                if (epoch != Volatile.Read(ref _histEpoch) || !ReferenceEquals(_gallery, gallery))
                {
                    return;
                }

                if (stamp is null)
                {
                    lock (_armPreviewCacheGate)
                    {
                        _armPreviewCache.Remove(filePath);
                    }

                    QueueCachedArmPreviewThumb(gallery, item, filePath, epoch, token);
                    return;
                }

                SmoothArmPreviewCache.Entry? cached = null;
                SmoothArmPreviewCache.Probe probe;
                var serve = false;
                lock (_armPreviewCacheGate)
                {
                    serve = _armPreviewCache.ContainsValid(filePath, stamp.Value);
                    if (serve)
                    {
                        probe = _armPreviewCache.ProbeForShow(filePath, stamp.Value);
                        serve = probe.Hit && _armPreviewCache.TryGet(filePath, stamp.Value, out cached);
                    }
                    else
                    {
                        probe = default;
                    }

                    if (!serve)
                    {
                        probe = default;
                        _armPreviewCache.Remove(filePath);
                    }
                }

                if (!serve || cached is null)
                {
                    QueueCachedArmPreviewThumb(gallery, item, filePath, epoch, token);
                    return;
                }

                if (!_life.ShowsArmPreview || ImgArmPreview?.Source is not null)
                {
                    return;
                }

                _probedOrientation = probe.Orientation;
                _probedStorageW = probe.StorageW;
                _probedStorageH = probe.StorageH;
                RememberSourceLength(filePath, stamp.Value.Length);
                ApplyArmPreviewBitmap(cached.Bgra, cached.Width, cached.Height, upgrade: false);
            });
        });
        return true;
    }

    private void RememberArmPreview(
        string filePath,
        byte[] bgra,
        int width,
        int height,
        int orientation,
        int storageW,
        int storageH,
        int index,
        SmoothArmPreviewCache.Stamp stamp)
    {
        lock (_armPreviewCacheGate)
        {
            _armPreviewCache.Store(
                filePath, bgra, width, height, orientation, storageW, storageH, index, stamp);

            var current = _gallery?.CurrentIndex ?? index;
            foreach (var key in SmoothArmPreviewPrefetch.Evict(
                         _armPreviewCache.Snapshot(),
                         current,
                         SmoothArmPreviewPrefetch.MaxCount,
                         SmoothArmPreviewPrefetch.MaxBytes,
                         navigableIndices: _prefetchNavigable))
            {
                _armPreviewCache.Remove(key);
            }
        }
    }

    private void PrefetchNeighborThumbs()
    {
        var gallery = _gallery;
        if (gallery is null)
        {
            return;
        }

        var current = gallery.CurrentIndex;
        var direction = _lastPrefetchIndex < 0 || current >= _lastPrefetchIndex ? 1 : -1;
        _lastPrefetchIndex = current;
        _prefetchCts?.Cancel();
        _prefetchCts = new CancellationTokenSource();
        var token = _prefetchCts.Token;
        var count = gallery.ItemCount;
        bool Navigable(int i)
        {
            var candidate = gallery.ItemAt(i);
            return candidate is not null && !candidate.IsFolderHeader && !candidate.IsOrphan;
        }

        var indices = SmoothArmPreviewPrefetch.Indices(current, count, direction, Navigable);
        var snapshot = new List<(AssetItem Item, string Path, int Index)>();
        // Step out from the current item instead of scanning the whole gallery.
        // Radius 4 covers the eviction window, and a farther navigable entry
        // still measures outside that window.
        var navigable = SmoothArmPreviewPrefetch.Neighborhood(
            current, count, Navigable, SmoothArmPreviewPrefetch.Radius + 1);

        foreach (var index in indices)
        {
            var item = gallery.ItemAt(index);
            var path = item?.Path;
            if (item is null || string.IsNullOrEmpty(path))
            {
                continue;
            }

            snapshot.Add((item, path, index));
        }

        _prefetchNavigable = navigable;

        _ = Task.Run(async () =>
        {
            foreach (var target in snapshot)
            {
                if (token.IsCancellationRequested)
                {
                    return;
                }

                var stamp = SmoothArmPreviewCache.ReadStamp(target.Path);
                lock (_armPreviewCacheGate)
                {
                    if (stamp is { } live && _armPreviewCache.ContainsValid(target.Path, live))
                    {
                        continue;
                    }
                }

                try
                {
                    await _prefetchGate.WaitAsync(token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }

                try
                {
                    await PrefetchOneThumbAsync(target.Item, target.Path, target.Index, token).ConfigureAwait(false);
                }
                finally
                {
                    _prefetchGate.Release();
                }
            }
        }, token);
    }

    private async Task PrefetchOneThumbAsync(
        AssetItem item,
        string filePath,
        int index,
        CancellationToken token)
    {
        string? largePath = null;
        var largeExists = false;
        var orientation = 1;
        var storageW = 0;
        var storageH = 0;
        try
        {
            if (AppServices.Thumbnails is { } thumbs)
            {
                largePath = thumbs.ExistingLargePreviewForPath(filePath);
                largeExists = largePath is not null;
            }
        }
        catch
        {
            largePath = null;
            largeExists = false;
        }

        try
        {
            orientation = ExifOrientation.TryRead(filePath);
            if (ImageDimensions.TryRead(filePath) is { } storage)
            {
                storageW = storage.Width;
                storageH = storage.Height;
            }
        }
        catch
        {
            orientation = 1;
        }

        var thumbPath = item.ThumbPath;
        var thumbExists = !string.IsNullOrEmpty(thumbPath)
            && File.Exists(thumbPath)
            && !SmoothArmPreview.SkipMosaicThumbForOrientation(orientation);
        var chosen = SmoothArmPreview.SelectPrefetchThumbPath(
            filePath, largePath, largeExists, thumbPath, thumbExists, orientation);
        if (chosen is not null
            && !string.Equals(chosen, filePath, StringComparison.OrdinalIgnoreCase)
            && !FallbackIsFresh(filePath, chosen))
        {
            chosen = SmoothArmPreview.SkipMosaicThumbForOrientation(orientation) ? filePath : null;
        }

        if (chosen is null)
        {
            return;
        }

        var stamp = SmoothArmPreviewCache.ReadStamp(filePath);
        if (stamp is null)
        {
            return;
        }

        var lengthBeforeDecode = stamp.Value.Length;
        try
        {
            var decoded = await DecodeThumbCappedAsync(
                chosen,
                SmoothArmPreview.ArmPreviewDecodeMaxSide,
                token).ConfigureAwait(false);
            if (decoded is null)
            {
                return;
            }

            var (bgra, w, h) = decoded.Value;
            RememberArmPreview(filePath, bgra, w, h, orientation, storageW, storageH, index, stamp.Value);
            RememberSourceLength(filePath, lengthBeforeDecode);
        }
        catch (OperationCanceledException)
        {
        }
        catch
        {
        }
    }

    private void QueueCachedArmPreviewThumb(
        GalleryViewModel gallery,
        AssetItem? item,
        string filePath,
        int epoch,
        CancellationToken token)
    {
        var thumbPath = item?.ThumbPath;
        if (TryShowCachedArmPreview(filePath, gallery, item, epoch, token))
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            string? largePath = null;
            var largeExists = false;
            var orientation = 1;
            var storageW = 0;
            var storageH = 0;
            try
            {
                if (AppServices.Thumbnails is { } thumbs)
                {
                    largePath = thumbs.ExistingLargePreviewForPath(filePath);
                    largeExists = largePath is not null;
                }
            }
            catch
            {
                largePath = null;
                largeExists = false;
            }

            try
            {
                orientation = ExifOrientation.TryRead(filePath);
                if (ImageDimensions.TryRead(filePath) is { } storage)
                {
                    storageW = storage.Width;
                    storageH = storage.Height;
                }
            }
            catch
            {
                orientation = 1;
            }

            var thumbExists = !string.IsNullOrEmpty(thumbPath)
                && File.Exists(thumbPath)
                && !SmoothArmPreview.SkipMosaicThumbForOrientation(orientation);
            var chosen = SmoothArmPreview.SelectPrefetchThumbPath(
                filePath, largePath, largeExists, thumbPath, thumbExists, orientation);
            if (chosen is not null
                && !string.Equals(chosen, filePath, StringComparison.OrdinalIgnoreCase)
                && !FallbackIsFresh(filePath, chosen))
            {
                chosen = SmoothArmPreview.SkipMosaicThumbForOrientation(orientation) ? filePath : null;
            }

            if (chosen is null)
            {
                return;
            }

            var stamp = SmoothArmPreviewCache.ReadStamp(filePath);
            if (stamp is null)
            {
                return;
            }

            var lengthBeforeDecode = stamp.Value.Length;
            try
            {
                var decoded = await DecodeThumbCappedAsync(
                    chosen,
                    SmoothArmPreview.ArmPreviewDecodeMaxSide,
                    token).ConfigureAwait(false);
                if (decoded is null)
                {
                    return;
                }

                var (bgra, w, h) = decoded.Value;
                _ = DispatcherQueue.TryEnqueue(() =>
                {
                    if (epoch != Volatile.Read(ref _histEpoch) || !ReferenceEquals(_gallery, gallery))
                    {
                        return;
                    }

                    if (!_life.ShowsArmPreview || ImgArmPreview.Source is not null)
                    {
                        return;
                    }

                    RememberArmPreview(
                        filePath,
                        bgra,
                        w,
                        h,
                        orientation,
                        storageW,
                        storageH,
                        gallery.CurrentIndex,
                        stamp.Value);
                    RememberSourceLength(filePath, lengthBeforeDecode);
                    _probedOrientation = orientation;
                    _probedStorageW = storageW;
                    _probedStorageH = storageH;
                    ApplyArmPreviewBitmap(bgra, w, h, upgrade: false);
                });
            }
            catch (OperationCanceledException)
            {
            }
            catch
            {
            }
        }, token);
    }

    private void ApplyArmPreviewBitmap(byte[] bgra, int fw, int fh, bool upgrade)
    {
        try
        {
            var bmp = new WriteableBitmap(fw, fh);
            using (var stream = bmp.PixelBuffer.AsStream())
            {
                stream.Write(bgra, 0, Math.Min(bgra.Length, fw * fh * 4));
            }

            bmp.Invalidate();
            ImgArmPreview.Source = bmp;
            ImgArmPreview.Stretch = Stretch.Fill;
            ImgArmPreview.Width = fw;
            ImgArmPreview.Height = fh;
            _previewBmpW = fw;
            _previewBmpH = fh;
            if (_previewShownQpc == 0)
            {
                _previewShownQpc = System.Diagnostics.Stopwatch.GetTimestamp();
            }

            _previewFailed = false;
            var userMoved = _panning || _pinching
                || (_previewViewEstablished && !SmoothZoomHud.IsAtFit(_zoom, _fitZoom));
            if (SmoothArmPreview.ShouldSeedOpeningView(_previewViewEstablished, userMoved)
                || (upgrade && !userMoved && SmoothZoomHud.IsAtFit(_zoom, _fitZoom) && !_panning && !_pinching))
            {
                SeedPreviewOpeningView();
            }

            SetArmPreviewVisible(_previewViewEstablished && !_previewFramePending);
            SyncArmPreviewTransform();
            PublishPreviewZoomChrome();
            SetStageBusy(true);
        }
        catch
        {
            if (!upgrade)
            {
                ClearArmPreview();
            }
        }
    }

    private static async Task<(byte[] Bgra, int Width, int Height)?> DecodeThumbCappedAsync(
        string path,
        int maxSide,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var file = await Windows.Storage.StorageFile.GetFileFromPathAsync(path);
        using var stream = await file.OpenReadAsync();
        var decoder = await Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(stream);
        token.ThrowIfCancellationRequested();
        var w = (int)decoder.PixelWidth;
        var h = (int)decoder.PixelHeight;
        if (w < 1 || h < 1)
        {
            return null;
        }

        var transform = new Windows.Graphics.Imaging.BitmapTransform();
        var longSide = Math.Max(w, h);
        if (maxSide > 0 && longSide > maxSide)
        {
            var scale = maxSide / (double)longSide;
            transform.ScaledWidth = (uint)Math.Max(1, (int)Math.Round(w * scale));
            transform.ScaledHeight = (uint)Math.Max(1, (int)Math.Round(h * scale));
        }

        using var software = await decoder.GetSoftwareBitmapAsync(
            Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8,
            Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied,
            transform,
            Windows.Graphics.Imaging.ExifOrientationMode.RespectExifOrientation,
            Windows.Graphics.Imaging.ColorManagementMode.DoNotColorManage);
        token.ThrowIfCancellationRequested();
        var outW = software.PixelWidth;
        var outH = software.PixelHeight;
        var bytes = new byte[outW * outH * 4];
        software.CopyToBuffer(bytes.AsBuffer());
        return (bytes, outW, outH);
    }

    private void UnhookSmoothPanel()
    {
        if (!_panelHooked)
        {
            return;
        }

        _panelHooked = false;
        var panel = ScpSmooth;
        panel.CompositionScaleChanged -= ScpSmooth_CompositionScaleChanged;
        panel.SizeChanged -= ScpSmooth_SizeChanged;
        panel.PointerWheelChanged -= ScpSmooth_PointerWheelChanged;
        panel.PointerPressed -= ScpSmooth_PointerPressed;
        panel.PointerMoved -= ScpSmooth_PointerMoved;
        panel.PointerReleased -= ScpSmooth_PointerReleased;
        panel.PointerCanceled -= ScpSmooth_PointerReleased;
        panel.PointerCaptureLost -= ScpSmooth_PointerReleased;
        panel.ManipulationStarted -= ScpSmooth_ManipulationStarted;
        panel.ManipulationDelta -= ScpSmooth_ManipulationDelta;
        panel.ManipulationCompleted -= ScpSmooth_ManipulationCompleted;
        panel.ManipulationInertiaStarting -= ScpSmooth_ManipulationInertiaStarting;
        panel.DoubleTapped -= ScpSmooth_DoubleTapped;
    }

    private void ApplyCoverZoom()
    {
        if (_presenter is null && !SmoothArmPreview.CanApplyOpeningScaleWithoutPresenter(_life.ShowsArmPreview))
        {
            return;
        }

        if (SmoothArmPreview.ShouldSkipCoverZoom(
                _presenter is not null,
                _presenter?.IsViewportArmed == true,
                _life.ShowsArmPreview))
        {
            return;
        }

        var (dipW, dipH, sx, sy) = PanelMetrics();
        var panelW = (float)(dipW * sx);
        var panelH = (float)(dipH * sy);
        var (orientW, orientH) = PreviewOrientedSize();
        var coverW = _presenter is not null && _presenter.IsViewportArmed ? _presenter.OrientedWidth : orientW;
        var coverH = _presenter is not null && _presenter.IsViewportArmed ? _presenter.OrientedHeight : orientH;
        if (!_view.TrySeedCover(panelW, panelH, coverW, coverH))
        {
            SetArmPreviewVisible(false);
            return;
        }
        _transformDirty = true;
        _panSnapApplied = false;
        if (_presenter is null || !_presenter.IsViewportArmed)
        {
            SyncArmPreviewTransform();
        }

        NotifyHudActivity(gestureEnded: true);
        SyncZoomHudChrome();
    }

    private async Task<(SmoothWorkingDecodeResult? Result, bool Fatal)> DecodeFileSourceAsync(
        string path,
        int epoch,
        CancellationToken loadToken)
    {
        if (_workingDecode is null)
        {
            return (null, true);
        }

        var workingDecode = _workingDecode;
        var name = Path.GetFileName(path);
        (int Width, int Height, int Orientation)? size = null;
        SmoothWorkingDecodeResult? decoded = null;
        var fatal = false;

        // StartAsync → LoadGalleryPathCoreAsync(loadToken) → here: loadToken
        // must reach TryGetSize / DecodeFileStrip / DecodePathAsync (R13/R14).
        var stage = await SmoothStillLoadSequencer.RunAsync(
            epoch,
            () => Volatile.Read(ref _bindEpoch),
            async ct =>
            {
                var probeQpc = System.Diagnostics.Stopwatch.GetTimestamp();
                size = await SmoothWicStripDecode.TryGetSizeAndOrientationAsync(path, ct)
                    .ConfigureAwait(true);
                LogDecodeStage("size_probe", epoch, probeQpc);
            },
            async ct =>
            {
                var entered = await _workingDecodeGate.WaitAsync(ct).ConfigureAwait(true);
                if (!entered)
                {
                    fatal = true;
                    return;
                }

                try
                {
                    var decodeQpc = System.Diagnostics.Stopwatch.GetTimestamp();
                    if (size is { } s)
                    {
                        var route = SmoothWorkingDecode.ClassifyFileRoute(path, s.Width, s.Height);
                        switch (route)
                        {
                            case SmoothWorkingDecode.WorkingRoute.Strip:
                                // Tiles stay storage-oriented (IgnoreExif); probe EXIF so
                                // fit/pan/R compose via ExifOrient oriented size (Doktor).
                                _exifOrientation = s.Orientation is >= 1 and <= 8 ? s.Orientation : 1;
                                RaiseTiles($"strip decode WIC {s.Width}x{s.Height} {name} (≥64MP) orient={_exifOrientation}…");
                                SmoothPresenterLog.AppendNote(
                                    CatalogStore.DataDir(),
                                    $"strip-file begin {name} {s.Width}x{s.Height} orient={_exifOrientation}");
                                var peakBefore = Environment.WorkingSet;
                                decoded = await SmoothWicStripDecode.DecodeFileStripAsync(
                                    workingDecode, path, ct).ConfigureAwait(true);
                                var peakAfter = Environment.WorkingSet;
                                LogDecodeStage("working_decode", epoch, decodeQpc);
                                SmoothPresenterLog.AppendNote(
                                    CatalogStore.DataDir(),
                                    $"strip-file end {name} peakPrivateBytes={Math.Max(peakBefore, peakAfter)} "
                                    + $"budgetFloatBytes={(long)s.Width * s.Height * 8}");
                                if (decoded is null)
                                {
                                    RaiseTiles("WIC strip decode failed: " + name);
                                    fatal = true;
                                }

                                return;

                            case SmoothWorkingDecode.WorkingRoute.UnsupportedOverBudget:
                                RaiseTiles("Working decode strip not available for over-budget format: " + name);
                                fatal = true;
                                return;

                            case SmoothWorkingDecode.WorkingRoute.WithinBudget:
                            default:
                                break;
                        }
                    }

                    RaiseTiles("DecodePathAsync " + name + "…");
                    decoded = await workingDecode.DecodePathAsync(
                        path,
                        SmoothSourceLoad.LoaderForPath(path),
                        ct).ConfigureAwait(true);
                    LogDecodeStage("working_decode", epoch, decodeQpc);
                    if (decoded is null)
                    {
                        if (!SmoothWorkingDecode.IsStripCapablePath(path))
                        {
                            RaiseTiles("Working decode strip not available for over-budget format: " + name);
                        }
                        else
                        {
                            RaiseTiles("Working decode failed or over the 64MP float budget: " + name);
                        }

                        fatal = true;
                    }
                }
                finally
                {
                    _workingDecodeGate.Release();
                }
            },
            loadToken).ConfigureAwait(true);

        if (stage is SmoothStillLoadSequencer.StageResult.StaleAfterProbe
            or SmoothStillLoadSequencer.StageResult.StaleAfterDecode
            or SmoothStillLoadSequencer.StageResult.Canceled)
        {
            if (stage == SmoothStillLoadSequencer.StageResult.StaleAfterProbe)
            {
                LogDecodeExit(
                    "stale_after_size_probe",
                    epoch,
                    $"canceled={loadToken.IsCancellationRequested}");
            }
            else if (stage == SmoothStillLoadSequencer.StageResult.StaleAfterDecode)
            {
                LogDecodeExit(
                    "stale_after_working_decode",
                    epoch,
                    $"canceled={loadToken.IsCancellationRequested}");
            }

            decoded?.ReleaseRetainedBuffers();
            return (null, false);
        }

        return (decoded, fatal);
    }

    private Task ApplyWorkingResultAsync(SmoothWorkingDecodeResult result)
    {
        _working = result;
        var oldOriented = PreviewOrientedSize();
        _storedW = result.Width;
        _storedH = result.Height;
        if (ImgArmPreview?.Source is not null && _life.ShowsArmPreview)
        {
            if (SmoothZoomHud.IsAtFit(_zoom, _fitZoom) && !_panning && !_pinching)
            {
                SeedPreviewOpeningView();
            }
            else if (_previewViewEstablished)
            {
                var newOriented = PreviewOrientedSize();
                if (oldOriented.W != newOriented.W)
                {
                    _zoom = SmoothArmPreview.ScaleZoomForFullSizeChange(
                        _zoom, oldOriented.W, newOriented.W);
                    _fitZoom = SmoothArmPreview.ScaleZoomForFullSizeChange(
                        _fitZoom, oldOriented.W, newOriented.W);
                    _targetZoom = _zoom;
                    _transformDirty = true;
                }
            }

            SyncArmPreviewTransform();
        }
        // Always a new tile session per image (Wimbly: same-size reuse kept old build).
        _tiles = new SmoothTileSession(result.Width, result.Height);
        _poolPrep = SmoothTilePoolPrepMachine.Reset;
        var dataDir = CatalogStore.DataDir();
        var ticksPerMs = SmoothTilePoolPrepMachine.QpcTicksPerMs(
            System.Diagnostics.Stopwatch.Frequency);
        SmoothPresenterLog.AppendNote(
            dataDir,
            $"smooth_pool apply_working hostStarted={_hostStarted} presenter={_presenter is not null}");
        if (_presenter is null)
        {
            SmoothPresenterLog.AppendNote(dataDir, "smooth_pool prep_skip no_presenter");
        }
        else if (!_hostStarted)
        {
            // Working arrived before TryStart — timer will prep after host_started.
            SmoothPresenterLog.AppendNote(
                dataDir,
                "smooth_pool prep_skip waiting_host_start (timer will TryPrepareV1TilePool)");
        }
        else
        {
            var now = System.Diagnostics.Stopwatch.GetTimestamp();
            var ok = _presenter.TryPrepareV1TilePool(_tiles);
            // status= carries tile pool failed / no host / tile pool device lost for Studio scrape.
            SmoothPresenterLog.AppendNote(
                dataDir,
                $"smooth_pool prep_result ok={ok} status={_presenter.TileStatus}");
            _poolPrep = _poolPrep.AfterAttempt(ok, now, ticksPerMs);
            if (_poolPrep.PoolReady)
            {
                // ready
            }
            else if (_poolPrep.IsExhausted)
            {
                MarkPoolPrepFailed(dataDir);
            }
            else
            {
                SmoothPresenterLog.AppendNote(
                    dataDir,
                    $"smooth_pool prep_backoff ms={SmoothTilePoolPrepPolicy.BackoffMs(_poolPrep.FailCount - 1)} failCount={_poolPrep.FailCount}");
            }
        }

        ApplyOrientationToPresenter();
        SmoothPresenterLog.AppendImageStats(dataDir, result.Stats);
        RaiseTiles($"Working {result.Width}x{result.Height} gen={result.Generation} orient={_exifOrientation} — building pyramid…");
        if (_poolPrep.PoolReady)
        {
            StartBackgroundPyramid();
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Timer: retry TryPrepareV1TilePool with backoff while host+working+tiles
    /// are ready but pool is not. Exhausted → Failed (preview stays).
    /// </summary>
    private void TryRetryTilePoolPrep()
    {
        var canPrep = _presenter is not null
            && _hostStarted
            && _working is not null
            && _tiles is not null
            && !_gpuUnavailable
            && !_life.IsFailed
            && !_life.IsArmed;
        var now = System.Diagnostics.Stopwatch.GetTimestamp();
        if (!_poolPrep.ShouldAttempt(now, canPrep))
        {
            return;
        }

        var dataDir = CatalogStore.DataDir();
        var ok = _presenter!.TryPrepareV1TilePool(_tiles!);
        var ticksPerMs = SmoothTilePoolPrepMachine.QpcTicksPerMs(
            System.Diagnostics.Stopwatch.Frequency);
        _poolPrep = _poolPrep.AfterAttempt(ok, now, ticksPerMs);
        SmoothPresenterLog.AppendNote(
            dataDir,
            $"smooth_pool retry failCount={_poolPrep.FailCount} ok={ok} status={_presenter.TileStatus}");
        if (_poolPrep.PoolReady)
        {
            RaiseTiles("pool ready — building pyramid (bg)…");
            StartBackgroundPyramid();
            return;
        }

        if (_poolPrep.IsExhausted)
        {
            MarkPoolPrepFailed(dataDir);
            return;
        }

        var backoff = SmoothTilePoolPrepPolicy.BackoffMs(_poolPrep.FailCount - 1);
        RaiseTiles(
            $"tile pool retry {_poolPrep.FailCount}/{SmoothTilePoolPrepPolicy.MaxAttempts} "
            + $"in {backoff}ms · {_presenter.TileStatus}");
    }

    private void MarkPoolPrepFailed(string? dataDir)
    {
        ApplyLifecycle((
            SmoothStillLifecycle.MarkFailed(_life),
            SmoothStillLifecycleEffect.None));
        SmoothPresenterLog.AppendNote(
            dataDir,
            $"smooth_pool MarkFailed reason=pool phase={_life.ViewportPhase} status={_presenter?.TileStatus}");
        RaiseTiles(SmoothTilePoolPrepPolicy.FailedMessage);
        RaiseStatus(SmoothTilePoolPrepPolicy.FailedMessage);
        SyncArmedStageChrome();
        RaiseNeedLegacyFallback(dataDir, SmoothArmPreview.LoadFailureReason.PoolPrep);
    }

    private void MarkDecodeFailed(string? dataDir, SmoothArmPreview.LoadFailureReason reason)
    {
        if (_life.IsFailed || _life.IsArmed || !_life.SessionLive)
        {
            return;
        }

        ApplyLifecycle((
            SmoothStillLifecycle.MarkFailed(_life),
            SmoothStillLifecycleEffect.None));
        SmoothPresenterLog.AppendNote(
            dataDir,
            $"smooth_pool MarkFailed reason={SmoothArmPreview.LogLabel(reason)} phase={_life.ViewportPhase}");
        RaiseTiles(SmoothTilePoolPrepPolicy.DecodeFailedMessage);
        RaiseStatus(SmoothTilePoolPrepPolicy.DecodeFailedMessage);
        SyncArmedStageChrome();
        RaiseNeedLegacyFallback(dataDir, reason);
    }

    /// <summary>
    /// Silent GalleryWindow remount onto legacy when Smooth cannot present.
    /// One raise per bind epoch until TearDown / clear.
    /// Deferred via dispatcher so timer-tick / decode callers are not torn
    /// down mid-method (Bind(null) nulls <c>_presenter</c>).
    /// Dropped enqueues clear the epoch arm so a later still can fall back.
    /// </summary>
    private void RaiseNeedLegacyFallback(string? dataDir, SmoothArmPreview.LoadFailureReason reason)
    {
        if (_debugMode || _gallery is null)
        {
            return;
        }

        var epoch = Volatile.Read(ref _bindEpoch);
        var incoming = SmoothArmPreview.RouteLoadFailure(
            reason,
            viewportArmed: _presenter?.IsViewportArmed == true && !_pendingArmReveal,
            hasPreviewSource: ImgArmPreview?.Source is not null,
            showsArmPreview: _life.ShowsArmPreview,
            previewReady: _view.ShouldShowPreview);
        var route = SmoothArmPreview.ResolveEpochFailure(
            alreadyRaisedThisEpoch: _legacyFallbackEpoch == epoch,
            priorWasRetryPill: _legacyFallbackWasRetryPill,
            incoming);
        if (route == SmoothArmPreview.LoadFailureRoute.Dedup)
        {
            return;
        }

        // One arm per bind epoch for both legacy and the transient retry pill.
        _legacyFallbackEpoch = epoch;
        _legacyFallbackWasRetryPill = route == SmoothArmPreview.LoadFailureRoute.PreviewRetryPill;

        if (route == SmoothArmPreview.LoadFailureRoute.PreviewRetryPill)
        {
            ShowPreviewLoadFailure();
            return;
        }

        SmoothPresenterLog.AppendNote(
            dataDir,
            $"smooth_legacy_fallback reason={reason} phase={_life.ViewportPhase}");

        var path = _gallery.CurrentPath;
        var queue = DispatcherQueue;
        _ = queue.TryEnqueue(() =>
        {
            if (_gallery is null
                || Volatile.Read(ref _bindEpoch) != epoch
                || !string.Equals(path, _gallery.CurrentPath, StringComparison.OrdinalIgnoreCase))
            {
                // Dropped — do not leave later failures blocked on this epoch.
                if (_legacyFallbackEpoch == epoch)
                {
                    _legacyFallbackEpoch = int.MinValue;
                    _legacyFallbackWasRetryPill = false;
                }

                return;
            }

            DecodeFailedNeedLegacy?.Invoke(this, EventArgs.Empty);
        });
    }

    private static bool MayHostGalleryStill(GalleryViewModel gallery) =>
        SmoothStillGate.ShouldHostStill(
            gallery.Surface,
            gallery.CurrentKind,
            isCloudOrOnlinePreview: gallery.IsCloudPreview
                || gallery.Current?.IsOnlineOnly == true);

    /// <summary>
    /// Safety net only: Arming with no Working and no current-epoch decode in
    /// flight for StallMs → reload once, then MarkFailed.
    /// </summary>
    private void TickArmingWatchdog()
    {
        var decodeElapsedMs = _decodeStartedQpc == 0
            ? 0
            : (System.Diagnostics.Stopwatch.GetTimestamp() - _decodeStartedQpc) * 1000.0
                / System.Diagnostics.Stopwatch.Frequency;
        var decodeInFlight = SmoothArmingWatchdog.DecodeSuppressesWatchdog(
            IsDecodeInFlightForCurrent(),
            decodeElapsedMs);
        if (_debugMode
            || !_life.IsArming
            || decodeInFlight
            || _working is not null
            || _armingWatchSinceQpc == 0)
        {
            return;
        }

        var now = System.Diagnostics.Stopwatch.GetTimestamp();
        var elapsedMs = (now - _armingWatchSinceQpc) * 1000.0
            / System.Diagnostics.Stopwatch.Frequency;
        var dataDir = CatalogStore.DataDir();
        if (SmoothArmingWatchdog.ShouldReload(
                _life.IsArming,
                decodeInFlight,
                _working is not null,
                elapsedMs,
                _armingReloadCount))
        {
            _armingReloadCount++;
            _armingWatchSinceQpc = now;
            SmoothPresenterLog.AppendNote(
                dataDir,
                $"smooth_decode watchdog reload={_armingReloadCount} stallMs={elapsedMs:F0}");
            var epoch = Interlocked.Increment(ref _bindEpoch);
            _ = StartGalleryLoadAsync(epoch);
            return;
        }

        if (SmoothArmingWatchdog.ShouldFail(
                _life.IsArming,
                decodeInFlight,
                _working is not null,
                elapsedMs,
                _armingReloadCount))
        {
            SmoothPresenterLog.AppendNote(
                dataDir,
                $"smooth_decode watchdog fail stallMs={elapsedMs:F0} reloads={_armingReloadCount}");
            _armingWatchSinceQpc = 0;
            MarkDecodeFailed(dataDir, SmoothArmPreview.ReasonForDecodeFailure("watchdog"));
        }
    }

    private void ApplyOrientationToPresenter()
    {
        if (_presenter is null)
        {
            return;
        }

        var orient = SmoothViewport.ExifOrient.FromExif(_exifOrientation, _storedW, _storedH);
        _presenter.SetOrientation(orient);
    }

    private void HandleNeedsRecreate()
    {
        if (_presenter is null || _gpuUnavailable)
        {
            return;
        }

        var now = System.Diagnostics.Stopwatch.GetTimestamp();
        if (now < _nextRecreateDueQpc)
        {
            RaiseStatus(_presenter.Status);
            return;
        }

        _buildCts?.Cancel();
        _workingDecode?.Cancel();
        if (_buildTask is not null && !_buildTask.IsCompleted)
        {
            RaiseTiles("device lost — waiting for build cancel…");
            return;
        }

        _buildTask = null;
        _poolPrep = SmoothTilePoolPrepMachine.Reset;
        _presenter.PyramidBuildRunning = false;

        var m = PanelMetrics();
        if (m.DipW < 2 || m.DipH < 2)
        {
            return;
        }

        if (_presenter.TryRecreateAfterDeviceLost(m.DipW, m.DipH, m.Sx, m.Sy, _tiles))
        {
            _deviceLostRetryCount = 0;
            _nextRecreateDueQpc = 0;
            _poolPrep = SmoothTilePoolPrepMachine.Ready;
            // Mid-drag / mid-pinch state cannot survive Host recreate — otherwise
            // `_panning` stays true and PointerPressed (~939) swallows later clicks.
            ClearGestureStateAfterDeviceLost();
            // Pyramid is image-scoped. GPU recreate re-uploads coarse + re-arms;
            // do not rebuild CPU pyramid when it already finished.
            if (_working is not null && _tiles is not null)
            {
                if (SmoothViewportArmPolicy.MustRebuildPyramidAfterGpuRecreate(_tiles.PyramidBuilt))
                {
                    StartBackgroundPyramid();
                }
                else
                {
                    // Finalize+Arm only after successful recreate (PyramidBuilt → no rebuild).
                    _presenter.FinalizeV1CoarseUploads(_tiles);
                    ArmV2Viewport(_tiles, _presenter, _working);
                }
            }

            RaiseTiles(TilesStatusLine() + " · " + _presenter.TileStatus);
            return;
        }

        _deviceLostRetryCount++;
        var after = SmoothDeviceLostRecreatePolicy.AfterFailedAttempt(_deviceLostRetryCount);
        if (!after.KeepRetrying)
        {
            _gpuUnavailable = true;
            var exhausted = after.ExhaustedStatus ?? SmoothDeviceLostRecreatePolicy.ExhaustedMessage;
            RaiseStatus(exhausted);
            RaiseTiles(exhausted);
            RaiseNeedLegacyFallback(CatalogStore.DataDir(), SmoothArmPreview.LoadFailureReason.GpuUnavailable);
            return;
        }

        var freq = System.Diagnostics.Stopwatch.Frequency;
        _nextRecreateDueQpc = now + (long)(after.NextBackoffMs / 1000.0 * freq);
        RaiseStatus($"device lost — retry {_deviceLostRetryCount}/{SmoothDeviceLostRecreatePolicy.MaxAttempts} " +
            $"in {after.NextBackoffMs}ms");
        RaiseTiles(TilesStatusLine() + " · " + _presenter.TileStatus);
    }

    private string TilesStatusLine() =>
        _tiles?.StatusLine(SmoothDiligentPresenter.GpuEvidenceEnabled) ?? "";

    private void TryStartWhenPanelSized()
    {
        if (_presenter is null || _hostStarted)
        {
            return;
        }

        var (dipW, dipH, sx, sy) = PanelMetrics();
        if (dipW < 2 || dipH < 2)
        {
            RaiseStatus("waiting for panel size…");
            return;
        }

        var dataDir = CatalogStore.DataDir();
        if (!_presenter.TryStart(dipW, dipH, sx, sy))
        {
            RaiseStatus(_presenter.Status);
            _hostStartFailCount++;
            if (_hostStartFailCount >= SmoothDeviceLostRecreatePolicy.MaxAttempts)
            {
                RaiseNeedLegacyFallback(dataDir, SmoothArmPreview.LoadFailureReason.HostStartExhausted);
            }

            return;
        }

        _hostStartFailCount = 0;
        _hostStarted = true;
        if (ImgArmPreview?.Source is not null && _view.NeedsOpeningSeed)
        {
            SeedPreviewOpeningView();
            SetArmPreviewVisible(_previewViewEstablished && !_previewFramePending);
            SyncArmPreviewTransform();
        }
        SmoothPresenterLog.AppendNote(
            dataDir,
            $"smooth_pool host_started status={_presenter.Status}");
        RaiseStatus(_presenter.Status);

        if (_tiles is not null)
        {
            var now = System.Diagnostics.Stopwatch.GetTimestamp();
            var ticksPerMs = SmoothTilePoolPrepMachine.QpcTicksPerMs(
                System.Diagnostics.Stopwatch.Frequency);
            var ok = _presenter.TryPrepareV1TilePool(_tiles);
            _poolPrep = SmoothTilePoolPrepMachine.Reset.AfterAttempt(ok, now, ticksPerMs);
            SmoothPresenterLog.AppendNote(
                dataDir,
                $"smooth_pool prep_on_start ok={ok} status={_presenter.TileStatus} working={_working is not null}");
            if (_poolPrep.PoolReady)
            {
                if (_working is not null)
                {
                    RaiseTiles("pool ready — building pyramid (bg)…");
                    StartBackgroundPyramid();
                }
                else
                {
                    RaiseTiles("pool ready — waiting for Working decode…");
                }
            }
            else if (_poolPrep.IsExhausted)
            {
                MarkPoolPrepFailed(dataDir);
            }
            else
            {
                var backoff = SmoothTilePoolPrepPolicy.BackoffMs(_poolPrep.FailCount - 1);
                SmoothPresenterLog.AppendNote(
                    dataDir,
                    $"smooth_pool prep_backoff ms={backoff} failCount={_poolPrep.FailCount}");
                RaiseTiles(_presenter.TileStatus);
            }
        }
    }

    private void StartBackgroundPyramid()
    {
        if (_tiles is null || _presenter is null || !_poolPrep.PoolReady || _working is null)
        {
            return;
        }

        if (_buildTask is not null && !_buildTask.IsCompleted)
        {
            // LoadGalleryPathAsync awaits cancel first — do not start a second build.
            return;
        }

        SmoothPresenterLog.AppendNote(
            CatalogStore.DataDir(),
            $"smooth_pool pyramid_start { _working.Width}x{_working.Height}");
        _buildCts?.Cancel();
        _buildCts?.Dispose();
        _buildCts = new CancellationTokenSource();
        var cts = _buildCts;
        var session = _tiles;
        var presenter = _presenter;
        var working = _working;
        var dq = DispatcherQueue;
        presenter.PyramidBuildRunning = true;

        Action<SmoothGpuMipRequest> gpuMip = req =>
        {
            if (cts.IsCancellationRequested)
            {
                return;
            }

            var done = new ManualResetEventSlim(false);
            Exception? error = null;
            if (!dq.TryEnqueue(() =>
                {
                    try
                    {
                        presenter.ExecuteGpuMip(req);
                    }
                    catch (Exception ex)
                    {
                        error = ex;
                    }
                    finally
                    {
                        done.Set();
                    }
                }))
            {
                done.Dispose();
                return;
            }

            try
            {
                done.Wait(cts.Token);
            }
            catch (OperationCanceledException)
            {
                throw;
            }

            done.Dispose();
            if (error is not null)
            {
                throw error;
            }
        };

        Action afterLevel = () =>
        {
            if (cts.IsCancellationRequested)
            {
                return;
            }

            var done = new ManualResetEventSlim(false);
            if (!dq.TryEnqueue(() =>
                {
                    try
                    {
                        presenter.FlushGpu();
                    }
                    finally
                    {
                        done.Set();
                    }
                }))
            {
                done.Dispose();
                return;
            }

            try
            {
                done.Wait(cts.Token);
            }
            catch (OperationCanceledException)
            {
                throw;
            }

            done.Dispose();
        };

        var build = session.BuildFromWorkingAsync(working, cts.Token, gpuMip, afterLevel);
        _buildTask = build;
        _ = build.ContinueWith(
            t =>
            {
                dq.TryEnqueue(() =>
                {
                    presenter.PyramidBuildRunning = false;
                    if (cts.IsCancellationRequested || !ReferenceEquals(_tiles, session))
                    {
                        return;
                    }

                    if (t.IsFaulted)
                    {
                        SmoothPresenterLog.AppendNote(
                            CatalogStore.DataDir(),
                            "smooth_pool pyramid_failed " + (t.Exception?.GetBaseException().Message ?? "error"));
                        RaiseTiles("tile build failed: " + (t.Exception?.GetBaseException().Message ?? "error"));
                        return;
                    }

                    if (t.IsCanceled)
                    {
                        return;
                    }

                    SmoothPresenterLog.AppendNote(
                        CatalogStore.DataDir(),
                        "smooth_pool pyramid_done");
                    presenter.FinalizeV1CoarseUploads(session);
                    ArmV2Viewport(session, presenter, working);
                    RaiseTiles(session.StatusLine(SmoothDiligentPresenter.GpuEvidenceEnabled)
                        + " · " + presenter.TileStatus);
                });
            },
            CancellationToken.None,
            TaskContinuationOptions.None,
            TaskScheduler.Default);
    }

    private void ArmV2Viewport(
        SmoothTileSession session,
        SmoothDiligentPresenter presenter,
        SmoothWorkingDecodeResult working)
    {
        ApplyOrientationToPresenter();
        if (_view.ScaleMode == SmoothPreviewScaleMode.Fit)
        {
            var (armDipW, armDipH, armSx, armSy) = PanelMetrics();
            var armW = (float)(armDipW * armSx);
            var armH = (float)(armDipH * armSy);
            var previewSize = PreviewOrientedSize();
            var (armOrientW, armOrientH) = SmoothArmPreview.OrientedSizeForResize(
                viewportArmed: true,
                previewWidth: previewSize.W,
                previewHeight: previewSize.H,
                armedWidth: presenter.OrientedWidth,
                armedHeight: presenter.OrientedHeight);

            if (SmoothArmPreview.ArmFitIsStale(
                    _zoom, armW, armH, _panelDevW, _panelDevH, armOrientW, armOrientH))
            {
                ApplyFitFromOrientedSize(armOrientW, armOrientH);
            }
        }

        // Keep the live preview transform across the swap when the preview already framed this still.
        // Pre-arm R leaves the preview unrotated, so refit from the presenter's oriented size.
        if (SmoothArmPreview.ShouldRefitAtArm(_previewViewEstablished, _preArmRotated))
        {
            if (_preArmRotated)
            {
                ApplyFitFromOrientedSize(presenter.OrientedWidth, presenter.OrientedHeight);
                _preArmRotated = false;
            }
            else
            {
                ApplyFitFromOrientedSize(presenter.OrientedWidth, presenter.OrientedHeight);
            }
        }

        // DisplayTarget from Windows HDR probe. Peak unknown → DisplayForPresent
        // 10000-nit default (gallery). SDR → Sdr203. Raw CCD white logged only.
        var windowsHdr = DisplayHdr.TryWindowsHdrEnabled(null);
        var sdrWhiteRaw = DisplayHdr.TrySdrWhiteLevelNits(null);
        var display = SmoothToneGpu.ResolveDisplayTarget(
            displayIsHdr: windowsHdr,
            displayPeakNits: 0f);
        // Studio scrapes: resolved DisplayTarget + raw CCD / Windows HDR.
        SmoothPresenterLog.AppendNote(
            CatalogStore.DataDir(),
            "DisplayTarget"
            + " IsHdrOutput=" + display.IsHdrOutput
            + " PeakNits=" + display.PeakNits.ToString(CultureInfo.InvariantCulture)
            + " SdrWhiteNits=" + display.SdrWhiteNits.ToString(CultureInfo.InvariantCulture)
            + " PeakNormalized=" + display.PeakNormalized.ToString(CultureInfo.InvariantCulture)
            + " rawSdrWhiteLevel=" + sdrWhiteRaw.ToString(CultureInfo.InvariantCulture)
            + " rawWindowsHdr=" + (windowsHdr?.ToString() ?? "null"));
        LogSmallViewportArm(presenter, "arm");
        var packed = SmoothToneGpu.FromStats(working.Stats, display);
        _ = presenter.TryArmV2Viewport(_zoom, _tx, _ty, packed.ToneCb, packed.LutSamples);
        if (_gallery is not null && SmoothArmPreview.ShouldReapplyOpeningScale(_previewViewEstablished))
        {
            ApplyGalleryScaling();
        }
        else
        {
            ApplyPendingZoomRestore();
            SyncZoomHudChrome();
        }

        // Gallery: one present while Opacity still 0, then reveal (no one-frame flash).
        if (!_debugMode && presenter.IsViewportArmed)
        {
            if (_transformDirty)
            {
                presenter.SetViewportTransform(_zoom, _tx, _ty);
                _transformDirty = false;
            }

            _ = presenter.Tick();
            _pendingArmReveal = true;
            TryRevealArmedViewport(presenter);
        }

        SyncArmedStageChrome();
    }

    /// <summary>
    /// Oriented fit + centered pan → <see cref="SmoothDiligentPresenter.SetViewportTransform"/>.
    /// Never re-arms tone/LUT.
    /// </summary>
    private void ApplyFitTransformFromPanel()
    {
        if (_presenter is null && !_life.ShowsArmPreview)
        {
            return;
        }

        if (_presenter is not null)
        {
            ApplyOrientationToPresenter();
        }
        var (orientW, orientH) = PreviewOrientedSize();
        var (dipW, dipH, sx, sy) = PanelMetrics();
        var panelW = (float)(dipW * sx);
        var panelH = (float)(dipH * sy);
        if (!_view.TrySeedFit(panelW, panelH, orientW, orientH))
        {
            SetArmPreviewVisible(false);
            return;
        }
        if (_presenter is not null && _presenter.IsViewportArmed)
        {
            _presenter.SetViewportTransform(_zoom, _tx, _ty);
            _transformDirty = false;
        }
        else
        {
            _transformDirty = true;
            SyncArmPreviewTransform();
        }
    }

    /// <summary>Fit using the presenter's oriented size after SetOrientation.</summary>
    private void ApplyFitFromOrientedSize(int orientedWidth, int orientedHeight)
    {
        if (_presenter is null)
        {
            return;
        }

        var (dipW, dipH, sx, sy) = PanelMetrics();
        var panelW = (float)(dipW * sx);
        var panelH = (float)(dipH * sy);
        if (!_view.TrySeedFit(panelW, panelH, Math.Max(1, orientedWidth), Math.Max(1, orientedHeight)))
        {
            SetArmPreviewVisible(false);
            return;
        }
        if (_presenter.IsViewportArmed)
        {
            _presenter.SetViewportTransform(_zoom, _tx, _ty);
            _transformDirty = false;
        }
        else
        {
            _transformDirty = true;
        }
    }

    /// <summary>
    /// SizeChanged while armed or preview-interactive: refit only when at fit;
    /// else keep zoom/pan about the image point under the old panel center.
    /// </summary>
    private void ApplyPanelResizeTransform(float newPanelW, float newPanelH)
    {
        if (_presenter is null)
        {
            return;
        }

        var (orientW, orientH) = PreviewOrientedSize();
        if (_presenter.IsViewportArmed)
        {
            ApplyOrientationToPresenter();
        }

        (orientW, orientH) = SmoothArmPreview.OrientedSizeForResize(
            _presenter.IsViewportArmed,
            orientW,
            orientH,
            _presenter.OrientedWidth,
            _presenter.OrientedHeight);

        _view.Resize(newPanelW, newPanelH, orientW, orientH);
        if (_presenter.IsViewportArmed)
        {
            _presenter.SetViewportTransform(_zoom, _tx, _ty);
            _transformDirty = false;
        }
        else
        {
            SyncArmPreviewTransform();
            PublishPreviewZoomChrome();
        }
    }

    public void ApplyFitZoom()
    {
        if (_presenter is null)
        {
            return;
        }

        if (!_hostStarted && !_life.ShowsArmPreview)
        {
            return;
        }

        MarkHudGestureStart();
        ApplyFitTransformFromPanel();
        NotifyHudActivity(gestureEnded: true);
        SyncZoomHudChrome();
    }

    public void ApplyActualZoom()
    {
        if (_presenter is null && !SmoothArmPreview.CanApplyOpeningScaleWithoutPresenter(_life.ShowsArmPreview))
        {
            return;
        }

        if (!_hostStarted && !_life.ShowsArmPreview)
        {
            return;
        }

        MarkHudGestureStart();
        var (_, _, sx, sy) = PanelMetrics();
        var panelW = (float)(ScpSmooth.ActualWidth * sx);
        var panelH = (float)(ScpSmooth.ActualHeight * sy);
        if (!_view.TryActual(panelW, panelH))
        {
            SetArmPreviewVisible(false);
            return;
        }
        if (_presenter is not null && _presenter.IsViewportArmed)
        {
            _presenter.SetViewportTransform(_zoom, _tx, _ty);
            _transformDirty = false;
        }
        else
        {
            _transformDirty = true;
            SyncArmPreviewTransform();
        }

        _panSnapApplied = false;
        NotifyHudActivity(gestureEnded: true);
        SyncZoomHudChrome();
    }

    public void TogglePixelGrid()
    {
        _pixelGridArmed = !_pixelGridArmed;
        _presenter?.SetPixelGridArmed(_pixelGridArmed);
        SyncZoomHudChrome();
        _hudFade.NotifyActivity();
    }

    public void NudgeZoom(bool inward)
    {
        if (_presenter is null || !_hostStarted)
        {
            return;
        }

        MarkHudGestureStart();
        var (_, _, sx, sy) = PanelMetrics();
        _lastPanX = (float)(ScpSmooth.ActualWidth * sx * 0.5);
        _lastPanY = (float)(ScpSmooth.ActualHeight * sy * 0.5);
        var factor = SmoothViewport.WheelZoomFactor(inward ? 1 : -1, fine: false);
        _targetZoom = SmoothViewport.ClampZoom(_targetZoom * factor, _fitZoom);
        _view.MarkCustom();
        SmoothPresenterLog.MarkWheelInput(_targetZoom);
        _panSnapApplied = false;
        NotifyHudActivity(gestureEnded: false);
    }

    private void BtnSmoothFit_Click(object sender, RoutedEventArgs e) => ApplyFitZoom();

    private void BtnSmoothActual_Click(object sender, RoutedEventArgs e) => ApplyActualZoom();

    private void BtnSmoothGrid_Click(object sender, RoutedEventArgs e) => TogglePixelGrid();

    private void BrdZoomHud_PointerEntered(object sender, PointerRoutedEventArgs e)
    {
        _hudPointerOver = true;
        UpdateHudPointerOrFocus();
    }

    private void BrdZoomHud_PointerExited(object sender, PointerRoutedEventArgs e)
    {
        _hudPointerOver = false;
        UpdateHudPointerOrFocus();
    }

    private void BrdZoomHud_GotFocus(object sender, RoutedEventArgs e)
    {
        _hudFocusWithin = true;
        UpdateHudPointerOrFocus();
    }

    private void BrdZoomHud_LostFocus(object sender, RoutedEventArgs e)
    {
        _hudFocusWithin = false;
        UpdateHudPointerOrFocus();
    }

    private void HudButton_GotFocus(object sender, RoutedEventArgs e)
    {
        _hudFocusWithin = true;
        UpdateHudPointerOrFocus();
    }

    private void HudButton_LostFocus(object sender, RoutedEventArgs e)
    {
        // Focus may move to another HUD button — defer; next GotFocus restores.
        _hudFocusWithin = BtnZoomHudFit.FocusState != FocusState.Unfocused
            || BtnZoomHudActual.FocusState != FocusState.Unfocused
            || BtnZoomHudGrid.FocusState != FocusState.Unfocused;
        UpdateHudPointerOrFocus();
    }

    private void UpdateHudPointerOrFocus() =>
        _hudFade.SetPointerOrFocus(_hudPointerOver || _hudFocusWithin);

    private void MarkHudGestureStart() => _zoomAtGestureStart = _zoom;

    private void NotifyHudActivity(bool gestureEnded)
    {
        _hudFade.NotifyActivity();
        MaybeAnnounceZoom(gestureEnded);
        SyncZoomHudChrome();
    }

    private void TickZoomHud()
    {
        var now = System.Diagnostics.Stopwatch.GetTimestamp();
        float dt;
        if (_lastHudQpc == 0)
        {
            dt = 1f / 60f;
        }
        else
        {
            dt = SmoothViewport.ClampFrameDt(
                (float)((now - _lastHudQpc) / (double)System.Diagnostics.Stopwatch.Frequency));
        }

        _lastHudQpc = now;

        // When ease is still running, treat as activity so the pill stays full.
        if (!SmoothViewport.IsEaseSettled(_zoom, _targetZoom) || _panning || _pinching)
        {
            _hudFade.NotifyActivity();
        }

        BrdZoomHud.Opacity = _hudFade.Tick(dt);
        SyncZoomHudChrome();
    }

    private void SyncZoomHudChrome()
    {
        // Pending reveal counts as not armed — no early HUD over the min-visible pill (B3).
        if (_presenter is null
            || _pendingArmReveal
            || (!_presenter.IsViewportArmed && !_previewFailed))
        {
            SyncArmedStageChrome();
            return;
        }

        var displayZoom = _zoom;
        TxtZoomHudPercent.Text = SmoothZoomHud.FormatPercent(displayZoom);

        var atFit = SmoothZoomHud.IsAtFit(displayZoom, _fitZoom);
        var atActual = SmoothZoomHud.IsAtActual(displayZoom);
        BtnZoomHudFit.IsChecked = atFit;
        BtnZoomHudActual.IsChecked = atActual;
        BtnZoomHudGrid.IsChecked = _pixelGridArmed;
        if (BtnSmoothToolbarFit is not null)
        {
            BtnSmoothToolbarFit.IsChecked = atFit;
            BtnSmoothToolbarActual.IsChecked = atActual;
            BtnSmoothToolbarGrid.IsChecked = _pixelGridArmed;
        }

        var gridTip = SmoothZoomHud.GridTooltip(displayZoom);
        ToolTipService.SetToolTip(BtnZoomHudGrid, gridTip);

        var dim = SmoothZoomHud.IsGridIconDimmed(displayZoom);
        IcnZoomHudGrid.Opacity = dim && _pixelGridArmed ? 0.45 : (dim ? 0.55 : 1.0);
        BtnZoomHudGrid.Opacity = dim ? 0.65 : 1.0;
    }

    private void MaybeAnnounceZoom(bool gestureEnded)
    {
        var prev = float.IsNaN(_lastAnnouncedZoom) ? _zoomAtGestureStart : _lastAnnouncedZoom;
        if (!SmoothZoomHud.ShouldAnnounce(prev, _zoom, _fitZoom, gestureEnded))
        {
            return;
        }

        _lastAnnouncedZoom = _zoom;
        // Visual Text updates every tick in SyncZoomHudChrome. Polite only for
        // this raise; defer Off so LiveRegionChanged is not cleared same-call.
        AutomationProperties.SetLiveSetting(TxtZoomHudPercent, AutomationLiveSetting.Polite);
        AutomationProperties.SetName(TxtZoomHudPercent, SmoothZoomHud.AnnounceText(_zoom));
        var peer = FrameworkElementAutomationPeer.FromElement(TxtZoomHudPercent)
            ?? FrameworkElementAutomationPeer.CreatePeerForElement(TxtZoomHudPercent);
        peer?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        DispatcherQueue.TryEnqueue(
            DispatcherQueuePriority.Low,
            () => AutomationProperties.SetLiveSetting(TxtZoomHudPercent, AutomationLiveSetting.Off));
    }

    public void RotateView(bool clockwise)
    {
        _exifOrientation = SmoothViewport.ExifOrient.Rotate90(_exifOrientation, clockwise);
        // Before arm / during build: store orientation only. ArmV2Viewport at build
        // completion applies SetOrientation + fit. Never re-arm tone/LUT on rotate.
        if (_presenter is null
            || !SmoothViewportArmPolicy.MayApplyRotateTransform(
                _presenter.IsViewportArmed,
                _presenter.PyramidBuildRunning))
        {
            _preArmRotated = true;
            return;
        }

        ApplyFitTransformFromPanel();
    }

    private void TickTransformEase()
    {
        var now = System.Diagnostics.Stopwatch.GetTimestamp();
        var freq = System.Diagnostics.Stopwatch.Frequency;
        float dtSeconds;
        if (_lastEaseQpc == 0)
        {
            dtSeconds = 1f / 60f;
        }
        else
        {
            dtSeconds = (float)((now - _lastEaseQpc) / (double)freq);
        }

        _lastEaseQpc = now;
        dtSeconds = SmoothViewport.ClampFrameDt(dtSeconds);

        if (SmoothViewport.IsEaseSettled(_zoom, _targetZoom))
        {
            if (_zoom != _targetZoom)
            {
                _zoom = _targetZoom;
                _transformDirty = true;
            }

            TrySnapPanAtRest();
            return;
        }

        _panSnapApplied = false;
        var eased = SmoothViewport.EaseZoom(_zoom, _targetZoom, dtSeconds);
        if (MathF.Abs(eased - _targetZoom) < 1e-3f)
        {
            eased = _targetZoom;
        }

        // Ease toward target about last cursor (device px).
        var about = SmoothViewport.ZoomAbout(
            _zoom, _tx, _ty, eased, _lastPanX, _lastPanY);
        _zoom = about.Zoom;
        _tx = about.Tx;
        _ty = about.Ty;
        _transformDirty = true;
        SyncArmPreviewTransform();
        PublishPreviewZoomChrome();
    }

    /// <summary>
    /// Round pan T to whole device px only when input is at rest (ease settled,
    /// no active pan/pinch). Allowed at any zoom including z≥4 at rest.
    /// </summary>
    private void TrySnapPanAtRest()
    {
        if (_panSnapApplied || _panning || _pinching)
        {
            return;
        }

        if (!SmoothViewport.IsEaseSettled(_zoom, _targetZoom))
        {
            return;
        }

        var (stx, sty) = SmoothViewport.SnapPanTranslation(_tx, _ty);
        if (stx != _tx || sty != _ty)
        {
            _tx = stx;
            _ty = sty;
            _transformDirty = true;
        }

        _panSnapApplied = true;
    }

    private void ScpSmooth_PointerWheelChanged(object sender, PointerRoutedEventArgs e)
    {
        if (_presenter is null)
        {
            return;
        }

        if (!_hostStarted && !PreviewIsInteractive())
        {
            return;
        }

        var pt = e.GetCurrentPoint(ScpSmooth);
        var (_, _, sx, sy) = PanelMetrics();
        // Always sample the *current* mouse point before changing the target.
        // Pinch/manip never writes _lastPan (Isiac two-finger fly-off) — a stale
        // pan/pinch point must not anchor the post-pinch wheel ease.
        _lastPanX = (float)(pt.Position.X * sx);
        _lastPanY = (float)(pt.Position.Y * sy);

        var delta = pt.Properties.MouseWheelDelta;
        // WinUI: 120 per notch. Negative = zoom out.
        var notches = delta == 0 ? 0 : delta / 120;
        if (notches == 0 && delta != 0)
        {
            notches = delta > 0 ? 1 : -1;
        }

        var ctrl = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control)
            .HasFlag(CoreVirtualKeyStates.Down);
        var factor = SmoothViewport.WheelZoomFactor(notches, fine: ctrl);
        // Only move the target — EaseZoom / ZoomAbout run on the timer (no skip).
        MarkHudGestureStart();
        _targetZoom = SmoothViewport.ClampZoom(_targetZoom * factor, _fitZoom);
        _view.MarkCustom();
        // Present-path latency (PALACE_SMOOTH_FRAME_LOG only): QPC → first Present.
        SmoothPresenterLog.MarkWheelInput(_targetZoom);
        _panSnapApplied = false;
        NotifyHudActivity(gestureEnded: false);
        e.Handled = true;
    }

    private void ScpSmooth_ManipulationStarted(object sender, ManipulationStartedRoutedEventArgs e)
    {
        // WinUI also fires Translate manip for Mouse past the drag threshold.
        // Only Touch owns manipulation; Mouse/Pen stay on pointer pan so a
        // click-drag past slop does not EndPointerPanClean mid-drag.
        if (e.PointerDeviceType != PointerDeviceType.Touch)
        {
            return;
        }

        if (!ViewerSettings.AllowsTouchGestures(ViewerSettings.TouchGesturesEnabled))
        {
            return;
        }

        // Touch pinch/pan owns the gesture — drop any Mouse/Pen pointer pan.
        EndPointerPanClean();
        _pinching = true;
        _browseSwipeActive = false;
        _browseSwipeDx = 0;
        _browseSwipeDy = 0;
        _panSnapApplied = false;
        e.Handled = true;
    }

    private void ScpSmooth_ManipulationDelta(object sender, ManipulationDeltaRoutedEventArgs e)
    {
        var isTouch = e.PointerDeviceType == PointerDeviceType.Touch;
        var isPen = e.PointerDeviceType == PointerDeviceType.Pen;
        var isMouse = e.PointerDeviceType == PointerDeviceType.Mouse;
        if (!GalleryScale.HandlesManipulationDelta(
                e.IsInertial, isTouch, isPen, isMouse, leftButton: _panning)
            || _presenter is null
            || !_hostStarted)
        {
            return;
        }

        // Touch only for pinch / browse-swipe (legacy parity).
        if (!isTouch)
        {
            return;
        }

        var scale = e.Delta.Scale <= 0 ? 1f : (float)e.Delta.Scale;
        var didPinch = Math.Abs(scale - 1f) > 1e-4f;
        if (didPinch)
        {
            _afterPinchAwaitingLift = true;
            _browseSwipeActive = false;
            _browseSwipeDx = 0;
            _browseSwipeDy = 0;
        }

        var zoomed = !SmoothZoomHud.IsAtFit(_zoom, _fitZoom);
        var dxDip = e.Delta.Translation.X;
        var dyDip = e.Delta.Translation.Y;
        var hasPan = dxDip != 0 || dyDip != 0;

        // Fit: single-finger swipe pages (SwipeNav / TouchGestures).
        if (!didPinch
            && !zoomed
            && hasPan
            && TouchGestures.AllowsSwipe(
                zoomed: false,
                fingerCount: 1,
                afterPinchAwaitingLift: _afterPinchAwaitingLift))
        {
            _browseSwipeActive = true;
            _browseSwipeDx += dxDip;
            _browseSwipeDy += dyDip;
            _browseSwipeVx = e.Velocities.Linear.X;
            _browseSwipeVy = e.Velocities.Linear.Y;
            e.Handled = true;
            return;
        }

        var (_, _, sx, sy) = PanelMetrics();
        var cx = (float)(e.Position.X * sx);
        var cy = (float)(e.Position.Y * sy);
        var dx = (float)(dxDip * sx);
        var dy = (float)(dyDip * sy);
        // Scale about centroid, then T += Translation×scale. Do not touch _lastPan
        // (pointer pan is Mouse/Pen only — Isiac two-finger fly-off).
        var next = SmoothViewport.ManipulationScaleTranslate(
            _zoom, _tx, _ty, scale, cx, cy, dx, dy, _fitZoom);
        MarkHudGestureStart();
        _zoom = next.Zoom;
        _targetZoom = next.Zoom;
        _tx = next.Tx;
        _ty = next.Ty;
        _view.MarkCustom();
        _transformDirty = true;
        _panSnapApplied = false;
        NotifyHudActivity(gestureEnded: false);
        e.Handled = true;
    }

    private void ScpSmooth_ManipulationCompleted(object sender, ManipulationCompletedRoutedEventArgs e)
    {
        if (e.PointerDeviceType != PointerDeviceType.Touch)
        {
            return;
        }

        if (_browseSwipeActive)
        {
            CompleteBrowseSwipe();
            e.Handled = true;
            return;
        }

        _pinching = false;
        if (_afterPinchAwaitingLift)
        {
            _afterPinchAwaitingLift = false;
        }

        TrySnapPanAtRest();
        NotifyHudActivity(gestureEnded: true);
        e.Handled = true;
    }

    private void ScpSmooth_ManipulationInertiaStarting(object sender, ManipulationInertiaStartingRoutedEventArgs e)
    {
        if (e.PointerDeviceType != PointerDeviceType.Touch)
        {
            return;
        }

        // No inertia — pinch/pan 1:1 ends on finger lift.
        e.Handled = true;
    }

    private void CompleteBrowseSwipe()
    {
        var dx = _browseSwipeDx;
        var dy = _browseSwipeDy;
        var vx = _browseSwipeVx;
        var vy = _browseSwipeVy;
        _browseSwipeActive = false;
        _browseSwipeDx = 0;
        _browseSwipeDy = 0;
        _pinching = false;

        if (!ViewerSettings.AllowsTouchGestures(ViewerSettings.TouchGesturesEnabled)
            || _gallery is null)
        {
            return;
        }

        var width = Math.Max(1, ScpSmooth.ActualWidth);
        var height = Math.Max(1, ScpSmooth.ActualHeight);
        var action = SwipeNav.ClassifyBrowseCommit(
            dx,
            vx,
            width,
            _gallery.CanGoPrevious,
            _gallery.CanGoNext,
            travelPy: dy);

        if (action is TouchGestures.SwipeAction.None
            or TouchGestures.SwipeAction.SpringBack)
        {
            return;
        }

        SaveZoomSnapshotForLeave();
        if (SwipeNav.ResetsLocalZoomOnCommit(action, ViewerSettings.KeepZoomBetweenImages))
        {
            ApplyFitZoom();
        }

        ChipCrossFadeRequested?.Invoke();
        ReviewSwipeCommitted?.Invoke(action);
    }

    private void ScpSmooth_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        // WinUI 3: DoubleTappedRoutedEventArgs.PointerDeviceType.
        if (!TouchGestures.IsTouchOnly(e.PointerDeviceType == PointerDeviceType.Touch)
            || !ViewerSettings.TouchGesturesEnabled
            || _presenter is null
            || !_hostStarted)
        {
            return;
        }

        var atFit = SmoothZoomHud.IsAtFit(_zoom, _fitZoom);
        var step = TouchGestures.NextDoubleTapStep(atFit);
        MarkHudGestureStart();
        if (step == TouchGestures.DoubleTapZoomStep.Fit)
        {
            ApplyFitZoom();
        }
        else
        {
            var (_, _, sx, sy) = PanelMetrics();
            var pt = e.GetPosition(ScpSmooth);
            var aboutX = (float)(pt.X * sx);
            var aboutY = (float)(pt.Y * sy);
            var actualAsFit = _fitZoom > 1e-6f ? SmoothZoomHud.ActualZoom / _fitZoom : 1f;
            var targetFit = TouchGestures.DoubleTapZoomFitFactor(actualAsFit);
            float targetZoom;
            if (Math.Abs(targetFit - actualAsFit) < 0.05 && actualAsFit > TouchGestures.DoubleTapActualMinFit)
            {
                targetZoom = SmoothZoomHud.ActualZoom;
            }
            else
            {
                targetZoom = (float)(_fitZoom * targetFit);
            }

            var next = SmoothViewport.ZoomAbout(_zoom, _tx, _ty, targetZoom, aboutX, aboutY);
            _zoom = next.Zoom;
            _targetZoom = next.Zoom;
            _tx = next.Tx;
            _ty = next.Ty;
            _view.MarkCustom();
            _transformDirty = true;
            _panSnapApplied = false;
            NotifyHudActivity(gestureEnded: true);
            SyncZoomHudChrome();
        }

        e.Handled = true;
    }

    private void SaveZoomSnapshotForLeave()
    {
        var path = _gallery?.CurrentPath ?? _gallery?.Current?.Path;
        var scaling = _gallery?.DisplayScaling ?? ImageScaling.Fit;
        var snap = new SwipeZoomRestore.Snapshot(
            scaling,
            _zoom,
            _tx,
            _ty,
            Custom: _view.ScaleMode == SmoothPreviewScaleMode.Custom);
        if (SwipeZoomRestore.IsWorthSaving(snap))
        {
            _zoomRestore.Save(path, snap);
        }
    }

    private void QueueZoomRestoreForCurrent()
    {
        var path = _gallery?.CurrentPath ?? _gallery?.Current?.Path;
        if (!_zoomRestore.TryRestore(path, out var snap))
        {
            _pendingZoomRestore = null;
            return;
        }

        _pendingZoomRestore = snap;
        if (_gallery is not null
            && !ViewerSettings.KeepZoomBetweenImages
            && snap.Scaling != _gallery.Scaling)
        {
            _gallery.Scaling = snap.Scaling;
        }
    }

    private void ApplyPendingZoomRestore()
    {
        if (_pendingZoomRestore is not { } snap)
        {
            return;
        }

        if (SmoothArmPreview.ShouldDeferZoomRestore(_presenter is not null))
        {
            return;
        }

        var (restoreDipW, restoreDipH, restoreSx, restoreSy) = PanelMetrics();
        var restoreW = (float)(restoreDipW * restoreSx);
        var restoreH = (float)(restoreDipH * restoreSy);
        var restoreMode = snap.Custom
            ? SmoothPreviewScaleMode.Custom
            : snap.Scaling switch
            {
                ImageScaling.Fill => SmoothPreviewScaleMode.Fill,
                ImageScaling.Actual => SmoothPreviewScaleMode.Actual,
                _ => SmoothPreviewScaleMode.Fit,
            };
        var (restoreOrientW, restoreOrientH) = PreviewOrientedSize();
        if (!_view.TryRestore(
                (float)snap.PinchZoom,
                (float)snap.OffsetX,
                (float)snap.OffsetY,
                restoreW,
                restoreH,
                restoreMode,
                restoreOrientW,
                restoreOrientH))
        {
            return;
        }

        // Clear once the presenter exists and the panel is sized.
        _pendingZoomRestore = null;
        _transformDirty = true;
        _panSnapApplied = false;

        if (_presenter.IsViewportArmed && _hostStarted)
        {
            _presenter.SetViewportTransform(_zoom, _tx, _ty);
            _transformDirty = false;
        }

        SyncArmPreviewTransform();
        SyncZoomHudChrome();
        PublishPreviewZoomChrome();
    }

    private void ScpSmooth_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        var device = e.Pointer.PointerDeviceType;
        var isMouseOrPen = device is PointerDeviceType.Mouse or PointerDeviceType.Pen;
        var pt = e.GetCurrentPoint(ScpSmooth);
        if (!SmoothViewport.AllowsPointerPanBegin(isMouseOrPen, pt.Properties.IsLeftButtonPressed))
        {
            return;
        }

        // Already panning another pointer — ignore second (no tx/ty).
        if (_panning)
        {
            return;
        }

        _panning = true;
        _panPointerId = e.Pointer.PointerId;
        _panSnapApplied = false;
        var (_, _, sx, sy) = PanelMetrics();
        _lastPanX = (float)(pt.Position.X * sx);
        _lastPanY = (float)(pt.Position.Y * sy);
        ScpSmooth.CapturePointer(e.Pointer);
        e.Handled = true;
    }

    private void ScpSmooth_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (_presenter is null
            || !SmoothViewport.IsActivePointerPan(_panning, _panPointerId, e.Pointer.PointerId))
        {
            return;
        }

        var pt = e.GetCurrentPoint(ScpSmooth);
        var (_, _, sx, sy) = PanelMetrics();
        var x = (float)(pt.Position.X * sx);
        var y = (float)(pt.Position.Y * sy);
        _tx += x - _lastPanX;
        _ty += y - _lastPanY;
        _view.MarkCustom();
        _lastPanX = x;
        _lastPanY = y;
        _transformDirty = true;
        NotifyHudActivity(gestureEnded: false);
        e.Handled = true;
    }

    private void ScpSmooth_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        // CaptureLost / Canceled / Released — only our captured Mouse/Pen id.
        if (!SmoothViewport.IsActivePointerPan(_panning, _panPointerId, e.Pointer.PointerId))
        {
            return;
        }

        EndPointerPanClean();
        TrySnapPanAtRest();
        NotifyHudActivity(gestureEnded: true);
        e.Handled = true;
    }

    /// <summary>Clear Mouse/Pen pan state without touching zoom (manip may own next).</summary>
    private void EndPointerPanClean()
    {
        if (!_panning && _panPointerId is null)
        {
            return;
        }

        _panning = false;
        _panPointerId = null;
        ScpSmooth.ReleasePointerCaptures();
    }

    /// <summary>
    /// After GPU Host recreate: drop pan/pinch so a lost mid-drag cannot leave
    /// <c>_panning</c> true (PointerPressed then ignores later clicks).
    /// </summary>
    private void ClearGestureStateAfterDeviceLost()
    {
        EndPointerPanClean();
        _pinching = false;
    }

    private void ScpSmooth_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (_presenter is null)
        {
            return;
        }

        var (dipW, dipH, sx, sy) = PanelMetrics();
        if (dipW < 2 || dipH < 2)
        {
            return;
        }

        if (!_hostStarted)
        {
            TryStartWhenPanelSized();
        }

        if (_view.NeedsOpeningSeed)
        {
            if (ImgArmPreview?.Source is not null)
            {
                SeedPreviewOpeningView();
                SetArmPreviewVisible(_previewViewEstablished && !_previewFramePending);
                SyncArmPreviewTransform();
            }
        }

        if (!_hostStarted)
        {
            return;
        }

        // ResizeBuffers only — never StartBackgroundPyramid (image-scoped).
        _presenter.Resize(dipW, dipH, sx, sy);
        if (_presenter.IsViewportArmed || PreviewIsInteractive())
        {
            ApplyPanelResizeTransform((float)(dipW * sx), (float)(dipH * sy));
        }

        RaiseStatus(_presenter.Status);
    }

    private void ScpSmooth_CompositionScaleChanged(SwapChainPanel sender, object args)
    {
        if (_presenter is null || !_hostStarted)
        {
            return;
        }

        var (dipW, dipH, sx, sy) = PanelMetrics();
        if (dipW < 2 || dipH < 2)
        {
            return;
        }

        // ResizeBuffers + preserve zoom/pan (or refit if at fit) — never rebuild pyramid.
        _presenter.Resize(dipW, dipH, sx, sy);
        if (_presenter.IsViewportArmed || PreviewIsInteractive())
        {
            ApplyPanelResizeTransform((float)(dipW * sx), (float)(dipH * sy));
        }

        RaiseStatus(_presenter.Status);
    }

    private bool PreviewIsInteractive() =>
        !_debugMode
        && ImgArmPreview?.Source is not null
        && (_life.ShowsArmPreview || _crossfadeActive || _previewFailed);

    private (int W, int H) PreviewFitSourceSize()
    {
        var layout = _gallery?.LayoutPixelSize;
        return SmoothArmPreview.ResolveFullResSize(
            _storedW,
            _storedH,
            layout?.Width,
            layout?.Height,
            _previewBmpW,
            _previewBmpH);
    }

    /// <summary>
    /// Oriented size used for preview fit/transform. Pending pre-arm R is stored
    /// on <c>_exifOrientation</c> for arm; the upright preview keeps the bitmap aspect.
    /// </summary>
    private (int W, int H) PreviewOrientedSize()
    {
        var (fullW, fullH) = PreviewFitSourceSize();
        var previewUp = ImgArmPreview?.Source is not null
            && (_life.ShowsArmPreview || _crossfadeActive || _previewFailed);
        if (previewUp)
        {
            var sized = SmoothArmPreview.OrientedPreviewSize(
                fullW,
                fullH,
                _probedStorageW,
                _probedStorageH,
                _probedOrientation);
            return SmoothArmPreview.AlignFullResToPreviewAspect(
                sized.Width,
                sized.Height,
                _previewBmpW,
                _previewBmpH);
        }

        var orient = SmoothViewport.ExifOrient.FromExif(_exifOrientation, fullW, fullH);
        return (Math.Max(1, orient.OrientedWidth), Math.Max(1, orient.OrientedHeight));
    }

    private void CnvArmPreviewHost_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (RctArmPreviewClip is null)
        {
            return;
        }

        RctArmPreviewClip.Rect = new Windows.Foundation.Rect(0, 0, e.NewSize.Width, e.NewSize.Height);
    }

    private void SeedPreviewOpeningView()
    {
        if (_gallery is null)
        {
            ApplyFitTransformFromPanel();
            ApplyPendingZoomRestore();
            return;
        }

        switch (_gallery.DisplayScaling)
        {
            case ImageScaling.Actual:
                ApplyFitTransformFromPanel();
                ApplyActualZoom();
                break;
            case ImageScaling.Fill:
                ApplyCoverZoom();
                break;
            default:
                ApplyFitTransformFromPanel();
                break;
        }

        if (_previewViewEstablished)
        {
            ApplyPendingZoomRestore();
        }
    }

    private void SyncArmPreviewTransform()
    {
        if (ImgArmPreview is null || _previewBmpW <= 0 || _previewBmpH <= 0)
        {
            return;
        }

        if (ImgArmPreview.RenderTransform is not CompositeTransform xf)
        {
            xf = new CompositeTransform();
            ImgArmPreview.RenderTransform = xf;
        }

        var (mapW, mapH) = PreviewOrientedSize();
        var (_, _, sx, sy) = PanelMetrics();
        var mapped = SmoothArmPreview.PreviewLetterboxTransform(
            _zoom,
            _tx,
            _ty,
            sx,
            sy,
            mapW,
            mapH,
            _previewBmpW,
            _previewBmpH);
        xf.ScaleX = mapped.ScaleX;
        xf.ScaleY = mapped.ScaleY;
        xf.TranslateX = mapped.TranslateXDip;
        xf.TranslateY = mapped.TranslateYDip;
    }

    private void PublishPreviewZoomChrome()
    {
        var show = SmoothArmPreview.ShowToolbarZoomPercent(
            PreviewIsInteractive() && !_life.IsArmed,
            _zoom,
            _fitZoom);
        PreviewZoomChromeChanged?.Invoke(
            show ? SmoothArmPreview.ToolbarZoomPercent(_zoom) : null,
            show);
    }

    private bool AnimationsEnabled()
    {
        EnsureUiSettings();
        return _animationsEnabled;
    }

    private void UnhookUiSettings()
    {
        if (_uiSettings is not null && _animationsChangedHandler is not null)
        {
            _uiSettings.AnimationsEnabledChanged -= _animationsChangedHandler;
        }

        _animationsChangedHandler = null;
        _uiSettings = null;
    }

    private void EnsureUiSettings()
    {
        if (_uiSettings is not null)
        {
            return;
        }

        try
        {
            _uiSettings = new Windows.UI.ViewManagement.UISettings();
            _animationsEnabled = _uiSettings.AnimationsEnabled;
            _animationsChangedHandler = (_, _) =>
            {
                try
                {
                    _animationsEnabled = _uiSettings?.AnimationsEnabled ?? true;
                }
                catch
                {
                    _animationsEnabled = true;
                }
            };
            _uiSettings.AnimationsEnabledChanged += _animationsChangedHandler;
        }
        catch
        {
            _uiSettings = null;
            _animationsEnabled = true;
        }
    }

    private static double ElapsedMs(long startQpc)
    {
        if (startQpc == 0)
        {
            return 0;
        }

        return (System.Diagnostics.Stopwatch.GetTimestamp() - startQpc) * 1000.0
            / System.Diagnostics.Stopwatch.Frequency;
    }

    private void ResetLoadingChrome()
    {
        _previewShownQpc = 0;
        _loadStartedQpc = 0;
        _indicatorShownQpc = 0;
        _indicatorShown = false;
        _indicatorFadingOut = false;
        _indicatorFadeOutQpc = 0;
        _loadingAnnounced = false;
        _previewFailed = false;
        _crossfadeActive = false;
        _crossfadeStartQpc = 0;
        _pendingArmReveal = false;
        _view.Reset();
        _preArmRotated = false;
        if (BrdSmoothLoadPill is not null)
        {
            BrdSmoothLoadPill.Visibility = Visibility.Collapsed;
            BrdSmoothLoadPill.Opacity = 0;
        }

        if (BrdSmoothLoadError is not null)
        {
            BrdSmoothLoadError.Visibility = Visibility.Collapsed;
        }

        if (RngSmoothLoad is not null)
        {
            RngSmoothLoad.IsActive = false;
        }

        SetStageBusy(false);
        PublishPreviewZoomChrome();
    }

    private void SetStageBusy(bool busy)
    {
        if (GrdSmoothStillRoot is null)
        {
            return;
        }

        AutomationProperties.SetItemStatus(GrdSmoothStillRoot, busy ? "Busy" : "");
    }

    private void AnnounceLoading(string text)
    {
        if (BrdSmoothLoadPill is null)
        {
            return;
        }

        AutomationProperties.SetName(BrdSmoothLoadPill, text);
        var peer = FrameworkElementAutomationPeer.FromElement(BrdSmoothLoadPill)
            ?? FrameworkElementAutomationPeer.CreatePeerForElement(BrdSmoothLoadPill);
        peer?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    private void TickLoadingChrome()
    {
        if (_debugMode || BrdSmoothLoadPill is null)
        {
            return;
        }

        if (_previewFailed)
        {
            return;
        }

        var loading = _life.ShowsArmPreview && !_life.IsArmed && _loadStartedQpc != 0;
        if (!loading && !_indicatorShown && !_indicatorFadingOut)
        {
            return;
        }

        var ready = _life.IsArmed || _pendingArmReveal;
        if (!_indicatorShown
            && !_indicatorFadingOut
            && loading
            && SmoothArmPreview.ShouldRevealLoadingPill(ElapsedMs(_loadStartedQpc), ready, _previewFailed))
        {
            _indicatorShown = true;
            _indicatorShownQpc = System.Diagnostics.Stopwatch.GetTimestamp();
            BrdSmoothLoadPill.Visibility = Visibility.Visible;
            BrdSmoothLoadPill.Opacity = 0;
            RngSmoothLoad.IsActive = AnimationsEnabled();
            if (!_loadingAnnounced)
            {
                _loadingAnnounced = true;
                AnnounceLoading("Loading full quality.");
            }
        }

        if (_indicatorShown && !_indicatorFadingOut)
        {
            var shownFor = ElapsedMs(_indicatorShownQpc);
            var fadeIn = AnimationsEnabled() ? SmoothArmPreview.FadeInMs : 0;
            BrdSmoothLoadPill.Opacity = fadeIn <= 0
                ? 1
                : Math.Clamp(shownFor / fadeIn, 0, 1);
            // Full opacity during zoom/pan — do not follow HUD rest fade.
            if (shownFor >= fadeIn)
            {
                BrdSmoothLoadPill.Opacity = 1;
            }
        }

        if (_indicatorShown
            && !_indicatorFadingOut
            && ready
            && SmoothArmPreview.MayFinishIndicatorHide(
                _indicatorShown,
                ElapsedMs(_indicatorShownQpc),
                ready,
                fadingOut: false))
        {
            _indicatorFadingOut = true;
            _indicatorFadeOutQpc = System.Diagnostics.Stopwatch.GetTimestamp();
        }

        if (_indicatorFadingOut)
        {
            var fadeOut = AnimationsEnabled() ? SmoothArmPreview.FadeOutMs : 0;
            var t = fadeOut <= 0 ? 1 : Math.Clamp(ElapsedMs(_indicatorFadeOutQpc) / fadeOut, 0, 1);
            BrdSmoothLoadPill.Opacity = 1 - t;
            if (t >= 1)
            {
                _indicatorShown = false;
                _indicatorFadingOut = false;
                BrdSmoothLoadPill.Visibility = Visibility.Collapsed;
                BrdSmoothLoadPill.Opacity = 0;
                RngSmoothLoad.IsActive = false;
            }
        }

        if (_pendingArmReveal && _presenter is not null)
        {
            TryRevealArmedViewport(_presenter);
        }
    }

    private void LogSmallViewportArm(SmoothDiligentPresenter presenter, string stage)
    {
        var (dipW, dipH, _, _) = PanelMetrics();
        if (dipW > 640 || dipH > 420)
        {
            return;
        }

        SmoothPresenterLog.AppendNote(
            CatalogStore.DataDir(),
            (stage == "MarkArmed"
                ? $"smooth_life MarkArmed phase={_life.ViewportPhase} path={_sourcePath}"
                : $"smooth_life arm phase={_life.ViewportPhase} path={_sourcePath}")
            + $" panel={dipW.ToString("F0", CultureInfo.InvariantCulture)}x{dipH.ToString("F0", CultureInfo.InvariantCulture)}"
            + $" zoom={_zoom.ToString("G6", CultureInfo.InvariantCulture)}"
            + $" previewVisible={ImgArmPreview?.Visibility} previewOpacity={ImgArmPreview?.Opacity.ToString("G4", CultureInfo.InvariantCulture)}"
            + $" TILES {presenter.TileStatus}");
    }

    private void TryRevealArmedViewport(SmoothDiligentPresenter presenter)
    {
        if (!_pendingArmReveal || !presenter.IsViewportArmed)
        {
            return;
        }

        if (!SmoothArmPreview.MayStartCrossfade(
                _indicatorShown,
                ElapsedMs(_indicatorShownQpc),
                smoothReady: true))
        {
            return;
        }

        _pendingArmReveal = false;
        ApplyLifecycle((
            SmoothStillLifecycle.MarkArmed(_life),
            SmoothStillLifecycleEffect.None));
        SmoothPresenterLog.AppendNote(
            CatalogStore.DataDir(),
            $"smooth_life MarkArmed phase={_life.ViewportPhase} path={_sourcePath}");
        if (_presenter is not null)
        {
            LogSmallViewportArm(_presenter, "MarkArmed");
        }

        _crossfadeActive = true;
        _crossfadeStartQpc = System.Diagnostics.Stopwatch.GetTimestamp();
        // Keep the armed swap-chain opaque so the letterbox never dips through black.
        HostSmooth.Opacity = SmoothArmPreview.HostOpacityDuringPreviewFade();
        ImgArmPreview.Opacity = 1;
        SetArmPreviewVisible(ImgArmPreview.Source is not null);
        BrdSmoothLoadError.Visibility = Visibility.Collapsed;
        _previewFailed = false;
        SyncArmedStageChrome();
    }

    private void TickArmPreviewCrossfade()
    {
        if (!_crossfadeActive)
        {
            return;
        }

        var duration = SmoothArmPreview.CrossfadeDurationMs(AnimationsEnabled());
        var t = duration <= 0 ? 1 : Math.Clamp(ElapsedMs(_crossfadeStartQpc) / duration, 0, 1);
        // Ease similar to cubic-bezier(0.1, 0.9, 0.2, 1): fast-out.
        var eased = 1 - Math.Pow(1 - t, 3);
        HostSmooth.Opacity = SmoothArmPreview.HostOpacityDuringPreviewFade();
        ImgArmPreview.Opacity = 1 - eased;
        SyncArmPreviewTransform();
        if (t >= 1)
        {
            _crossfadeActive = false;
            HostSmooth.Opacity = SmoothArmPreview.HostOpacityDuringPreviewFade();
            ImgArmPreview.Opacity = 1;
            SetArmPreviewVisible(false);
            if (CnvArmPreviewHost is not null)
            {
                Canvas.SetZIndex(CnvArmPreviewHost, 0);
            }
            SetStageBusy(false);
            if (_loadingAnnounced)
            {
                AnnounceLoading("Full quality ready.");
            }

            PublishPreviewZoomChrome();
            SyncZoomHudChrome();
        }
    }

    private void ShowPreviewLoadFailure()
    {
        // Idempotent — no LiveRegion spam when re-entered for the same failure (B1).
        if (_previewFailed
            && BrdSmoothLoadError is not null
            && BrdSmoothLoadError.Visibility == Visibility.Visible)
        {
            return;
        }

        _previewFailed = true;
        _pendingArmReveal = false;
        _indicatorShown = false;
        _indicatorFadingOut = false;
        if (BrdSmoothLoadPill is not null)
        {
            BrdSmoothLoadPill.Visibility = Visibility.Collapsed;
            BrdSmoothLoadPill.Opacity = 0;
            RngSmoothLoad.IsActive = false;
        }

        if (BrdSmoothLoadError is not null)
        {
            BrdSmoothLoadError.Visibility = Visibility.Visible;
            AutomationProperties.SetName(BrdSmoothLoadError, "Couldn't load full quality.");
            var peer = FrameworkElementAutomationPeer.FromElement(BrdSmoothLoadError)
                ?? FrameworkElementAutomationPeer.CreatePeerForElement(BrdSmoothLoadError);
            peer?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }

        SetStageBusy(false);
        SyncArmedStageChrome();
    }

    private void BtnSmoothLoadRetry_Click(object sender, RoutedEventArgs e)
    {
        if (_gallery is null)
        {
            return;
        }

        _previewFailed = false;
        if (BrdSmoothLoadError is not null)
        {
            BrdSmoothLoadError.Visibility = Visibility.Collapsed;
        }

        _indicatorShown = false;
        _indicatorFadingOut = false;
        _loadingAnnounced = false;
        _previewShownQpc = System.Diagnostics.Stopwatch.GetTimestamp();
        _loadStartedQpc = _previewShownQpc;
        _armingReloadCount = 0;
        ApplyLifecycle((
            SmoothStillLifecycle.BeginArming(_life),
            SmoothStillLifecycleEffect.None));
        SetStageBusy(true);
        var epoch = Interlocked.Increment(ref _bindEpoch);
        EnsureSession();
        _ = StartGalleryLoadAsync(epoch);
    }

    private (double DipW, double DipH, float Sx, float Sy) PanelMetrics()
    {
        var dipW = ScpSmooth.ActualWidth;
        var dipH = ScpSmooth.ActualHeight;

        var sx = ScpSmooth.CompositionScaleX;
        var sy = ScpSmooth.CompositionScaleY;
        if (sx <= 0)
        {
            sx = (float)(XamlRoot?.RasterizationScale ?? 1.0);
        }

        if (sy <= 0)
        {
            sy = sx;
        }

        return (dipW, dipH, sx, sy);
    }
}
