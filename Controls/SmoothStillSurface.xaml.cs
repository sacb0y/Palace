using System.ComponentModel;
using System.Globalization;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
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
    private bool _poolReady;
    private int _deviceLostRetryCount;
    private long _nextRecreateDueQpc;
    private bool _gpuUnavailable;
    private bool _sessionArmed;

    private float _zoom = 1f;
    private float _tx;
    private float _ty;
    private float _targetZoom = 1f;
    private float _fitZoom = 1f;
    private bool _panning;
    private bool _pinching;
    private uint? _panPointerId;
    private float _lastPanX;
    private float _lastPanY;
    private bool _transformDirty;
    private bool _panSnapApplied = true;
    private float _panelDevW = 1f;
    private float _panelDevH = 1f;
    private int _exifOrientation = 1;
    private int _storedW = 1;
    private int _storedH = 1;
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

    /// <summary>Debug / status line for the SmoothPresenterWindow shell.</summary>
    public event Action<string>? StatusChanged;

    public event Action<string>? TilesChanged;

    private SwapChainPanel ScpSmooth => HostSmooth.Panel;

    public SmoothStillSurface()
    {
        InitializeComponent();
        Loaded += SmoothStillSurface_Loaded;
        Unloaded += SmoothStillSurface_Unloaded;
        ActualThemeChanged += (_, _) => ApplyHudTheme();
    }

    private void SmoothStillSurface_Loaded(object sender, RoutedEventArgs e)
    {
        HookSmoothPanel();
        ApplyHudTheme();
        if (!_sessionArmed && ViewerSettings.SmoothPresenterEnabled)
        {
            EnsureSession();
        }
    }

    private void SmoothStillSurface_Unloaded(object sender, RoutedEventArgs e)
    {
        UnhookSmoothPanel();
        TearDownSession();
    }

    /// <summary>
    /// Bind the current gallery still. Null or non-image clears the stage.
    /// GIF stays on legacy <see cref="GalleryStillSurface"/>.
    /// </summary>
    public void Bind(GalleryViewModel? gallery)
    {
        if (_gallery is not null)
        {
            _gallery.PropertyChanged -= Gallery_PropertyChanged;
        }

        _gallery = gallery;
        var epoch = Interlocked.Increment(ref _bindEpoch);
        if (gallery is null
            || !SmoothStillGate.ShouldHostStill(
                ViewerSettings.SmoothPresenterEnabled,
                gallery.Surface,
                gallery.CurrentKind))
        {
            TearDownSession();
            Visibility = Visibility.Collapsed;
            return;
        }

        Visibility = Visibility.Visible;
        gallery.PropertyChanged += Gallery_PropertyChanged;
        EnsureSession();
        _ = LoadGalleryPathAsync(epoch);
    }

    private void Gallery_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(GalleryViewModel.StillRevision)
            or nameof(GalleryViewModel.CurrentPath)
            or nameof(GalleryViewModel.Surface)
            or nameof(GalleryViewModel.CurrentKind))
        {
            var epoch = Interlocked.Increment(ref _bindEpoch);
            if (_gallery is null
                || !SmoothStillGate.ShouldHostStill(
                    ViewerSettings.SmoothPresenterEnabled,
                    _gallery.Surface,
                    _gallery.CurrentKind))
            {
                TearDownSession();
                Visibility = Visibility.Collapsed;
                return;
            }

            Visibility = Visibility.Visible;
            _ = LoadGalleryPathAsync(epoch);
            return;
        }

        if (e.PropertyName is nameof(GalleryViewModel.Scaling)
            or nameof(GalleryViewModel.DisplayScaling))
        {
            ApplyGalleryScaling();
        }
    }

    /// <summary>Gallery toolbar Fit / 1:1 / Fill → Smooth viewport.</summary>
    public void ApplyGalleryScaling()
    {
        if (_gallery is null || _presenter is null || !_hostStarted)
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
    }

    private void RaiseStatus(string text) => StatusChanged?.Invoke(text);

    private void RaiseTiles(string text) => TilesChanged?.Invoke(text);

    private void ApplyHudTheme()
    {
        var light = ActualTheme == ElementTheme.Light;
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
    }

    private void EnsureSession()
    {
        if (_sessionArmed)
        {
            return;
        }

        SmoothSourceAppLoad.Register();
        var dataDir = CatalogStore.DataDir();
        _workingDecode = new SmoothWorkingDecode();
        _presenter = new SmoothDiligentPresenter(HostSmooth, dataDir);
        _sessionArmed = true;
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
                RaiseStatus(_presenter.Status);
                return;
            }

            TickTransformEase();
            TickZoomHud();

            if (_gpuUnavailable)
            {
                RaiseStatus(SmoothDeviceLostRecreatePolicy.ExhaustedMessage);
                return;
            }

            if (_presenter.Lifecycle.NeedsRecreate)
            {
                HandleNeedsRecreate();
            }
            else
            {
                if (_transformDirty)
                {
                    _presenter.SetViewportTransform(_zoom, _tx, _ty);
                    _transformDirty = false;
                }

                _ = _presenter.Tick();
            }

            RaiseStatus(_presenter.Status);
            if (_poolReady && _tiles is not null && !_gpuUnavailable)
            {
                RaiseTiles(TilesStatusLine() + " · " + _presenter.TileStatus);
            }
        };
        _timer.Start();
    }


    private async Task LoadGalleryPathAsync(int epoch)
    {
        if (_workingDecode is null || _gallery?.CurrentPath is null)
        {
            return;
        }

        RaiseTiles("decoding Working…");
        _sourcePath = _gallery.CurrentPath;
        try
        {
            var (decoded, fatal) = await DecodeFileSourceAsync(_sourcePath);
            if (epoch != _bindEpoch || fatal)
            {
                return;
            }

            if (decoded is null)
            {
                RaiseTiles("Working decode failed: " + Path.GetFileName(_sourcePath));
                return;
            }

            await ApplyWorkingResultAsync(decoded);
            ApplyGalleryScaling();
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            RaiseTiles("Working decode error: " + ex.Message);
        }
    }

    private void TearDownSession()
    {
        _buildCts?.Cancel();
        _workingDecode?.Cancel();
        _timer?.Stop();
        _timer = null;
        _presenter?.Dispose();
        _presenter = null;
        _tiles = null;
        _working = null;
        _workingDecode = null;
        _hostStarted = false;
        _poolReady = false;
        _sessionArmed = false;
        _gpuUnavailable = false;
        _deviceLostRetryCount = 0;
        ClearGestureStateAfterDeviceLost();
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
    }

    private void ApplyCoverZoom()
    {
        if (_presenter is null || !_presenter.IsViewportArmed)
        {
            return;
        }

        var (dipW, dipH, sx, sy) = PanelMetrics();
        var panelW = (float)(dipW * sx);
        var panelH = (float)(dipH * sy);
        var cover = SmoothViewportArmPolicy.CoverCentered(
            panelW,
            panelH,
            _presenter.OrientedWidth,
            _presenter.OrientedHeight);
        _fitZoom = cover.FitZoom;
        _zoom = cover.Zoom;
        _targetZoom = cover.Zoom;
        _tx = cover.Tx;
        _ty = cover.Ty;
        _transformDirty = true;
        _panSnapApplied = false;
        NotifyHudActivity(gestureEnded: true);
        SyncZoomHudChrome();
    }

    private async Task<(SmoothWorkingDecodeResult? Result, bool Fatal)> DecodeFileSourceAsync(
        string path)
    {
        if (_workingDecode is null)
        {
            return (null, true);
        }

        var name = Path.GetFileName(path);
        var size = await SmoothWicStripDecode.TryGetSizeAndOrientationAsync(path);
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
                    // Same CatalogStore.DataDir() as ImageStats / DisplayTarget notes
                    // (Wimbly: not raw PALACE_DATA_DIR env — Studio scrapes one log).
                    SmoothPresenterLog.AppendNote(
                        CatalogStore.DataDir(),
                        $"strip-file begin {name} {s.Width}x{s.Height} orient={_exifOrientation}");
                    var peakBefore = Environment.WorkingSet;
                    var strip = await SmoothWicStripDecode.DecodeFileStripAsync(
                        _workingDecode, path);
                    var peakAfter = Environment.WorkingSet;
                    SmoothPresenterLog.AppendNote(
                        CatalogStore.DataDir(),
                        $"strip-file end {name} peakPrivateBytes={Math.Max(peakBefore, peakAfter)} "
                        + $"budgetFloatBytes={(long)s.Width * s.Height * 8}");
                    if (strip is null)
                    {
                        RaiseTiles("WIC strip decode failed: " + name);
                        return (null, true);
                    }

                    return (strip, false);

                case SmoothWorkingDecode.WorkingRoute.UnsupportedOverBudget:
                    RaiseTiles("Working decode strip not available for over-budget format: " + name);
                    return (null, true);

                case SmoothWorkingDecode.WorkingRoute.WithinBudget:
                default:
                    break;
            }
        }
        else if (!SmoothWorkingDecode.IsStripCapablePath(path))
        {
            // Non-WIC formats: probe via full load path; DecodeCore null = over budget.
        }
        else
        {
            // Strip-capable but size probe failed — try full path; may still error.
        }

        RaiseTiles("DecodePathAsync " + name + "…");
        var result = await _workingDecode.DecodePathAsync(
            path,
            SmoothSourceLoad.LoaderForPath(path));
        if (result is null)
        {
            // Over-budget non-strip (or decode failure).
            if (!SmoothWorkingDecode.IsStripCapablePath(path))
            {
                RaiseTiles("Working decode strip not available for over-budget format: " + name);
            }
            else
            {
                RaiseTiles("Working decode failed or over the 64MP float budget: " + name);
            }

            return (null, true);
        }

        return (result, false);
    }

    private Task ApplyWorkingResultAsync(SmoothWorkingDecodeResult result)
    {
        _working = result;
        _storedW = result.Width;
        _storedH = result.Height;
        if (_tiles is null
            || _tiles.FullWidth != result.Width
            || _tiles.FullHeight != result.Height)
        {
            _tiles = new SmoothTileSession(result.Width, result.Height);
            _poolReady = false;
            if (_presenter is not null && _hostStarted
                && _presenter.TryPrepareV1TilePool(_tiles))
            {
                _poolReady = true;
            }
        }

        ApplyOrientationToPresenter();
        // Studio A/B scrapes note=ImageStats from the frame log (strip + normal).
        SmoothPresenterLog.AppendImageStats(CatalogStore.DataDir(), result.Stats);
        RaiseTiles($"Working {result.Width}x{result.Height} gen={result.Generation} orient={_exifOrientation} — building pyramid…");
        if (_poolReady)
        {
            StartBackgroundPyramid();
        }

        return Task.CompletedTask;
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
        _poolReady = false;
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
            _poolReady = true;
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

        if (!_presenter.TryStart(dipW, dipH, sx, sy))
        {
            RaiseStatus(_presenter.Status);
            return;
        }

        _hostStarted = true;
        RaiseStatus(_presenter.Status);

        if (_tiles is not null && _presenter.TryPrepareV1TilePool(_tiles))
        {
            _poolReady = true;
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
        else
        {
            RaiseTiles(_presenter.TileStatus);
        }
    }

    private void StartBackgroundPyramid()
    {
        if (_tiles is null || _presenter is null || !_poolReady || _working is null)
        {
            return;
        }

        if (_buildTask is not null && !_buildTask.IsCompleted)
        {
            return;
        }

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
                        RaiseTiles("tile build failed: " + (t.Exception?.GetBaseException().Message ?? "error"));
                        return;
                    }

                    if (t.IsCanceled)
                    {
                        return;
                    }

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
        if (!ViewerSettings.SmoothPresenterEnabled)
        {
            return;
        }

        ApplyOrientationToPresenter();
        ApplyFitTransformFromPanel();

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
        var packed = SmoothToneGpu.FromStats(working.Stats, display);
        _ = presenter.TryArmV2Viewport(_zoom, _tx, _ty, packed.ToneCb, packed.LutSamples);
    }

    /// <summary>
    /// Oriented fit + centered pan → <see cref="SmoothDiligentPresenter.SetViewportTransform"/>.
    /// Never re-arms tone/LUT.
    /// </summary>
    private void ApplyFitTransformFromPanel()
    {
        if (_presenter is null)
        {
            return;
        }

        ApplyOrientationToPresenter();
        var orient = SmoothViewport.ExifOrient.FromExif(_exifOrientation, _storedW, _storedH);
        var (dipW, dipH, sx, sy) = PanelMetrics();
        var panelW = (float)(dipW * sx);
        var panelH = (float)(dipH * sy);
        var fit = SmoothViewportArmPolicy.FitCentered(
            panelW, panelH, orient.OrientedWidth, orient.OrientedHeight);
        _fitZoom = fit.FitZoom;
        _zoom = fit.Zoom;
        _targetZoom = fit.Zoom;
        _tx = fit.Tx;
        _ty = fit.Ty;
        _panelDevW = panelW;
        _panelDevH = panelH;
        _presenter.SetViewportTransform(_zoom, _tx, _ty);
        _transformDirty = false;
    }

    /// <summary>
    /// SizeChanged while armed: refit only when at fit; else keep zoom/pan about
    /// the image point under the old panel center (Wimbly blocker on tip 8356b5d).
    /// </summary>
    private void ApplyPanelResizeTransform(float newPanelW, float newPanelH)
    {
        if (_presenter is null)
        {
            return;
        }

        ApplyOrientationToPresenter();
        var orient = SmoothViewport.ExifOrient.FromExif(_exifOrientation, _storedW, _storedH);
        var next = SmoothViewportArmPolicy.AfterPanelResize(
            _panelDevW,
            _panelDevH,
            newPanelW,
            newPanelH,
            _zoom,
            _targetZoom,
            _tx,
            _ty,
            _fitZoom,
            orient.OrientedWidth,
            orient.OrientedHeight);
        _fitZoom = next.FitZoom;
        _zoom = next.Zoom;
        _targetZoom = next.Zoom;
        _tx = next.Tx;
        _ty = next.Ty;
        _panelDevW = newPanelW;
        _panelDevH = newPanelH;
        _presenter.SetViewportTransform(_zoom, _tx, _ty);
        _transformDirty = false;
    }

    private void ApplyFitZoom()
    {
        if (_presenter is null || !_hostStarted)
        {
            return;
        }

        MarkHudGestureStart();
        ApplyFitTransformFromPanel();
        NotifyHudActivity(gestureEnded: true);
        SyncZoomHudChrome();
    }

    private void ApplyActualZoom()
    {
        if (_presenter is null || !_hostStarted)
        {
            return;
        }

        MarkHudGestureStart();
        var (_, _, sx, sy) = PanelMetrics();
        var panelW = (float)(ScpSmooth.ActualWidth * sx);
        var panelH = (float)(ScpSmooth.ActualHeight * sy);
        var aboutX = panelW * 0.5f;
        var aboutY = panelH * 0.5f;
        var next = SmoothViewport.ZoomAbout(_zoom, _tx, _ty, SmoothZoomHud.ActualZoom, aboutX, aboutY);
        _zoom = next.Zoom;
        _targetZoom = next.Zoom;
        _tx = next.Tx;
        _ty = next.Ty;
        _presenter.SetViewportTransform(_zoom, _tx, _ty);
        _transformDirty = false;
        _panSnapApplied = false;
        NotifyHudActivity(gestureEnded: true);
        SyncZoomHudChrome();
    }

    private void TogglePixelGrid()
    {
        _pixelGridArmed = !_pixelGridArmed;
        _presenter?.SetPixelGridArmed(_pixelGridArmed);
        SyncZoomHudChrome();
        _hudFade.NotifyActivity();
    }

    private void NudgeZoom(bool inward)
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
        var displayZoom = _zoom;
        TxtZoomHudPercent.Text = SmoothZoomHud.FormatPercent(displayZoom);

        var atFit = SmoothZoomHud.IsAtFit(displayZoom, _fitZoom);
        var atActual = SmoothZoomHud.IsAtActual(displayZoom);
        BtnZoomHudFit.IsChecked = atFit;
        BtnZoomHudActual.IsChecked = atActual;
        BtnZoomHudGrid.IsChecked = _pixelGridArmed;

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

    private void RotateView(bool clockwise)
    {
        _exifOrientation = SmoothViewport.ExifOrient.Rotate90(_exifOrientation, clockwise);
        // Before arm / during build: store orientation only. ArmV2Viewport at build
        // completion applies SetOrientation + fit. Never re-arm tone/LUT on rotate.
        if (_presenter is null
            || !SmoothViewportArmPolicy.MayApplyRotateTransform(
                _presenter.IsViewportArmed,
                _presenter.PyramidBuildRunning))
        {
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
        if (_presenter is null || !_hostStarted)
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

        // Touch pinch/pan owns the gesture — drop any Mouse/Pen pointer pan.
        EndPointerPanClean();
        _pinching = true;
        _panSnapApplied = false;
        e.Handled = true;
    }

    private void ScpSmooth_ManipulationDelta(object sender, ManipulationDeltaRoutedEventArgs e)
    {
        // Touch only (incl. 2→1 finger: remaining contact keeps panning here).
        if (e.PointerDeviceType != PointerDeviceType.Touch
            || _presenter is null
            || !_hostStarted
            || e.IsInertial)
        {
            return;
        }

        var (_, _, sx, sy) = PanelMetrics();
        var cx = (float)(e.Position.X * sx);
        var cy = (float)(e.Position.Y * sy);
        var scale = e.Delta.Scale <= 0 ? 1f : (float)e.Delta.Scale;
        var dx = (float)(e.Delta.Translation.X * sx);
        var dy = (float)(e.Delta.Translation.Y * sy);
        // Scale about centroid, then T += Translation×scale. Do not touch _lastPan
        // (pointer pan is Mouse/Pen only — Isiac two-finger fly-off).
        var next = SmoothViewport.ManipulationScaleTranslate(
            _zoom, _tx, _ty, scale, cx, cy, dx, dy, _fitZoom);
        MarkHudGestureStart();
        _zoom = next.Zoom;
        _targetZoom = next.Zoom;
        _tx = next.Tx;
        _ty = next.Ty;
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

        _pinching = false;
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
            return;
        }

        // ResizeBuffers only — never StartBackgroundPyramid (image-scoped).
        _presenter.Resize(dipW, dipH, sx, sy);
        if (_presenter.IsViewportArmed)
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
        if (_presenter.IsViewportArmed)
        {
            ApplyPanelResizeTransform((float)(dipW * sx), (float)(dipH * sy));
        }

        RaiseStatus(_presenter.Status);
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
