using System.Diagnostics;
using System.Runtime.InteropServices.WindowsRuntime;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.UI.Core;
using Palace.Controls;
using Palace.Helpers;
using Palace.Models;
using Palace.Services;
using Palace.ViewModels;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage;
using Windows.System;

namespace Palace.Pages;

public sealed partial class LibraryPage : Page
{
    // ViewerSurfaceHost owns Still / Video / Mesh (D6); keep call-site names.
    private GalleryStillSurface SrfOverlayStill => SrfViewer.Still;
    private MediaPlayerElement MpeOverlay => SrfViewer.Player;

    /// <summary>
    /// True when Details is open and the card is not collapsed beside Materials.
    /// Previous margin and Details focus use this, not ShowDetails alone.
    /// </summary>
    public bool OverlayDetailsChromeVisible { get; private set; }

    private GalleryViewModel? _hookedOverlay;
    private int _mosaicGeneration;
    private bool _thumbsMayUpgrade;
    /// <summary>
    /// True after the first Loaded body has run (Doktor lifetime follow-up name).
    /// NavigationCacheMode reuse takes the early branch once this is set.
    /// </summary>
    private bool _firstLoadCompleted;
    /// <summary>
    /// One-time GrdAssets routed handlers (DoubleTapped / KeyDown / Range*).
    /// NavigationCacheMode=Required keeps the page — must survive Unloaded during
    /// first-load awaits and be reachable from the reuse Loaded branch.
    /// </summary>
    private bool _gridHandlersAdded;
    private bool _scrollHooked;
    private bool _planQueued;
    private string _planReason = "realize";
    private long _lastPlanLogMs;
    /// <summary>Focus GrdAssets after folder/breadcrumb/header nav so ItemsView arrows work.</summary>
    private bool _focusMosaicAfterNav;
    /// <summary>Last mosaic width that scheduled a resize thumb plan (WidthEpsilon gate).</summary>
    private double _lastThumbPlanHostWidth;
    private readonly HashSet<TileMoreReveal> _tileMoreReveals = new();
    private ScrollViewer? _mosaicScrollViewer;
    private ScrollView? _mosaicScrollView;
    private AssetItem? _stickySection;
    private double _restoreScrollOffset;
    private bool _restoreScrollPending;
    private GpuMosaicAnchor _sectionToggleGpuAnchor;
    private bool _sectionToggleGpuAnchorValid;
    private readonly ThumbLoadQueue _thumbQueue = new(
        ThumbScheduler.EffectiveConcurrencyCap(Environment.ProcessorCount));
    private readonly ThumbMemoryCache<ImageSource> _thumbMemory = new(256);
    private int _previewEpoch;
    private CancellationTokenSource? _previewCts;
    private readonly Dictionary<string, CancellationTokenSource> _thumbJobs = new(StringComparer.Ordinal);
    private readonly HashSet<string> _thumbSkipped = new(StringComparer.Ordinal);
    private readonly Dictionary<Image, AssetItem> _realizedTiles = [];
    private readonly Dictionary<Image, long> _tileTagCallbacks = [];
    private bool _suppressBrowseChrome;
    /// <summary>Short-lived suppress for mode/range/header Select churn (not section toggle).</summary>
    private bool _suppressMosaicSelection;
    /// <summary>
    /// Ctrl/Shift modifier click: keep <see cref="_suppressMosaicSelection"/> through
    /// ItemsView's PointerReleased Multiple toggle (one dispatcher turn is too early).
    /// </summary>
    private uint? _modifierSuppressPointerId;
    /// <summary>Last allocated mosaic width — HostWidth ceiling.</summary>
    private double _allocatedMosaicWidth;
    /// <summary>Preview reducer + 0.3.12 toggle / overlay / pin.</summary>
    private PreviewPaneState _previewPane = PreviewPane.Initial;
    private PaneMode _previewPaneMode = PaneMode.Hidden;
    /// <summary>
    /// Last measurement-driven Library toolbar park set (Add to room → … → Review)
    /// for expand hysteresis in <see cref="UpdateLibraryToolbarOverflow"/>.
    /// </summary>
    private bool[]? _libraryToolbarParked;
    private bool _libraryToolbarDeleteRejectedIconOnly;
    private bool _libraryToolbarOverflowBusy;
    private NavigationView? _shellNav;
    private Frame? _shellContentFrame;
    private bool _shellNavHooked;
    private bool _libraryLayoutHooked;
    private XamlRoot? _libraryLayoutXamlRoot;
    private readonly LibraryLayoutRefreshGate _libraryLayoutRefreshGate = new();
    private bool _libraryLayoutRefreshQueued;
    /// <summary>
    /// Section collapse republish depth + generation. Separate from
    /// <see cref="_suppressMosaicSelection"/> so TglSelectMode / range / header
    /// finally blocks cannot clear the toggle guard mid-rebuild.
    /// </summary>
    private readonly SectionToggleGuard _sectionToggleGuard = new();
    /// <summary>Epoch armed for the current section-toggle scroll restore.</summary>
    private int _sectionToggleRestoreEpoch;
    /// <summary>
    /// Header path to focus after republish; applied in Ended under selection
    /// suppress so ItemsView.Select cannot wipe expand-restored selection.
    /// </summary>
    private string? _sectionToggleFocusPath;
    private VirtualKey _mosaicArrow;
    private Border? _pagerChipOld;
    private TextBlock? _pagerChipOldTitle;
    private TextBlock? _pagerChipOldPos;
    private Border? _pagerChipNew;
    private TextBlock? _pagerChipNewTitle;
    private TextBlock? _pagerChipNewPos;
    private long _headerGestureAtMs = -1;
    private RangeSelectSession? _rangeSelect;
    /// <summary>ItemContainer pre-armed for mouse DnD (hover); null when touch-safe.</summary>
    private ItemContainer? _canDragArmed;
    private long _rangePressMs;
    private Windows.Foundation.Point _rangePressPoint;
    private uint _rangePointerId;
    private Pointer? _rangePointer;
    private bool _rangeCaptured;
    private bool _rangeConsumedTap;
    private int _rangeConsumedFrom;
    private int _rangeConsumedTo;
    private ViewerOverlayAutoHide? _viewerOverlayAutoHide;

    public LibraryViewModel ViewModel => AppServices.Library;

    public LibraryPage()
    {
        _suppressBrowseChrome = true;
        InitializeComponent();
        SyncBrowseChromeFromViewModel();
        _suppressBrowseChrome = false;
        ViewModel.RequestOrganizeChoice = AskOrganizeChoiceAsync;
        ViewModel.RequestConfirm = AskConfirmAsync;
        ViewModel.RequestDeleteRejected = AskDeleteRejectedAsync;
        ViewModel.RequestPickRoom = AskRoomAsync;
        ViewModel.RequestPickMoveDestination = AskMoveDestinationAsync;
        ViewModel.RequestFocusAssignTag = () =>
            DispatcherQueue.TryEnqueue(FocusAddTagsBox);
        ViewModel.RequestOpenAssignPanel = () =>
            DispatcherQueue.TryEnqueue(FocusAddTagsBox);
        ViewModel.RequestRemoveTagsDialog = AskRemoveTagsAsync;
        ViewModel.RequestChipRemoveConfirm = AskChipRemoveConfirmAsync;
        ViewModel.RequestBarRemoveConfirm = AskBarRemoveConfirmAsync;
        ViewModel.RequestRestoreMosaicSelection = () =>
            DispatcherQueue.TryEnqueue(RestoreMosaicSelectionHighlights);
        ViewModel.RequestOpenGalleryWindow = OpenGalleryWindowFromLibrary;
        ViewModel.BeforeMeshInlineOpen = GalleryWindow.CloseAllMeshWindows;
        // Still gestures hooked from Loaded (both first-load and Settings return) —
        // avoid ctor + Loaded double-subscribe on first entry.
        // Same ContextFlyout for long-press, right-click, and … (Select is a menu item).
        SrfOverlayStill.ContextFlyout = FlyOverlayAsset;
        MpeOverlay.ContextFlyout = FlyOverlayAsset;
        MpeOverlay.IsDoubleTapEnabled = true;
        MpeOverlay.DoubleTapped -= GalleryOverlayVideo_DoubleTapped;
        MpeOverlay.DoubleTapped += GalleryOverlayVideo_DoubleTapped;
        _videoBrowseSwipe = new VideoBrowseSwipeBinder(
            MpeOverlay,
            VideoBrowseSwipeAllowedNow,
            OnOverlayReviewSwipe,
            isReviewMode: () => ViewModel.IsReviewMode,
            onLeavePlaying: () =>
            {
                // Spec: leave pauses + saves position (Pause keeps PlaybackSession.Position).
                // Visual video pager is deferred (docs/specs/swipe-nav.md §6) — when that
                // lands, pause + save here before the still pager takes over.
            });
        _videoBrowseSwipe.Hook();
        PerformanceSettings.Changed += PerformanceSettings_Changed;
        ViewModel.MosaicReset = OnMosaicReset;
        ViewModel.MosaicChunkAppended = OnMosaicChunkAppended;
        ViewModel.SectionToggleStarting = OnSectionToggleStarting;
        ViewModel.SectionToggleEpochArmed = OnSectionToggleEpochArmed;
        ViewModel.MosaicRestoreReady = OnMosaicRestoreReady;
        ViewModel.SectionToggleEnded = OnSectionToggleEnded;
        ViewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(LibraryViewModel.PreviewPath) or nameof(LibraryViewModel.IsVideoPreview) or nameof(LibraryViewModel.IsImagePreview))
            {
                UpdatePreview();
            }

            if (e.PropertyName is nameof(LibraryViewModel.MosaicRowHeight)
                or nameof(LibraryViewModel.FlattenSubfolders)
                or nameof(LibraryViewModel.ShowFolderSectionsChrome))
            {
                InvalidateMosaicLayout();
                UpdateStickyFolderHeader();
                RefreshMosaicToolbarOverflow();
            }

            if (e.PropertyName is nameof(LibraryViewModel.OverlayGallery) or nameof(LibraryViewModel.IsGalleryOverlayOpen))
            {
                HookOverlayGallery();
                UpdateOverlayMedia();
                SyncViewerOverlayAutoHide();
                SyncOverlayToolbarMaxWidth();
                if (ViewModel.IsGalleryOverlayOpen)
                {
                    RequestGalleryOverlayFocus();
                }
            }

            if (e.PropertyName is nameof(LibraryViewModel.IsReviewMode))
            {
                SrfOverlayStill.IsReviewMode = ViewModel.IsReviewMode;
            }

            if (e.PropertyName is nameof(LibraryViewModel.IsSelectMode)
                or nameof(LibraryViewModel.ShowTagSelectedCta)
                or nameof(LibraryViewModel.HasSelection)
                or nameof(LibraryViewModel.SelectionCount))
            {
                if (e.PropertyName is nameof(LibraryViewModel.IsSelectMode))
                {
                    // Esc / Clear exit select mode via the VM — keep ItemsView SelectionMode in sync
                    // even if the toggle's Checked/Unchecked did not fire.
                    var on = ViewModel.IsSelectMode;
                    _suppressMosaicSelection = true;
                    try
                    {
                        GrdAssets.SelectionMode = SelectMode.ClickTogglesTile(on)
                            ? ItemsViewSelectionMode.Multiple
                            : ItemsViewSelectionMode.Single;
                        if (on)
                        {
                            RestoreMosaicSelectionHighlights();
                        }
                    }
                    finally
                    {
                        _suppressMosaicSelection = false;
                    }
                }

                // ExitSelectMode keeps selection — re-Apply so multi ⋮ does not stick.
                // SelectionCount (2→1) also flips CountsSelected without HasSelection changing.
                if (e.PropertyName is nameof(LibraryViewModel.IsSelectMode)
                    or nameof(LibraryViewModel.HasSelection)
                    or nameof(LibraryViewModel.SelectionCount))
                {
                    RefreshTileMoreReveals();
                }

                ApplySelectBarOverflow(GrdSelectBar.ActualWidth);
            }

            if (e.PropertyName is nameof(LibraryViewModel.IsTagBrowse) or nameof(LibraryViewModel.TagFilterMode))
            {
                _suppressBrowseChrome = true;
                SyncBrowseChromeFromViewModel();
                _suppressBrowseChrome = false;
            }

            // Delete rejected face chip changes always-on width — re-measure overflow.
            if (e.PropertyName is nameof(LibraryViewModel.RejectedCountInView)
                or nameof(LibraryViewModel.IsTagBrowse))
            {
                UpdateLibraryToolbarOverflow();
            }
        };
        Loaded += async (_, _) =>
        {
            // NavigationCacheMode keeps this instance. Loaded still runs when the
            // page re-enters the tree after Settings. Do not rebuild the preview
            // or the overlay still on that return.
            if (_firstLoadCompleted)
            {
                // NavigationCacheMode=Required: Unloaded dropped re-hookables — restore.
                // Also ensure one-time GrdAssets handlers (idempotent) if first Loaded
                // returned early after awaits with !IsLoaded before they were added.
                EnsureGridAssetHandlers();
                HookOverlayStillGestures();
                PerformanceSettings.Changed -= PerformanceSettings_Changed;
                PerformanceSettings.Changed += PerformanceSettings_Changed;
                HookGpuMosaic();
                ApplyGpuMosaicHost();
                ViewModel.MosaicReset = OnMosaicReset;
                ViewModel.MosaicChunkAppended = OnMosaicChunkAppended;
                ViewModel.SectionToggleStarting = OnSectionToggleStarting;
                ViewModel.SectionToggleEpochArmed = OnSectionToggleEpochArmed;
                ViewModel.MosaicRestoreReady = OnMosaicRestoreReady;
                ViewModel.SectionToggleEnded = OnSectionToggleEnded;
                // Cached page: Unloaded nulls SectionToggleEnded mid-rebuild, so
                // depth may still be >0 — clear guard and re-stamp highlights.
                ResetSectionToggleGuardOnLoaded();
                HookLibraryLayoutTracking();
                HookShellNavPaneTracking();
                HookPreviewPaneSettings();
                HookFolderTreeExpansion(); // Unloaded UnhookFolderTreeExpansion — idempotent _treeSyncHooked
                HookModifierSuppressLifetime();
                RefreshLibraryLayout();
                RefreshMosaicToolbarOverflow();
                CardViewerDetails.AttachInFlow(GrdGalleryOverlay);
                ViewerMediaElement.SuppressFullWindow(MpeOverlay);
                HookOverlayGallery();
                HookLibraryMeshOverlay();
                TryHookMosaicScroll();
                LogLibraryShow(pageReused: true);
                _thumbsMayUpgrade = true;
                ScheduleThumbPlan("return");
                return;
            }

            _firstLoadCompleted = true;
            ResetSectionToggleGuardOnLoaded();
            HookLibraryLayoutTracking();
            HookShellNavPaneTracking();
            HookPreviewPaneSettings();
            RefreshLibraryLayout();
            RefreshMosaicToolbarOverflow();
            HookOverlayStillGestures();
            CardViewerDetails.AttachInFlow(GrdGalleryOverlay);
            ViewerMediaElement.SuppressFullWindow(MpeOverlay);
            _suppressBrowseChrome = true;
            SyncBrowseChromeFromViewModel();
            _suppressBrowseChrome = false;
            await ErrorReporter.RunAsync("Reload mosaic sort", null, ViewModel.ReloadMosaicSortAsync);
            await ErrorReporter.RunAsync("Load tag catalog", null, ViewModel.ReloadTagCatalogAsync);
            // One-time grid handlers must run even if Unloaded fired during await —
            // reuse Loaded never reaches this first-load body (_firstLoadCompleted already true).
            EnsureGridAssetHandlers();
            // Re-hookable VM / Performance / overlay only while still in the tree.
            if (!IsLoaded)
            {
                return;
            }

            UpdatePreview();
            InvalidateMosaicLayout();
            HookGpuMosaic();
            ApplyGpuMosaicHost();
            HookOverlayGallery();
            HookLibraryMeshOverlay();
            RefreshRealizedTiles();
            HookFolderTreeExpansion();
            HookModifierSuppressLifetime();
            TryHookMosaicScroll();
            LogLibraryShow(pageReused: false);
            if (ViewModel.Assets.Count > 0)
            {
                DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
                {
                    _thumbsMayUpgrade = true;
                    ScheduleThumbPlan("library-show");
                });
            }
        };
        Unloaded += (_, _) =>
        {
            PerformanceSettings.Changed -= PerformanceSettings_Changed;
            UnhookGpuMosaic();
            UnhookLibraryLayoutTracking();
            UnhookShellNavPaneTracking();
            UnhookPreviewPaneSettings();
            // Still gesture handlers: -= in HookOverlayStillGestures on next Loaded
            // (NavigationCacheMode=Required reuses this page after Settings).
            SrfOverlayStill.ReviewSwipeCommitted -= OnOverlayReviewSwipe;
            SrfOverlayStill.ChipCrossFadeRequested -= OnOverlayChipCrossFade;
            SrfOverlayStill.LongPressCommitted -= OnOverlayStillLongPress;
            UnhookFolderTreeExpansion();
            UnhookModifierSuppressLifetime();
            // Delegate == (not ReferenceEquals) — fresh casts never match assigned slots.
            var mosaicReset = ViewModel.MosaicReset;
            OwnedDelegate.ClearIfOurs(ref mosaicReset, OnMosaicReset);
            ViewModel.MosaicReset = mosaicReset;

            var mosaicChunk = ViewModel.MosaicChunkAppended;
            OwnedDelegate.ClearIfOurs(ref mosaicChunk, OnMosaicChunkAppended);
            ViewModel.MosaicChunkAppended = mosaicChunk;

            var sectionStarting = ViewModel.SectionToggleStarting;
            OwnedDelegate.ClearIfOurs(ref sectionStarting, OnSectionToggleStarting);
            ViewModel.SectionToggleStarting = sectionStarting;

            var sectionEpoch = ViewModel.SectionToggleEpochArmed;
            OwnedDelegate.ClearIfOurs(ref sectionEpoch, OnSectionToggleEpochArmed);
            ViewModel.SectionToggleEpochArmed = sectionEpoch;

            var mosaicRestore = ViewModel.MosaicRestoreReady;
            OwnedDelegate.ClearIfOurs(ref mosaicRestore, OnMosaicRestoreReady);
            ViewModel.MosaicRestoreReady = mosaicRestore;

            var sectionEnded = ViewModel.SectionToggleEnded;
            OwnedDelegate.ClearIfOurs(ref sectionEnded, OnSectionToggleEnded);
            ViewModel.SectionToggleEnded = sectionEnded;

            UnhookLibraryMeshOverlay();
            if (_hookedOverlay is not null)
            {
                _hookedOverlay.PropertyChanged -= OverlayGallery_PropertyChanged;
                _hookedOverlay = null;
            }
        };
        SizeChanged += (_, _) => RefreshLibraryLayout();
        GrdLibraryToolbarHost.SizeChanged += (_, _) => UpdateLibraryToolbarOverflow();
    }

    /// <summary>
    /// Idempotent still-gesture hookups. Call from every Loaded path (first load
    /// and NavigationCacheMode reuse after Settings) so swipe / long-press work.
    /// </summary>
    private void HookOverlayStillGestures()
    {
        SrfOverlayStill.ReviewSwipeCommitted -= OnOverlayReviewSwipe;
        SrfOverlayStill.ChipCrossFadeRequested -= OnOverlayChipCrossFade;
        SrfOverlayStill.LongPressCommitted -= OnOverlayStillLongPress;
        SrfOverlayStill.ReviewSwipeCommitted += OnOverlayReviewSwipe;
        SrfOverlayStill.ChipCrossFadeRequested += OnOverlayChipCrossFade;
        SrfOverlayStill.LongPressCommitted += OnOverlayStillLongPress;
    }

    /// <summary>
    /// One-time GrdAssets routed handlers. Idempotent via <see cref="_gridHandlersAdded"/>.
    /// Must run after first-load awaits even when <c>!IsLoaded</c>, and from the
    /// reuse Loaded branch — never gate behind the IsLoaded early return.
    /// </summary>
    private void EnsureGridAssetHandlers()
    {
        if (_gridHandlersAdded)
        {
            return;
        }

        GrdAssets.AddHandler(DoubleTappedEvent, new DoubleTappedEventHandler(GrdAssets_DoubleTapped), true);
        GrdAssets.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler(GrdAssets_KeyDown), true);
        GrdAssets.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(GrdAssets_RangePressed), true);
        GrdAssets.AddHandler(UIElement.PointerMovedEvent, new PointerEventHandler(GrdAssets_RangeMoved), true);
        GrdAssets.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler(GrdAssets_RangeReleased), true);
        GrdAssets.AddHandler(UIElement.PointerCaptureLostEvent, new PointerEventHandler(GrdAssets_RangeCaptureLost), true);
        GrdAssets.AddHandler(UIElement.PointerCanceledEvent, new PointerEventHandler(GrdAssets_RangeCanceled), true);
        GrdAssets.AddHandler(UIElement.TappedEvent, new TappedEventHandler(GrdAssets_RangeTapped), true);
        GrdAssets.AddHandler(UIElement.HoldingEvent, new HoldingEventHandler(GrdAssets_RangeHolding), true);
        _gridHandlersAdded = true;
        EnsureGpuMosaicHandlers();
    }

    /// <summary>
    /// Window deactivation clears a stuck modifier suppress (Alt+Tab). Do not
    /// clear on page LostFocus — focus moves between mosaic descendants during
    /// SoftCtrl and would lift suppress early (Wimbly). Released / CaptureLost /
    /// Canceled / Unloaded / stale RangePressed cover the rest.
    /// </summary>
    private void HookModifierSuppressLifetime()
    {
        if (App.Window is { } window)
        {
            window.Activated -= LibraryWindow_ActivatedClearModifierSuppress;
            window.Activated += LibraryWindow_ActivatedClearModifierSuppress;
        }
    }

    private void UnhookModifierSuppressLifetime()
    {
        if (App.Window is { } window)
        {
            window.Activated -= LibraryWindow_ActivatedClearModifierSuppress;
        }

        ClearModifierSelectionSuppress(enqueueRestore: false);
    }

    private void LibraryWindow_ActivatedClearModifierSuppress(
        object sender,
        Microsoft.UI.Xaml.WindowActivatedEventArgs e)
    {
        if (e.WindowActivationState == Microsoft.UI.Xaml.WindowActivationState.Deactivated)
        {
            ClearModifierSelectionSuppress(enqueueRestore: false);
        }
    }

    /// <summary>
    /// Lift modifier-held mosaic suppress. When <paramref name="enqueueRestore"/>,
    /// re-stamp ItemsView from the model after ItemsView's Released toggle.
    /// If enqueue fails, lift suppress immediately so selection is never stuck.
    /// </summary>
    private void ClearModifierSelectionSuppress(bool enqueueRestore)
    {
        if (_modifierSuppressPointerId is null)
        {
            return;
        }

        _modifierSuppressPointerId = null;
        if (enqueueRestore)
        {
            var queued = DispatcherQueue.TryEnqueue(() =>
            {
                try
                {
                    RestoreMosaicSelectionHighlights();
                }
                finally
                {
                    _suppressMosaicSelection = false;
                }
            });
            if (!queued)
            {
                _suppressMosaicSelection = false;
            }

            return;
        }

        _suppressMosaicSelection = false;
    }

    private void PerformanceSettings_Changed(object? sender, EventArgs e)
    {
        _thumbQueue.SetCap(ThumbScheduler.EffectiveConcurrencyCap(Environment.ProcessorCount));
        ScheduleThumbPlan("perf-settings");
        ApplyGpuMosaicHost();
    }

    public static IRelayCommand<AssignedTagItem> GetRemoveTagCommand() => AppServices.Library.RemoveAssignedTagCommand;

    public static IRelayCommand<AssignedTagItem> GetToggleAssignedChipCommand() =>
        AppServices.Library.ToggleAssignedChipSelectionCommand;

    public static IRelayCommand<AssignedTagItem?> GetEditImpliedRuleCommand() =>
        AppServices.Library.EditImpliedRuleCommand;

    public static IRelayCommand<AssignedTagItem?> GetFilterByImpliedTagCommand() =>
        AppServices.Library.FilterByImpliedTagCommand;

    public static IRelayCommand<AssignedTagItem?> GetAddImpliedAsManualCommand() =>
        AppServices.Library.AddImpliedAsManualCommand;

    public static IRelayCommand<AssignedTagItem?> GetGoToImpliedTagCommand() =>
        AppServices.Library.GoToImpliedTagCommand;

    public static IRelayCommand<PendingTagChip> GetRemovePendingTagCommand() => AppServices.Library.RemovePendingTagCommand;

    public static IRelayCommand<PromptSuggestion> GetAcceptPromptSuggestionCommand() =>
        AppServices.Library.AcceptSuggestionCommand;

    public static IRelayCommand<PromptSuggestion> GetDismissPromptSuggestionCommand() =>
        AppServices.Library.DismissPromptSuggestionCommand;


    public static IRelayCommand<AssetItem?> GetActivateFolderHeaderCommand() => AppServices.Library.ActivateFolderHeaderCommand;

    public static IRelayCommand<AssetItem?> GetToggleFolderSectionCommand() => AppServices.Library.ToggleFolderSectionCommand;

    public static IRelayCommand<AssetItem?> GetOpenOverlayCommand() => AppServices.Library.OpenOverlayCommand;

    public static IRelayCommand<AssetItem?> GetOpenInNewWindowCommand() => AppServices.Library.OpenInNewWindowCommand;

    public static IRelayCommand GetShowInExplorerCommand() => AppServices.Library.ShowInExplorerCommand;

    public static IRelayCommand GetCopyFilesCommand() => AppServices.Library.CopyFilesCommand;

    public static IRelayCommand GetCopyPathCommand() => AppServices.Library.CopyPathCommand;

    public static IRelayCommand GetMoveToFolderCommand() => AppServices.Library.MoveToFolderCommand;

    public static IRelayCommand GetAddSelectionToRoomCommand() => AppServices.Library.AddSelectionToRoomCommand;

    public static IRelayCommand GetFocusAssignTagCommand() => AppServices.Library.FocusAssignTagCommand;

    public static IRelayCommand GetKeepSelectedCommand() => AppServices.Library.KeepSelectedCommand;

    public static IRelayCommand GetRejectSelectedCommand() => AppServices.Library.RejectSelectedCommand;

    public static IRelayCommand GetSelectAllVisibleCommand() => AppServices.Library.SelectAllVisibleCommand;

    public static IRelayCommand GetClearSelectionAndExitCommand() => AppServices.Library.ClearSelectionAndExitCommand;

    public static IRelayCommand<TagChipItem> GetRemoveFilterTagCommand() => AppServices.Library.RemoveFilterTagCommand;

    public static IRelayCommand<TagChipItem> GetToggleFilterChipCommand() => AppServices.Library.ToggleFilterChipCommand;

    public static IRelayCommand<TagBoardGroup> GetToggleBrowseTagGroupCommand() =>
        AppServices.Library.ToggleBrowseTagGroupCommand;

    public static IRelayCommand<TagBoardGroup> GetShowMoreBrowseTagGroupCommand() =>
        AppServices.Library.ShowMoreBrowseTagGroupCommand;

    public static IRelayCommand GetDeleteFilesCommand() => AppServices.Library.DeleteFilesCommand;

    public static BitmapImage? FileToImage(string? path)
    {
        if (string.IsNullOrEmpty(path) || !CloudFile.Exists(path) || CloudFile.IsOnlineOnly(path))
        {
            return null;
        }

        try
        {
            var rowHeight = AppServices.Library?.MosaicRowHeight ?? 140;
            var scale = 1.0;
            try
            {
                scale = App.Window?.Content?.XamlRoot?.RasterizationScale ?? 1.0;
            }
            catch
            {
                // XamlRoot is unavailable during early bind.
            }

            var decode = (int)Math.Clamp(Math.Round(rowHeight * Math.Min(Math.Max(scale, 1.0), 2.0)), 96, 560);
            return new BitmapImage
            {
                DecodePixelHeight = decode,
                UriSource = new Uri(path, UriKind.Absolute)
            };
        }
        catch
        {
            return null;
        }
    }

    private static WriteableBitmap? BgraBitmap(byte[] bgra, int width, int height)
    {
        if (width < 1 || height < 1 || bgra.Length < width * height * 4)
        {
            return null;
        }

        var bitmap = new WriteableBitmap(width, height);
        using (var stream = bitmap.PixelBuffer.AsStream())
        {
            stream.Write(bgra, 0, width * height * 4);
        }

        bitmap.Invalidate();
        return bitmap;
    }

    /// <summary>
    /// Decode <paramref name="path"/> off the UI thread into the box, then build the
    /// bitmap on the dispatcher. Tags and Rooms use this instead of <see cref="FileToImage"/>.
    /// </summary>
    public static async Task<ImageSource?> DecodeCappedSourceAsync(
        string? path,
        int boxWidth,
        int boxHeight,
        CancellationToken cancellationToken)
    {
        var shown = PathForPixelDecode(path);
        if (string.IsNullOrEmpty(shown) || AppServices.Thumbnails is null)
        {
            return null;
        }

        var pixels = await AppServices.Thumbnails
            .DecodeCappedBgraAsync(shown, boxWidth, boxHeight, cancellationToken)
            .ConfigureAwait(false);
        if (pixels is null)
        {
            return null;
        }

        var frame = pixels.Value;
        ImageSource? image = null;
        await UiDispatch.RunAsync(() => image = BgraBitmap(frame.Bgra, frame.Width, frame.Height));
        return image;
    }

    /// <summary>EXR / HDR / TGA / Clip / PSD / JXL display the cached JPEG, not the original.</summary>
    public static string? PathForPixelDecode(string? path)
    {
        if (string.IsNullOrEmpty(path) || GalleryMedia.IsRemoteUri(path))
        {
            return null;
        }

        return AppServices.Thumbnails is { } thumbs ? thumbs.DisplayPathFor(path) : path;
    }

    private void TreFolders_ItemInvoked(TreeView sender, TreeViewItemInvokedEventArgs args)
    {
        if (args.InvokedItem is FolderNode node)
        {
            RequestMosaicFocusAfterNav();
            ViewModel.SelectedFolder = node;
        }
    }

    private void SelBrowseMode_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (_suppressBrowseChrome)
        {
            return;
        }

        ViewModel.IsTagBrowse = sender.SelectedItem == SelTags;
    }

    private void SyncBrowseChromeFromViewModel()
    {
        SelBrowseMode.SelectedItem = ViewModel.IsTagBrowse ? SelTags : SelFolders;
    }

    private void InfUndo_PointerEntered(object sender, PointerRoutedEventArgs e) =>
        ViewModel.PauseUndoToastTimer();

    private void InfUndo_PointerExited(object sender, PointerRoutedEventArgs e) =>
        ViewModel.ResumeUndoToastTimer();

    private void InfUndo_FocusEntered(object sender, RoutedEventArgs e) =>
        ViewModel.PauseUndoToastTimer();

    private void InfUndo_FocusExited(object sender, RoutedEventArgs e) =>
        ViewModel.ResumeUndoToastTimer();

    private void BtnTagSelected_Click(object sender, RoutedEventArgs e) => FocusAddTagsBox();

    /// <summary>T2/T8: Tag selected… / T focus the Add tags box.</summary>
    private void FocusAddTagsBox()
    {
        ViewModel.RebuildAssignPanelPublic();
        // Open the preview only when the user has it hidden — never flip a visible pane off.
        var openedPreview = false;
        // Dock host stays Visibility=Visible (Opacity hide); use pane mode, not Visibility.
        if (ViewModel.HasSelection
            && _previewPaneMode is not (PaneMode.Docked or PaneMode.Overlay)
            && (!_previewPane.UserShow || _previewPane.AutoHidden))
        {
            ApplyPreviewToggleFromUser();
            openedPreview = true;
        }

        // After opening Preview, AsbAssignTag may not be focusable until the next layout
        // pass — an immediate Focus can land on BtnRemoveTags (earlier tab stop). Defer.
        if (openedPreview)
        {
            DispatcherQueue.TryEnqueue(() => FocusAsbAssignTagWithRetry());
        }
        else
        {
            FocusAsbAssignTagWithRetry();
        }
    }

    private void FocusAsbAssignTagWithRetry()
    {
        if (AsbAssignTag.Focus(FocusState.Programmatic))
        {
            return;
        }

        DispatcherQueue.TryEnqueue(() => AsbAssignTag.Focus(FocusState.Programmatic));
    }

    private void InvalidateMosaicLayout()
    {
        MosaicLayout.Relayout();
        RefreshGpuMosaic();
    }

    /// <summary>
    /// Grid SizeChanged is a backup only — available width must come from the shell
    /// content slot (Frame), never from this grid's own ActualWidth (docked Preview
    /// MinWidths used to floor DesiredSize and stop SizeChanged entirely) and never
    /// from page ActualWidth (sibling overlay reflow looped RefreshLibraryLayout).
    /// </summary>
    private void GrdLibraryColumns_SizeChanged(object sender, SizeChangedEventArgs e) =>
        RefreshLibraryLayout();

    /// <summary>
    /// OnWidth → Effective → columns, pane, HostWidth, both toolbar overflows.
    /// Content width from shell <c>ContentFrame</c> / ContentPresenter slot — not page
    /// ActualWidth. Re-entrant + same-input no-op (Isiac freeze).
    /// </summary>
    private void RefreshLibraryLayout()
    {
        LibraryLayoutRefreshProbe.RecordCall();
        if (!_libraryLayoutRefreshGate.TryEnter())
        {
            // Nested SizeChanged / nav callback — run once more after the outer exit.
            _libraryLayoutRefreshQueued = true;
            return;
        }

        try
        {
            do
            {
                _libraryLayoutRefreshQueued = false;
                var windowDip = ResolveWindowClientDip();
                var contentWidth = ResolveAvailableContentWidth(windowDip);
                if (contentWidth < 1)
                {
                    continue;
                }

                var autoHide = PreviewPaneSettings.AutoHideEnabled;
                var nextPane = PreviewPane.OnWidth(_previewPane, contentWidth, autoHide);
                var effective = PreviewPane.Effective(nextPane, contentWidth);
                var layout = PreviewPane.Layout(effective);
                if (!_libraryLayoutRefreshGate.ShouldApply(
                        contentWidth,
                        windowDip,
                        autoHide,
                        nextPane,
                        layout))
                {
                    continue;
                }

                _previewPane = nextPane;
                _libraryLayoutRefreshGate.Commit(
                    contentWidth,
                    windowDip,
                    autoHide,
                    nextPane,
                    layout);
                ApplyLibraryColumnLayout(effective);
                UpdateLibraryToolbarOverflow();
            }
            while (_libraryLayoutRefreshQueued);
        }
        finally
        {
            _libraryLayoutRefreshGate.Exit();
        }
    }

    /// <summary>
    /// Window client DIP — toolbar overflow. Prefers shell content slot + live nav
    /// (stable vs page ActualWidth). Never divide <c>XamlRoot.Size</c> by scale.
    /// </summary>
    private double ResolveWindowClientDip()
    {
        var slot = ResolveShellContentSlotWidthDip();
        if (slot >= MosaicLayoutWidth.MinUsable)
        {
            return slot + ResolveShellNavPaneWidthDip();
        }

        // Pre-layout fallback only. Treat Size as DIP (WinUI contract).
        var root = XamlRoot?.Size.Width ?? 0;
        return root >= MosaicLayoutWidth.MinUsable ? root : 0;
    }

    /// <summary>
    /// AppWindow width / scale — <b>debug cross-check only</b>, not a layout input.
    /// <c>AppWindow.Size</c> matches the physical px units used by
    /// <c>AppWindow.Resize</c> in <c>MainWindow</c>.
    /// </summary>
    private double ResolveAppWindowClientDip()
    {
        try
        {
            var window = App.Window;
            if (window?.AppWindow is null)
            {
                return 0;
            }

            var scale = ResolveRasterizationScale();
            // Same physical px units as AppWindow.Resize in MainWindow.
            return window.AppWindow.Size.Width / scale;
        }
        catch
        {
            return 0;
        }
    }

    /// <summary>Physical AppWindow.Size.Width (probe / cross-check only).</summary>
    private double ResolveAppWindowClientSizeWidth()
    {
        try
        {
            return App.Window?.AppWindow?.Size.Width ?? 0;
        }
        catch
        {
            return 0;
        }
    }

    private double ResolveRasterizationScale()
    {
        var scale = XamlRoot?.RasterizationScale
            ?? App.Window?.Content?.XamlRoot?.RasterizationScale
            ?? 0;
        if (!double.IsFinite(scale) || scale <= 0)
        {
            return 1;
        }

        return scale;
    }

    /// <summary>
    /// Live shell NavigationView occupied width (open / compact / overlay).
    /// </summary>
    private double ResolveShellNavPaneWidthDip()
    {
        EnsureShellNavReference();
        if (_shellNav is null)
        {
            return LibraryColumnLayout.ShellNavPaneWidthDip;
        }

        return LibraryColumnLayout.ShellNavOccupiedWidthDip(
            MapShellNavDisplayMode(_shellNav.DisplayMode),
            _shellNav.IsPaneOpen,
            _shellNav.OpenPaneLength,
            _shellNav.CompactPaneLength);
    }

    private static ShellNavDisplayMode MapShellNavDisplayMode(NavigationViewDisplayMode mode) =>
        mode switch
        {
            NavigationViewDisplayMode.Minimal => ShellNavDisplayMode.Minimal,
            NavigationViewDisplayMode.Compact => ShellNavDisplayMode.Compact,
            _ => ShellNavDisplayMode.Expanded,
        };

    /// <summary>
    /// Library columns content width from the shell content slot
    /// (<c>MainPage.ContentFrame</c> / ContentPresenter) — already excludes the nav
    /// pane and does not move when sibling Preview overlay / column Apply runs
    /// (page ActualWidth did → RefreshLibraryLayout loop). Never from
    /// <c>GrdLibraryColumns.ActualWidth</c> once docked (latches).
    /// </summary>
    private double ResolveAvailableContentWidth(double windowClientDip)
    {
        var slot = ResolveShellContentSlotWidthDip();
        if (slot >= MosaicLayoutWidth.MinUsable)
        {
            return LibraryColumnLayout.ContentWidthFromHostDip(slot);
        }

        if (windowClientDip >= MosaicLayoutWidth.MinUsable)
        {
            return LibraryColumnLayout.ContentWidthFromClientDip(
                windowClientDip,
                ResolveShellNavPaneWidthDip());
        }

        // Last resort before first layout — may latch; avoid once shell slot is live.
        return LibraryColumnLayout.ContentWidthFromHostDip(GrdLibraryColumns.ActualWidth);
    }

    /// <summary>
    /// ActualWidth of the shell <see cref="Frame"/> that hosts this page (NavigationView
    /// content slot). Stable input for OnWidth — not page ActualWidth.
    /// </summary>
    private double ResolveShellContentSlotWidthDip()
    {
        EnsureShellContentFrameReference();
        var w = _shellContentFrame?.ActualWidth ?? 0;
        return double.IsFinite(w) ? w : 0;
    }

    private void EnsureShellContentFrameReference()
    {
        if (_shellContentFrame is not null)
        {
            return;
        }

        DependencyObject? node = this;
        while (node is not null)
        {
            if (node is Frame frame)
            {
                _shellContentFrame = frame;
                return;
            }

            node = VisualTreeHelper.GetParent(node);
        }
    }

    private void HookLibraryLayoutTracking()
    {
        if (XamlRoot is null)
        {
            return;
        }

        if (_libraryLayoutXamlRoot is not null && !ReferenceEquals(_libraryLayoutXamlRoot, XamlRoot))
        {
            _libraryLayoutXamlRoot.Changed -= LibraryLayoutXamlRoot_Changed;
            _libraryLayoutHooked = false;
        }

        if (_libraryLayoutHooked && ReferenceEquals(_libraryLayoutXamlRoot, XamlRoot))
        {
            return;
        }

        XamlRoot.Changed += LibraryLayoutXamlRoot_Changed;
        _libraryLayoutXamlRoot = XamlRoot;
        _libraryLayoutHooked = true;
    }

    private void UnhookLibraryLayoutTracking()
    {
        if (_libraryLayoutXamlRoot is not null)
        {
            _libraryLayoutXamlRoot.Changed -= LibraryLayoutXamlRoot_Changed;
            _libraryLayoutXamlRoot = null;
        }

        _libraryLayoutHooked = false;
    }

    private void LibraryLayoutXamlRoot_Changed(XamlRoot sender, XamlRootChangedEventArgs args) =>
        RefreshLibraryLayout();

    private void HookShellNavPaneTracking()
    {
        EnsureShellNavReference();
        if (_shellNav is null || _shellNavHooked)
        {
            return;
        }

        // Opened/Closed after IsPaneOpen settles; Opening/Closing + DisplayMode for
        // mid-toggle and Left→Compact/Minimal so content width tracks the real pane.
        _shellNav.PaneOpened += ShellNav_PaneLayoutChanged;
        _shellNav.PaneClosed += ShellNav_PaneLayoutChanged;
        _shellNav.PaneOpening += ShellNav_PaneLayoutChanged;
        _shellNav.PaneClosing += ShellNav_PaneClosing;
        _shellNav.DisplayModeChanged += ShellNav_DisplayModeChanged;
        _shellNavHooked = true;
    }

    private void UnhookShellNavPaneTracking()
    {
        if (_shellNav is not null && _shellNavHooked)
        {
            _shellNav.PaneOpened -= ShellNav_PaneLayoutChanged;
            _shellNav.PaneClosed -= ShellNav_PaneLayoutChanged;
            _shellNav.PaneOpening -= ShellNav_PaneLayoutChanged;
            _shellNav.PaneClosing -= ShellNav_PaneClosing;
            _shellNav.DisplayModeChanged -= ShellNav_DisplayModeChanged;
        }

        _shellNavHooked = false;
        _shellNav = null;
        _shellContentFrame = null;
    }

    private void EnsureShellNavReference()
    {
        if (_shellNav is not null)
        {
            return;
        }

        DependencyObject? node = this;
        while (node is not null)
        {
            if (node is NavigationView nav)
            {
                _shellNav = nav;
                return;
            }

            node = VisualTreeHelper.GetParent(node);
        }
    }

    private void ShellNav_PaneLayoutChanged(NavigationView sender, object args) =>
        RefreshLibraryLayout();

    private void ShellNav_PaneClosing(NavigationView sender, NavigationViewPaneClosingEventArgs args) =>
        RefreshLibraryLayout();

    private void ShellNav_DisplayModeChanged(NavigationView sender, NavigationViewDisplayModeChangedEventArgs args) =>
        RefreshLibraryLayout();

    private void ApplyLibraryColumnLayout(PreviewPaneEffective effective)
    {
        var layout = PreviewPane.Layout(effective);
        var mode = layout.Mode;
        var wasShowing = _previewPaneMode is PaneMode.Docked or PaneMode.Overlay;
        var showing = mode is PaneMode.Docked or PaneMode.Overlay;
        var wasDocked = _previewPaneMode == PaneMode.Docked;
        var needsDockRelayout = PreviewPane.NeedsDockColumnRelayout(_previewPaneMode, mode);
        _previewPaneMode = mode;
        _allocatedMosaicWidth = layout.Mosaic;

        // Fixed widths from Effective — MinWidths always 0 so column mins never sum
        // above available width (that floored DesiredSize and froze resize).
        // ColPreview is the real dock slot (0 when hidden / overlay); Grid owns host X.
        ColFolderTree.Width = new GridLength(layout.Tree);
        ColFolderTree.MinWidth = 0;
        ColMosaic.Width = new GridLength(layout.Mosaic);
        ColMosaic.MinWidth = 0;
        ColPreview.Width = new GridLength(PreviewPane.GridPreviewColumnWidth(layout));
        ColPreview.MinWidth = 0;
        ApplyPreviewDockHostSlot(PreviewPane.DockHostSlot(layout));

        if (!showing)
        {
            // Move focus before Collapsed — after hide WinUI may already have
            // reassigned focus and MoveFocusFromPreviewPaneIfNeeded misses.
            MoveFocusFromPreviewPaneIfNeeded();
            if (wasShowing)
            {
                // Pause only on visible→hidden; every resize refresh while hidden
                // used to null Source / bump epoch needlessly.
                PausePreviewPaneMedia();
            }
        }

        SyncPreviewChrome(effective);

        // Remeasure when dock reservation appears/disappears (not height-only).
        if (needsDockRelayout)
        {
            GrdLibraryColumns.InvalidateMeasure();
            GrdLibraryColumns.InvalidateArrange();
        }

        ProbePreviewDockLayout("ApplyLibraryColumnLayout");

        if (showing && !wasShowing)
        {
            // Pane just shown (docked or overlay) — refresh decode.
            UpdatePreview();
        }
        else if (mode == PaneMode.Docked && !wasDocked && showing)
        {
            UpdatePreview();
        }

        AnchorMosaicOnFirstVisibleTile();

        // HostWidth from Allocate mosaic (Overlay also uses preview=0 widths).
        MosaicLayout.SetHostWidth(MosaicLayoutWidth.ApplyViewportGutter(layout.Mosaic));
        UpdateMosaicToolbarOverflow(layout.Mosaic);
    }

    private void PausePreviewPaneMedia()
    {
        try
        {
            MpePreview.MediaPlayer?.Pause();
        }
        catch
        {
            // Ignore pause failures when the player was never created.
        }

        MpePreview.Source = null;
        ImgPreview.Source = null;
        _previewCts?.Cancel();
        Interlocked.Increment(ref _previewEpoch);
    }

    private void MoveFocusFromPreviewPaneIfNeeded()
    {
        if (XamlRoot is null)
        {
            return;
        }

        var focused = Microsoft.UI.Xaml.Input.FocusManager.GetFocusedElement(XamlRoot) as DependencyObject;
        if (focused is null)
        {
            return;
        }

        var inDock = IsDescendantOf(focused, ScrPreviewPane) || IsDescendantOf(focused, GrdPreviewDockHost);
        var inOverlay = IsDescendantOf(focused, BrdPreviewOverlay);
        if (!inDock && !inOverlay)
        {
            return;
        }

        GrdAssets.Focus(FocusState.Programmatic);
    }

    private static bool IsDescendantOf(DependencyObject? node, DependencyObject ancestor)
    {
        while (node is not null)
        {
            if (ReferenceEquals(node, ancestor))
            {
                return true;
            }

            node = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(node);
        }

        return false;
    }

    /// <summary>
    /// Keep mosaic packing on the <b>visible column</b> width. ItemsView / column
    /// ActualWidth can lag a shrink (still reporting the prior wide extent) and must
    /// never raise HostWidth above the last Allocate mosaic width.
    /// </summary>
    private void GrdAssets_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var visible = VisibleMosaicColumnWidth(e.NewSize.Width);
        MosaicLayout.SetHostWidth(MosaicLayoutWidth.ApplyViewportGutter(visible));
        UpdateMosaicToolbarOverflow(visible);
        // Below MinUsable: reset so the next usable width is "first usable" again.
        if (visible < MosaicLayoutWidth.MinUsable)
        {
            _lastThumbPlanHostWidth = 0;
            return;
        }

        // ScheduleThumbPlan coalesces via _planQueued; gate first usable + WidthEpsilon.
        if (_thumbsMayUpgrade)
        {
            var firstUsable = _lastThumbPlanHostWidth < MosaicLayoutWidth.MinUsable;
            var widthMoved = Math.Abs(visible - _lastThumbPlanHostWidth) > MosaicLayoutCache.WidthEpsilon;
            if (firstUsable || widthMoved)
            {
                _lastThumbPlanHostWidth = visible;
                ScheduleThumbPlan("resize");
            }
        }
    }

    /// <summary>
    /// True visible mosaic column DIP — min of column ActualWidth, ItemsView, and
    /// last Allocate (never the hidden Preview span or a stale wide extent).
    /// </summary>
    private double VisibleMosaicColumnWidth(double itemsViewWidth)
    {
        double measured;
        var column = ColMosaic.ActualWidth;
        if (column >= MosaicLayoutWidth.MinUsable)
        {
            // Cap ItemsView (may report overflow extent) to the column viewport.
            if (double.IsFinite(itemsViewWidth) && itemsViewWidth >= MosaicLayoutWidth.MinUsable)
            {
                measured = Math.Min(column, itemsViewWidth);
            }
            else
            {
                measured = column;
            }
        }
        else
        {
            measured = itemsViewWidth;
        }

        return MosaicLayoutWidth.CapToAllocatedMosaic(measured, _allocatedMosaicWidth);
    }

    /// <summary>
    /// Top toolbar spans all columns — measurement-driven overflow parks optional
    /// face buttons into More (Add to room → Undo → New folder → Organize → Review)
    /// until the face fits left of the Preview toggle. Delete rejected stays on
    /// the face. Re-runs on toolbar SizeChanged, RejectedCountInView / IsTagBrowse,
    /// Preview layout, and nav pane open/close (via <see cref="RefreshLibraryLayout"/>).
    /// </summary>
    private void UpdateLibraryToolbarOverflow()
    {
        if (_libraryToolbarOverflowBusy)
        {
            return;
        }

        var host = GrdLibraryToolbarHost.ActualWidth;
        if (!double.IsFinite(host) || host < 1)
        {
            return;
        }

        _libraryToolbarOverflowBusy = true;
        try
        {
            UpdateLibraryToolbarOverflowCore(host);
        }
        finally
        {
            _libraryToolbarOverflowBusy = false;
        }
    }

    private void UpdateLibraryToolbarOverflowCore(double host)
    {

        // Preview is always on the face — prefer live ActualWidth when Visible
        // (DesiredSize after a Collapsed trap would under-reserve).
        var preview = 0.0;
        if (TglPreviewPane.Visibility == Visibility.Visible && TglPreviewPane.ActualWidth > 0)
        {
            preview = TglPreviewPane.ActualWidth;
        }

        var infinite = new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity);
        if (preview < 1)
        {
            TglPreviewPane.Measure(infinite);
            preview = TglPreviewPane.DesiredSize.Width;
        }

        var previewMargin = TglPreviewPane.Margin.Left + TglPreviewPane.Margin.Right;
        var faceMargin = SpnLibraryToolbarFace.Margin.Left + SpnLibraryToolbarFace.Margin.Right;
        // Studio gate: face.Right <= Preview.Left − 4 DIP.
        var available = Math.Max(
            0,
            host - preview - previewMargin - faceMargin - LibraryColumnLayout.LibraryToolbarPreviewGapDip);

        // Reveal every optional so Measure sees full face width. More must also be
        // Visible while measured — Collapsed DesiredSize is 0 and the resolver
        // would never reserve it (Wimbly / Studio overlap @ 7b379a8).
        BtnAddToRoom.Visibility = Visibility.Visible;
        BtnUndo.Visibility = Visibility.Visible;
        BtnNewFolder.Visibility = Visibility.Visible;
        BtnOrganize.Visibility = Visibility.Visible;
        BtnReview.Visibility = Visibility.Visible;
        BtnLibraryToolbarMore.Visibility = Visibility.Visible;
        TxtDeleteRejectedLabel.Visibility = Visibility.Visible;

        SpnLibraryToolbarFace.Measure(infinite);
        var spacing = SpnLibraryToolbarFace.Spacing;

        static double ButtonFaceWidth(FrameworkElement button, Windows.Foundation.Size infiniteSize, double leadingSpacing)
        {
            button.Measure(infiniteSize);
            var w = button.DesiredSize.Width;
            if (!double.IsFinite(w) || w <= 0)
            {
                return 0;
            }

            return w + leadingSpacing;
        }

        // Always-on: Add folder, Scan, Delete rejected (when visible) — never park into More.
        var alwaysOn = 0.0;
        var alwaysCount = 0;
        void AddAlwaysOn(FrameworkElement button, bool include)
        {
            if (!include)
            {
                return;
            }

            button.Measure(infinite);
            var w = button.DesiredSize.Width;
            if (!double.IsFinite(w) || w <= 0)
            {
                return;
            }

            if (alwaysCount > 0)
            {
                alwaysOn += spacing;
            }

            alwaysOn += w;
            alwaysCount++;
        }

        AddAlwaysOn(BtnAddFolder, include: true);
        AddAlwaysOn(BtnScan, include: true);
        var alwaysOnBeforeDelete = alwaysOn;
        var alwaysCountBeforeDelete = alwaysCount;
        AddAlwaysOn(BtnDeleteRejected, ViewModel.ShowDeleteRejectedToolbar);

        // Icon+count Delete rejected width for last-resort when full always-on + More
        // still exceeds available (Studio 01-770 open-nav path). Count stays visible.
        var alwaysOnIconOnly = alwaysOn;
        if (ViewModel.ShowDeleteRejectedToolbar)
        {
            TxtDeleteRejectedLabel.Visibility = Visibility.Collapsed;
            TxtDeleteRejectedCount.Visibility = Visibility.Visible;
            BtnDeleteRejected.Measure(infinite);
            var iconCountW = BtnDeleteRejected.DesiredSize.Width;
            TxtDeleteRejectedCount.Visibility = Visibility.Collapsed;
            TxtDeleteRejectedLabel.Visibility = Visibility.Visible;
            if (double.IsFinite(iconCountW) && iconCountW > 0)
            {
                alwaysOnIconOnly = alwaysOnBeforeDelete;
                if (alwaysCountBeforeDelete > 0)
                {
                    alwaysOnIconOnly += spacing;
                }

                alwaysOnIconOnly += iconCountW;
            }
        }

        // Park priority (not XAML order): Add to room → Undo → New folder → Organize → Review.
        var optional = new[]
        {
            ButtonFaceWidth(BtnAddToRoom, infinite, spacing),
            ButtonFaceWidth(BtnUndo, infinite, spacing),
            ButtonFaceWidth(BtnNewFolder, infinite, spacing),
            ButtonFaceWidth(BtnOrganize, infinite, spacing),
            ButtonFaceWidth(BtnReview, infinite, spacing),
        };

        BtnLibraryToolbarMore.Measure(infinite);
        var moreWidth = BtnLibraryToolbarMore.DesiredSize.Width;
        if (!double.IsFinite(moreWidth) || moreWidth < 0)
        {
            moreWidth = 0;
        }

        if (moreWidth > 0)
        {
            moreWidth += spacing;
        }

        var plan = LibraryColumnLayout.ResolveLibraryToolbarOverflow(
            available,
            optional,
            alwaysOn,
            moreWidth,
            _libraryToolbarParked,
            LibraryColumnLayout.LibraryToolbarOverflowHysteresisDip,
            alwaysOnIconOnly,
            _libraryToolbarDeleteRejectedIconOnly);
        var parked = plan.Parked;
        _libraryToolbarParked = parked;
        _libraryToolbarDeleteRejectedIconOnly = plan.DeleteRejectedIconOnly;

        BtnAddToRoom.Visibility = parked[0] ? Visibility.Collapsed : Visibility.Visible;
        BtnUndo.Visibility = parked[1] ? Visibility.Collapsed : Visibility.Visible;
        BtnNewFolder.Visibility = parked[2] ? Visibility.Collapsed : Visibility.Visible;
        BtnOrganize.Visibility = parked[3] ? Visibility.Collapsed : Visibility.Visible;
        BtnReview.Visibility = parked[4] ? Visibility.Collapsed : Visibility.Visible;

        MnuToolbarAddToRoom.Visibility = parked[0] ? Visibility.Visible : Visibility.Collapsed;
        MnuToolbarUndo.Visibility = parked[1] ? Visibility.Visible : Visibility.Collapsed;
        MnuToolbarNewFolder.Visibility = parked[2] ? Visibility.Visible : Visibility.Collapsed;
        MnuToolbarOrganize.Visibility = parked[3] ? Visibility.Visible : Visibility.Collapsed;
        MnuToolbarReview.Visibility = parked[4] ? Visibility.Visible : Visibility.Collapsed;

        // Delete rejected stays on the face; compact mode shows trash + visible count
        // (never drop the count). AutomationName + tooltip keep "Delete rejected (N)".
        if (plan.DeleteRejectedIconOnly)
        {
            TxtDeleteRejectedLabel.Visibility = Visibility.Collapsed;
            TxtDeleteRejectedCount.Visibility = Visibility.Visible;
        }
        else
        {
            TxtDeleteRejectedLabel.Visibility = Visibility.Visible;
            TxtDeleteRejectedCount.Visibility = Visibility.Collapsed;
        }

        var anyParked = plan.AnyParked;
        // Separator between Organize/Review twins and New folder/Undo/Add to room twins.
        SepToolbarTight.Visibility =
            (parked[3] || parked[4]) && (parked[0] || parked[1] || parked[2])
                ? Visibility.Visible
                : Visibility.Collapsed;

        BtnLibraryToolbarMore.Visibility = anyParked ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Toolbar overflow using the visible mosaic column (not raw ItemsView width).</summary>
    private void RefreshMosaicToolbarOverflow() =>
        UpdateMosaicToolbarOverflow(VisibleMosaicColumnWidth(GrdAssets.ActualWidth));

    /// <summary>
    /// Mosaic column toolbar: Flatten / Sort overflow so they are not clipped at
    /// 1400 / 1250 / 1155 laptop widths (face controls hide; More keeps them).
    /// </summary>
    private void UpdateMosaicToolbarOverflow(double mosaicWidth)
    {
        if (mosaicWidth <= 0)
        {
            return;
        }

        var chrome = ViewModel.ShowFolderSectionsChrome;
        var flattenOverflow = mosaicWidth < LibraryColumnLayout.MosaicToolbarFlattenBelowDip;
        var sortCompact = mosaicWidth < LibraryColumnLayout.MosaicToolbarSortCompactBelowDip;
        var sortOverflow = mosaicWidth < LibraryColumnLayout.MosaicToolbarSortOverflowBelowDip;

        // More menu always has Flatten; hide the face toggle when the column is tight.
        TglFlattenSubfolders.Visibility = !chrome || flattenOverflow
            ? Visibility.Collapsed
            : Visibility.Visible;

        // Overflow Sort into More only when folder-section chrome (and More) is on.
        if (sortOverflow && chrome)
        {
            BtnMosaicSort.Visibility = Visibility.Collapsed;
            BtnMosaicSort.MinWidth = 0;
            MnuMosaicSortOverflow.Visibility = Visibility.Visible;
        }
        else
        {
            BtnMosaicSort.Visibility = Visibility.Visible;
            TxtMosaicSortLabel.Visibility = sortCompact ? Visibility.Collapsed : Visibility.Visible;
            BtnMosaicSort.MinWidth = sortCompact ? 32 : 200;
            MnuMosaicSortOverflow.Visibility = Visibility.Collapsed;
        }
    }

    private void TglSelectMode_Changed(object sender, RoutedEventArgs e)
    {
        var on = (sender as ToggleButton)?.IsChecked == true;
        if (on)
        {
            ViewModel.MarkSelectEntry(SelectMode.EntryFromPurposeful());
        }
        else
        {
            ViewModel.MarkSelectEntry(SelectEntryKind.None);
        }

        _suppressMosaicSelection = true;
        try
        {
            GrdAssets.SelectionMode = SelectMode.ClickTogglesTile(on)
                ? ItemsViewSelectionMode.Multiple
                : ItemsViewSelectionMode.Single;
            if (on)
            {
                RestoreMosaicSelectionHighlights();
            }
        }
        finally
        {
            _suppressMosaicSelection = false;
        }

        ApplySelectBarOverflow(GrdSelectBar.ActualWidth);
    }

    private void GrdSelectBar_SizeChanged(object sender, SizeChangedEventArgs e) =>
        ApplySelectBarOverflow(e.NewSize.Width);

    /// <summary>
    /// Fold Move → Add to room → Tag selected… into ⋯ from the right (selection mockups v2).
    /// Sort stays in ⋯ for the whole select session.
    /// </summary>
    private void ApplySelectBarOverflow(double widthDip)
    {
        if (!ViewModel.IsSelectMode)
        {
            return;
        }

        var overflow = SelectCommandBar.ResolveOverflow(widthDip);
        BtnBarMove.Visibility = overflow.ShowMove ? Visibility.Visible : Visibility.Collapsed;
        BtnBarAddToRoom.Visibility = overflow.ShowAddToRoom ? Visibility.Visible : Visibility.Collapsed;
        // Tag CTA also needs selection; keep collapsed when ShowTagSelectedCta is false via IsEnabled+empty.
        var showTag = overflow.ShowTagSelected && ViewModel.ShowTagSelectedCta;
        BtnTagSelected.Visibility = showTag ? Visibility.Visible : Visibility.Collapsed;

        MnuBarOverflowMove.Visibility = overflow.ShowMove ? Visibility.Collapsed : Visibility.Visible;
        MnuBarOverflowAddToRoom.Visibility = overflow.ShowAddToRoom ? Visibility.Collapsed : Visibility.Visible;
        MnuBarOverflowTag.Visibility = (!overflow.ShowTagSelected && ViewModel.HasSelection)
            ? Visibility.Visible
            : Visibility.Collapsed;
        var anyFolded = SelectCommandBar.OverflowHasFoldedActions(overflow)
            || (!overflow.ShowTagSelected && ViewModel.HasSelection);
        MnuBarOverflowSep.Visibility = anyFolded ? Visibility.Visible : Visibility.Collapsed;
    }

    private void RestoreMosaicSelectionHighlights()
    {
        if (GpuMosaicActive)
        {
            GpuMosaic.NotifySelectionChanged();
            return;
        }

        var assets = ViewModel.Assets;
        for (var i = 0; i < assets.Count; i++)
        {
            var want = !assets[i].IsFolderHeader && assets[i].IsSelected;
            if (want == GrdAssets.IsSelected(i))
            {
                continue;
            }

            if (want)
            {
                GrdAssets.Select(i);
            }
            else
            {
                GrdAssets.Deselect(i);
            }
        }
    }

    private void GrdAssets_SelectionChanged(ItemsView sender, ItemsViewSelectionChangedEventArgs e)
    {
        // Section-toggle rebuild ignores ItemsView churn; highlights are reapplied
        // when the guard depth returns to 0 (clicks during a long rebuild are swallowed).
        if (_suppressMosaicSelection || _sectionToggleGuard.Depth > 0)
        {
            return;
        }

        var assets = ViewModel.Assets;
        var keep = new List<AssetItem>();
        var headerIndexes = new List<int>();
        for (var i = 0; i < assets.Count; i++)
        {
            if (!sender.IsSelected(i))
            {
                continue;
            }

            if (assets[i].IsFolderHeader)
            {
                headerIndexes.Add(i);
            }
            else
            {
                keep.Add(assets[i]);
            }
        }

        var arrow = _mosaicArrow;
        _mosaicArrow = VirtualKey.None;
        if (headerIndexes.Count == 0)
        {
            // Select mode: merge collapsed-section tiles so ItemsSource rebuild
            // cannot clear a view-only collapse selection.
            ViewModel.SetSelectionFromItemsView(keep);
            return;
        }

        _suppressMosaicSelection = true;
        try
        {
            foreach (var index in headerIndexes)
            {
                sender.Deselect(index);
            }

            if (keep.Count == 0 && arrow is VirtualKey.Left or VirtualKey.Right or VirtualKey.Up or VirtualKey.Down)
            {
                var step = arrow is VirtualKey.Left or VirtualKey.Up ? -1 : 1;
                var flags = assets.Select(item => item.IsFolderHeader).ToList();
                var next = FolderGroups.NextNonHeaderIndex(flags, headerIndexes[0], step);
                if (next >= 0)
                {
                    sender.Select(next);
                    keep.Add(assets[next]);
                }
            }

            if (keep.Count == 0)
            {
                for (var i = 0; i < assets.Count; i++)
                {
                    if (assets[i].IsFolderHeader || !assets[i].IsSelected)
                    {
                        continue;
                    }

                    sender.Select(i);
                    keep.Add(assets[i]);
                }
            }
        }
        finally
        {
            _suppressMosaicSelection = false;
        }

        // Even when keep is empty (header-only Select for focus), merge so
        // collapsed tiles are not wiped.
        ViewModel.SetSelectionFromItemsView(keep);
    }

    private void FolderGroupHeader_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        _mosaicArrow = VirtualKey.None;
        NoteHeaderGesture();
        e.Handled = true;
    }

    private static RangeSelectPointer ToRangePointer(PointerDeviceType type) => type switch
    {
        PointerDeviceType.Touch => RangeSelectPointer.Touch,
        PointerDeviceType.Pen => RangeSelectPointer.Pen,
        PointerDeviceType.Mouse => RangeSelectPointer.Mouse,
        _ => RangeSelectPointer.Other
    };

    private void GrdAssets_RangePressed(object sender, PointerRoutedEventArgs e)
    {
        _rangeConsumedTap = false;
        _lastPressWasMouse = e.Pointer.PointerDeviceType == PointerDeviceType.Mouse;
        _lastPressWasTouch = e.Pointer.PointerDeviceType == PointerDeviceType.Touch;
        // Touch/pen: force CanDrag off so ItemsView can pan. Mouse: hover already
        // pre-armed (press alone is too late for WinUI's first-drag sample).
        SyncMouseCanDragArm(e);

        // Prior modifier press never got Released/Canceled (drag off / Alt+Tab) —
        // lift suppress so this press / plain selection can reach the VM.
        if (MosaicModifierSelect.HasStaleModifierSuppress(_modifierSuppressPointerId))
        {
            ClearModifierSelectionSuppress(enqueueRestore: false);
        }

        if (TryDismissPreviewOverlayOnEmptyGrid(e.OriginalSource as DependencyObject))
        {
            e.Handled = true;
            return;
        }

        if (ViewModel.IsGalleryOverlayOpen)
        {
            return;
        }

        var host = MosaicInputHost;
        var point = e.GetCurrentPoint(host);
        if (e.Pointer.PointerDeviceType == PointerDeviceType.Mouse && !point.Properties.IsLeftButtonPressed)
        {
            return;
        }

        var item = GpuMosaicActive
            ? ResolveMosaicPressItem(e.OriginalSource, point.Position)
            : FindAssetItem(e.OriginalSource);
        if (item is null || item.IsFolderHeader)
        {
            return;
        }

        var ctrl = IsModifierKeyDown(VirtualKey.Control);
        var shift = IsModifierKeyDown(VirtualKey.Shift);
        if (MosaicModifierSelect.IsModifierClick(ctrl, shift))
        {
            if (TryHandleModifierClick(item, ctrl, shift, e.Pointer.PointerId))
            {
                e.Handled = true;
            }

            return;
        }

        if (!ViewModel.IsSelectMode)
        {
            return;
        }

        var checkboxHit = IsMultiSelectCheckBoxHit(e.OriginalSource as DependencyObject);
        // Checkbox: ItemsView toggles only that tile — never start a range session.
        if (SelectMode.DefersCheckboxToItemsView(checkboxHit))
        {
            return;
        }

        // Modifier-entered: plain tile-body click replaces + exits.
        // Purposeful: body toggle is ItemsView Multiple (ApplyTileBodyClick only
        // for replace path here — purposeful body clicks fall through).
        if (SelectMode.AppliesTileBodyClickPolicy(ViewModel.SelectEntryKind, checkboxHit)
            && SelectMode.TileBodyClickReplacesAndExits(ViewModel.SelectEntryKind))
        {
            ViewModel.ApplyTileBodyClick(item);
            e.Handled = true;
            return;
        }

        if (!RangeSelect.AllowsGesture(true, ViewModel.IsGalleryOverlayOpen, item.IsFolderHeader))
        {
            return;
        }

        // Pressing an already selected tile with the mouse drags the selection to a folder instead.
        if (AssetDrag.YieldsRangeSelect(_lastPressWasMouse, item.IsSelected))
        {
            return;
        }

        var index = ViewModel.Assets.IndexOf(item);
        if (index < 0)
        {
            return;
        }

        _rangeSelect = new RangeSelectSession(ToRangePointer(e.Pointer.PointerDeviceType), index);
        _rangePressMs = Environment.TickCount64;
        _rangePressPoint = point.Position;
        _rangePointerId = e.Pointer.PointerId;
        _rangePointer = e.Pointer;
        _rangeCaptured = false;
    }

    private static bool IsModifierKeyDown(VirtualKey key) =>
        InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down)
        || (key == VirtualKey.Control
            && (InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.LeftControl)
                    .HasFlag(CoreVirtualKeyStates.Down)
                || InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.RightControl)
                    .HasFlag(CoreVirtualKeyStates.Down)))
        || (key == VirtualKey.Shift
            && (InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.LeftShift)
                    .HasFlag(CoreVirtualKeyStates.Down)
                || InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.RightShift)
                    .HasFlag(CoreVirtualKeyStates.Down)));

    private static bool IsMultiSelectCheckBoxHit(DependencyObject? source)
    {
        for (var current = source; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (current is CheckBox)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Shift / Ctrl / Ctrl+Shift click — auto-enter select mode and apply
    /// Explorer-style range / toggle / range-add. Still avoids Extended mode.
    /// Ctrl uses a deterministic model target; ItemsView Multiple's own pointer
    /// toggle is suppressed through PointerReleased (not merely the next
    /// dispatcher turn) so Released cannot undo membership (Wimbly: model 5
    /// through Dispatch2, chrome snaps to 4 after Released).
    /// </summary>
    private bool TryHandleModifierClick(AssetItem item, bool ctrl, bool shift, uint pointerId)
    {
        if (ViewModel.IsGalleryOverlayOpen || item.IsFolderHeader)
        {
            return false;
        }

        if (!ViewModel.IsSelectMode
            && !SelectMode.EnterFromModifierClick(
                false, ViewModel.IsGalleryOverlayOpen, item.IsFolderHeader))
        {
            return false;
        }

        ViewModel.EnsureSelectMode(SelectMode.EntryFromModifier());
        _suppressMosaicSelection = true;
        _modifierSuppressPointerId = pointerId;
        try
        {
            GrdAssets.SelectionMode = ItemsViewSelectionMode.Multiple;
            if (MosaicModifierSelect.AddsRangeToSelection(ctrl, shift))
            {
                ViewModel.SelectAsset(item, toggle: false, range: true, addRange: true);
            }
            else if (MosaicModifierSelect.RangesFromAnchor(ctrl, shift))
            {
                ViewModel.SelectAsset(item, toggle: false, range: true);
            }
            else if (MosaicModifierSelect.TogglesOneTile(ctrl, shift))
            {
                // Model state before ItemsView's deferred Multiple toggle.
                var wantSelected = MosaicModifierSelect.CtrlClickWantsSelected(item.IsSelected);

                // First Ctrl+click while Single: keep the preview tile, then set target.
                if (ViewModel.SelectionCount <= 1
                    && ViewModel.SelectedAsset is { IsFolderHeader: false } one
                    && !ReferenceEquals(one, item)
                    && !one.IsSelected)
                {
                    ViewModel.SelectAsset(one, toggle: false);
                }

                ViewModel.SetAssetSelected(item, wantSelected);
            }

            RestoreMosaicSelectionHighlights();
        }
        catch
        {
            _suppressMosaicSelection = false;
            _modifierSuppressPointerId = null;
            throw;
        }

        // Re-stamp on next turn; keep suppress until PointerReleased.
        DispatcherQueue.TryEnqueue(RestoreMosaicSelectionHighlights);

        return true;
    }

    private void GrdAssets_RangeMoved(object sender, PointerRoutedEventArgs e)
    {
        // Pre-arm CanDrag while the mouse hovers a tile so the first drag works.
        SyncMouseCanDragArm(e);

        if (_rangeSelect is null || e.Pointer.PointerId != _rangePointerId)
        {
            return;
        }

        var point = e.GetCurrentPoint(MosaicInputHost);
        var dx = point.Position.X - _rangePressPoint.X;
        var dy = point.Position.Y - _rangePressPoint.Y;
        var elapsed = (int)(Environment.TickCount64 - _rangePressMs);
        if (!_rangeSelect.IsActive)
        {
            if (RangeSelect.CancelsHold(_rangeSelect.Pointer, elapsed, dx, dy))
            {
                EndRangeSelect(e.Pointer);
                return;
            }

            if (!_rangeSelect.TryActivate(elapsed, dx, dy))
            {
                return;
            }
        }

        if (_rangeSelect.RequiresPointerCapture)
        {
            CaptureRangePointer(e.Pointer);
        }

        ApplyRangeHover(e, liveDrag: true);
        e.Handled = true;
    }

    private void GrdAssets_RangeHolding(object sender, HoldingRoutedEventArgs e)
    {
        if (ViewModel.IsGalleryOverlayOpen)
        {
            return;
        }

        if (!ViewModel.IsSelectMode)
        {
            if (e.HoldingState != HoldingState.Started)
            {
                return;
            }

            var holdItem = GpuMosaicActive
                ? ResolveMosaicPressItem(e.OriginalSource, e.GetPosition(GpuMosaic))
                : FindAssetItem(e.OriginalSource);
            if (holdItem is null
                || !SelectMode.EnterFromHold(false, ViewModel.IsGalleryOverlayOpen, holdItem.IsFolderHeader))
            {
                return;
            }

            ViewModel.SelectAsset(holdItem, toggle: false);
            ViewModel.EnsureSelectMode(SelectMode.EntryFromPurposeful());
            RestoreMosaicSelectionHighlights();
            // Enter-select hold: suppress system ContextRequested so the menu
            // does not open on the same press that entered select mode.
            if (_lastPressWasTouch)
            {
                _suppressTouchContextFlyout = true;
            }

            e.Handled = true;
            return;
        }

        // Select mode: long-press opens the batch ContextFlyout (ContextRequested).
        // Do not activate range on Holding alone — touch range still starts via
        // PointerMoved after hold+slop (RangeSelect.ActivatesDrag).
        if (_rangeSelect is null)
        {
            return;
        }

        if (e.HoldingState == HoldingState.Canceled && !_rangeSelect.IsActive)
        {
            EndRangeSelect(null);
            return;
        }

        if (e.HoldingState == HoldingState.Started)
        {
            // Allow ContextRequested for this touch hold (batch menu).
            _suppressTouchContextFlyout = false;
            return;
        }
    }

    private void GrdAssets_RangeReleased(object sender, PointerRoutedEventArgs e)
    {
        // Clear any prior arm, then re-arm if the mouse is still over a tile
        // (so the next drag does not need an extra hover move).
        DisarmCanDrag();
        SyncMouseCanDragArm(e);

        if (MosaicModifierSelect.EndsModifierSuppress(_modifierSuppressPointerId, e.Pointer.PointerId))
        {
            ClearModifierSelectionSuppress(enqueueRestore: true);
        }

        if (_rangeSelect is null || e.Pointer.PointerId != _rangePointerId)
        {
            return;
        }

        if (_rangeSelect.IsActive)
        {
            ApplyRangeHover(e, liveDrag: false);
            _rangeConsumedTap = true;
            _rangeConsumedFrom = _rangeSelect.AnchorIndex;
            _rangeConsumedTo = _rangeSelect.EndIndex;
            e.Handled = true;
        }

        EndRangeSelect(e.Pointer);
    }

    private void GrdAssets_RangeTapped(object sender, TappedRoutedEventArgs e)
    {
        if (!_rangeConsumedTap)
        {
            return;
        }

        _rangeConsumedTap = false;
        var indexes = RangeSelect.ContiguousIndexes(MosaicHeaderFlags(), _rangeConsumedFrom, _rangeConsumedTo);
        ApplyRangeIndexes(indexes, liveDrag: false, _rangeConsumedFrom, _rangeConsumedTo);
    }

    private void GrdAssets_RangeCaptureLost(object sender, PointerRoutedEventArgs e)
    {
        DisarmCanDrag();

        if (MosaicModifierSelect.EndsModifierSuppress(_modifierSuppressPointerId, e.Pointer.PointerId))
        {
            ClearModifierSelectionSuppress(enqueueRestore: true);
        }

        if (_rangeSelect is not null && e.Pointer.PointerId == _rangePointerId)
        {
            if (_rangeSelect.IsActive)
            {
                var from = _rangeSelect.AnchorIndex;
                var to = _rangeSelect.EndIndex;
                var indexes = RangeSelect.ContiguousIndexes(MosaicHeaderFlags(), from, to);
                EndRangeSelect(null);
                ApplyRangeIndexes(indexes, liveDrag: false, from, to);
                return;
            }

            EndRangeSelect(null);
        }
    }

    private void GrdAssets_RangeCanceled(object sender, PointerRoutedEventArgs e)
    {
        if (MosaicModifierSelect.EndsModifierSuppress(_modifierSuppressPointerId, e.Pointer.PointerId))
        {
            ClearModifierSelectionSuppress(enqueueRestore: true);
        }

        if (_rangeSelect is not null && e.Pointer.PointerId == _rangePointerId)
        {
            EndRangeSelect(null);
        }
    }

    private void ApplyRangeHover(PointerRoutedEventArgs e, bool liveDrag)
    {
        if (_rangeSelect is null)
        {
            return;
        }

        var hover = HitMosaicItem(e);
        var hoverIndex = hover is null ? _rangeSelect.EndIndex : ViewModel.Assets.IndexOf(hover);
        ApplyRangeIndexes(_rangeSelect.Highlight(MosaicHeaderFlags(), hoverIndex), liveDrag);
    }

    private IReadOnlyList<bool> MosaicHeaderFlags() =>
        ViewModel.Assets.Select(asset => asset.IsFolderHeader).ToList();

    private void ApplyRangeIndexes(IReadOnlyList<int> indexes, bool liveDrag, int? from = null, int? to = null)
    {
        if (GpuMosaicActive)
        {
            if (from is not null && to is not null)
            {
                ViewModel.ApplyMosaicRange(from.Value, to.Value, RangeSelect.LoadsPreview(liveDrag));
            }
            else if (_rangeSelect is not null)
            {
                ViewModel.ApplyMosaicRange(
                    _rangeSelect.AnchorIndex,
                    _rangeSelect.EndIndex,
                    RangeSelect.LoadsPreview(liveDrag));
            }

            GpuMosaic.NotifySelectionChanged();
            return;
        }

        _suppressMosaicSelection = true;
        try
        {
            var want = indexes.ToHashSet();
            for (var i = 0; i < ViewModel.Assets.Count; i++)
            {
                var on = want.Contains(i);
                if (on == GrdAssets.IsSelected(i))
                {
                    continue;
                }

                if (on)
                {
                    GrdAssets.Select(i);
                }
                else
                {
                    GrdAssets.Deselect(i);
                }
            }
        }
        finally
        {
            _suppressMosaicSelection = false;
        }

        if (from is not null && to is not null)
        {
            ViewModel.ApplyMosaicRange(from.Value, to.Value, RangeSelect.LoadsPreview(liveDrag));
        }
        else if (_rangeSelect is not null)
        {
            ViewModel.ApplyMosaicRange(
                _rangeSelect.AnchorIndex,
                _rangeSelect.EndIndex,
                RangeSelect.LoadsPreview(liveDrag));
        }
    }

    private AssetItem? HitMosaicItem(PointerRoutedEventArgs e)
    {
        if (GpuMosaicActive)
        {
            var gpuLocal = e.GetCurrentPoint(GpuMosaic).Position;
            var idx = GpuMosaic.HitTestIndex(gpuLocal.X, gpuLocal.Y);
            if ((uint)idx < (uint)ViewModel.Assets.Count)
            {
                return ViewModel.Assets[idx];
            }

            return null;
        }

        var local = e.GetCurrentPoint(GrdAssets).Position;
        var origin = GrdAssets.TransformToVisual(null).TransformPoint(default);
        var (x, y) = RangeSelect.ToWindowPoint(local.X, local.Y, origin.X, origin.Y);
        var windowPoint = new Windows.Foundation.Point(x, y);
        foreach (var hit in VisualTreeHelper.FindElementsInHostCoordinates(windowPoint, GrdAssets))
        {
            var item = FindAssetItem(hit);
            if (item is not null)
            {
                return item;
            }
        }

        return FindAssetItem(e.OriginalSource);
    }

    private void CaptureRangePointer(Pointer? pointer)
    {
        pointer ??= _rangePointer;
        if (pointer is null || _rangeCaptured)
        {
            return;
        }

        _rangeCaptured = MosaicInputHost.CapturePointer(pointer);
        _rangePointer = pointer;
    }

    private void EndRangeSelect(Pointer? pointer)
    {
        var release = pointer ?? _rangePointer;
        _rangeSelect = null;
        _rangePointerId = 0;
        _rangePointer = null;
        _rangeCaptured = false;

        if (release is not null)
        {
            try
            {
                MosaicInputHost.ReleasePointerCapture(release);
            }
            catch (ArgumentException)
            {
                // Not captured.
            }
        }
    }

    private void FolderGroupHeader_Tapped(object sender, TappedRoutedEventArgs e)
    {
        var header = FindAssetItem(sender) ?? FindAssetItem(e.OriginalSource);
        if (header is not { IsFolderHeader: true })
        {
            return;
        }

        NoteHeaderGesture();
        RequestMosaicFocusAfterNav();
        ViewModel.SelectFolderGroup(header);
        e.Handled = true;
    }

    private void NoteHeaderGesture() => _headerGestureAtMs = Environment.TickCount64;

    private long MillisecondsSinceHeaderGesture() =>
        _headerGestureAtMs < 0 ? -1 : Environment.TickCount64 - _headerGestureAtMs;

    private void BcrPath_ItemClicked(BreadcrumbBar sender, BreadcrumbBarItemClickedEventArgs args)
    {
        if (args.Item is PathCrumb crumb)
        {
            RequestMosaicFocusAfterNav();
            ViewModel.NavigateBreadcrumb(crumb);
        }
    }

    /// <summary>
    /// After folder / breadcrumb / section nav, prefer ItemsView built-in arrow
    /// selection — focus must leave TreFolders so GrdAssets receives keys.
    /// </summary>
    private void RequestMosaicFocusAfterNav() => _focusMosaicAfterNav = true;

    private void ClearMosaicFocusAfterNav() => _focusMosaicAfterNav = false;

    private void TryFocusMosaicAfterNav()
    {
        if (!_focusMosaicAfterNav || ViewModel.IsGalleryOverlayOpen)
        {
            return;
        }

        // Empty mosaic / nav complete with 0 assets — do not leave a stale request.
        if (ViewModel.Assets.Count == 0)
        {
            ClearMosaicFocusAfterNav();
            return;
        }

        ClearMosaicFocusAfterNav();
        DispatcherQueue.TryEnqueue(() =>
        {
            if (ViewModel.IsGalleryOverlayOpen || XamlRoot is null)
            {
                return;
            }

            var focused = Microsoft.UI.Xaml.Input.FocusManager.GetFocusedElement(XamlRoot);
            // Reuse FocusIsTextInput (search / AutoSuggest / text boxes); skip open dialogs.
            if (FocusIsTextInput(focused) || HasOpenContentDialog())
            {
                return;
            }

            GrdAssets.Focus(FocusState.Programmatic);
        });
    }

    /// <summary>True when a ContentDialog (or similar) popup is open over this root.</summary>
    private bool HasOpenContentDialog()
    {
        if (XamlRoot is null)
        {
            return false;
        }

        foreach (var popup in VisualTreeHelper.GetOpenPopupsForXamlRoot(XamlRoot))
        {
            if (popup.Child is ContentDialog)
            {
                return true;
            }

            if (popup.Child is DependencyObject root && FindDescendant<ContentDialog>(root) is not null)
            {
                return true;
            }
        }

        return false;
    }

    private void AsbSearch_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        ViewModel.SearchQuery = sender.Text;
        ViewModel.SearchCommand.Execute(null);
    }

    private void AsbAssignTag_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput)
        {
            return;
        }

        ViewModel.TagQuery = sender.Text ?? "";
        // Paste/list mode clears TagQuery asynchronously after committing pending chips —
        // re-sync so the box does not keep the pasted string.
        DispatcherQueue.TryEnqueue(() =>
        {
            if (!string.Equals(AsbAssignTag.Text, ViewModel.TagQuery, StringComparison.Ordinal))
            {
                AsbAssignTag.Text = ViewModel.TagQuery;
            }
        });
    }

    private void AsbAssignTag_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        // Owned list (not ASB popup): ↓ moves into the first suggestion row.
        if (e.Key != VirtualKey.Down
            || !ViewModel.ShowTagSuggestions
            || LstTagSuggestions.Items.Count == 0)
        {
            return;
        }

        LstTagSuggestions.SelectedIndex = 0;
        _ = LstTagSuggestions.Focus(FocusState.Keyboard);
        e.Handled = true;
    }

    private void LstTagSuggestions_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is not TagPickItem pick)
        {
            return;
        }

        ApplyTagSuggestion(pick);
    }

    private void LstTagSuggestions_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter || LstTagSuggestions.SelectedItem is not TagPickItem pick)
        {
            return;
        }

        ApplyTagSuggestion(pick);
        e.Handled = true;
    }

    private void ApplyTagSuggestion(TagPickItem pick)
    {
        ViewModel.SelectedPickTag = pick.IsCreateRow ? null : pick;
        ViewModel.TagQuery = pick.Name;
        AsbAssignTag.Text = pick.Name;
        ViewModel.ApplyPendingTagsCommand.Execute(null);
    }

    private void BtnAssignTag_Click(object sender, RoutedEventArgs e)
    {
        if (!string.Equals(ViewModel.TagQuery, AsbAssignTag.Text ?? "", StringComparison.Ordinal))
        {
            ViewModel.TagQuery = AsbAssignTag.Text ?? "";
        }

        ViewModel.ApplyPendingTagsCommand.Execute(null);
    }

    private void AsbAssignTag_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        // Prefer an explicit list selection (↑↓) when Enter is pressed from the box.
        if (LstTagSuggestions.SelectedItem is TagPickItem selected)
        {
            ApplyTagSuggestion(selected);
            return;
        }

        // Else first match row (Create is last) so Enter never creates while a match exists.
        var firstMatch = ViewModel.TagSuggestions.FirstOrDefault(t => !t.IsCreateRow);
        if (firstMatch is not null)
        {
            ApplyTagSuggestion(firstMatch);
            return;
        }

        if (!string.Equals(ViewModel.TagQuery, sender.Text ?? "", StringComparison.Ordinal))
        {
            ViewModel.TagQuery = sender.Text ?? "";
        }

        ViewModel.ApplyPendingTagsCommand.Execute(null);
    }

    private void GrdAssets_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e) =>
        TryOpenOverlayFromDoubleTap(sender, e);

    private void AssetItem_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e) =>
        TryOpenOverlayFromDoubleTap(sender, e);

    private void TryOpenOverlayFromDoubleTap(object? source, DoubleTappedRoutedEventArgs e)
    {
        AssetItem? item = null;
        if (GpuMosaicActive)
        {
            item = ResolveMosaicPressItem(e.OriginalSource, e.GetPosition(GpuMosaic));
        }

        item ??= FindAssetItem(source) ?? FindAssetItem(e.OriginalSource);
        if (!GalleryMedia.ShouldOpenOverlayFromDoubleTap(
                item?.IsFolderHeader == true,
                MillisecondsSinceHeaderGesture()))
        {
            e.Handled = true;
            return;
        }

        if (item is null)
        {
            return;
        }

        OpenOverlayFor(item);
        e.Handled = true;
    }

    private void GrdAssets_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key is VirtualKey.Left or VirtualKey.Right or VirtualKey.Up or VirtualKey.Down)
        {
            _mosaicArrow = e.Key;
        }

        if (GalleryScale.ClosesDetailsFirst(
                ViewModel.OverlayGallery?.ShowDetails == true,
                (int)e.Key)
            && ViewModel.OverlayGallery?.TryCloseDetailsFirst() == true)
        {
            BtnGalleryImageInfo.Focus(FocusState.Programmatic);
            e.Handled = true;
            return;
        }

        if (GalleryScale.ClosesOverlay(ViewModel.IsGalleryOverlayOpen, (int)e.Key)
            && OverlayMeshMaterialsOpen)
        {
            CloseOverlayMeshMaterials();
            e.Handled = true;
            return;
        }

        if (GalleryScale.ClosesOverlay(ViewModel.IsGalleryOverlayOpen, (int)e.Key))
        {
            ViewModel.CloseOverlayCommand.Execute(null);
            e.Handled = true;
            return;
        }

        var typing = FocusIsTextInput(e.OriginalSource);
        var controlDown = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control)
            .HasFlag(CoreVirtualKeyStates.Down);

        // Ctrl+A — select all mosaic assets including collapsed sections.
        if (GalleryMedia.ShouldSelectAllMosaic(
                ViewModel.IsGalleryOverlayOpen,
                typing,
                controlDown,
                (int)e.Key))
        {
            ViewModel.SelectAllMosaicAssets();
            RestoreMosaicSelectionHighlights();
            e.Handled = true;
            return;
        }

        // Esc → ClearSelectionAndExit is handled once on LibraryRoot_PreviewKeyDown (Organize.cs).

        var shiftDown = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift)
            .HasFlag(CoreVirtualKeyStates.Down);
        if (!typing
            && !ViewModel.IsGalleryOverlayOpen
            && TryHandleMosaicModifierKey(e.Key, controlDown, shiftDown))
        {
            e.Handled = true;
            return;
        }

        if (!typing
            && !ViewModel.IsGalleryOverlayOpen
            && GpuMosaicActive
            && !controlDown
            && !shiftDown
            && e.Key is VirtualKey.Left or VirtualKey.Right or VirtualKey.Up or VirtualKey.Down)
        {
            var flags = ViewModel.Assets.Select(a => a.IsFolderHeader).ToList();
            var focus = ViewModel.SelectionFocus
                ?? ViewModel.SelectedAsset
                ?? ViewModel.Assets.FirstOrDefault(a => !a.IsFolderHeader);
            if (focus is not null && !focus.IsFolderHeader)
            {
                var focusIndex = ViewModel.Assets.IndexOf(focus);
                if (focusIndex >= 0)
                {
                    var slots = TryBuildMosaicSlots();
                    var next = MosaicModifierSelect.StepFocus(flags, slots, focusIndex, (int)e.Key);
                    if (next >= 0)
                    {
                        var target = ViewModel.Assets[next];
                        ViewModel.SelectAsset(target, toggle: false);
                        ViewModel.SetSelectionFocus(target);
                        BringMosaicIndexIntoView(next);
                        e.Handled = true;
                        return;
                    }
                }
            }
        }

        if (!typing
            && !ViewModel.IsGalleryOverlayOpen
            && GpuMosaicActive
            && !controlDown
            && !shiftDown)
        {
            var scrollTo = e.Key switch
            {
                VirtualKey.PageDown => GpuMosaic.VerticalOffset + GpuMosaic.ViewportHeight,
                VirtualKey.PageUp => GpuMosaic.VerticalOffset - GpuMosaic.ViewportHeight,
                VirtualKey.Home => 0d,
                VirtualKey.End => double.MaxValue,
                _ => double.NaN
            };
            if (!double.IsNaN(scrollTo))
            {
                GpuMosaic.ScrollTo(scrollTo);
                e.Handled = true;
                return;
            }
        }

        var item = FindAssetItem(e.OriginalSource)
            ?? ViewModel.SelectedAsset
            ?? ViewModel.Assets.FirstOrDefault(asset => !asset.IsFolderHeader);

        if (item is { IsFolderHeader: true }
            && e.Key == VirtualKey.Enter
            && !ViewModel.IsGalleryOverlayOpen
            && !typing)
        {
            RequestMosaicFocusAfterNav();
            ViewModel.SelectFolderGroup(item);
            e.Handled = true;
            return;
        }

        if (item is { IsFolderHeader: true }
            && GalleryMedia.ShouldToggleFolderCollapse(
                ViewModel.IsGalleryOverlayOpen,
                typing,
                true,
                item.IsFolderCollapsed,
                (int)e.Key))
        {
            ViewModel.ToggleFolderSectionCommand.Execute(item);
            e.Handled = true;
            return;
        }

        var openSpace = GalleryMedia.ShouldOpenOverlayFromSpace(
            ViewModel.IsGalleryOverlayOpen,
            typing,
            item?.IsFolderHeader == true,
            (int)e.Key);
        var openEnter = GalleryMedia.ShouldOpenOverlayFromEnter(
            ViewModel.IsGalleryOverlayOpen,
            typing,
            item?.IsFolderHeader == true,
            (int)e.Key);
        if (!openSpace && !openEnter)
        {
            return;
        }

        if (item is null || item.IsFolderHeader)
        {
            return;
        }

        OpenOverlayFor(item);
        e.Handled = true;
    }

    private void GrdAssets_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        // handledEventsToo: ItemsView / ItemContainer may mark KeyDown Handled.
        // Same path as Move (M) so T still reaches Add tags when mosaic has focus.
        if (TryHandleMosaicMoveKey(e) || TryHandleAddTagsKey(e))
        {
            e.Handled = true;
        }
    }

    /// <summary>
    /// Shift/Ctrl arrows, Ctrl/Shift+Space — Explorer-style mosaic selection
    /// without WinUI Extended mode. Up/Down use justified row stride.
    /// </summary>
    private bool TryHandleMosaicModifierKey(VirtualKey key, bool ctrl, bool shift)
    {
        var keyCode = (int)key;
        var flags = ViewModel.Assets.Select(a => a.IsFolderHeader).ToList();
        if (flags.Count == 0)
        {
            return false;
        }

        var focus = ViewModel.SelectionFocus
            ?? ViewModel.SelectedAsset
            ?? ViewModel.Assets.FirstOrDefault(a => !a.IsFolderHeader);
        if (focus is null || focus.IsFolderHeader)
        {
            return false;
        }

        var focusIndex = ViewModel.Assets.IndexOf(focus);
        if (focusIndex < 0)
        {
            return false;
        }

        if (MosaicModifierSelect.TogglesWithCtrlSpace(ctrl, shift, keyCode))
        {
            ViewModel.EnsureSelectMode(SelectMode.EntryFromModifier());
            ViewModel.SelectAsset(focus, toggle: true);
            RestoreMosaicSelectionHighlights();
            return true;
        }

        if (MosaicModifierSelect.RangesWithShiftSpace(ctrl, shift, keyCode))
        {
            ViewModel.EnsureSelectMode(SelectMode.EntryFromModifier());
            ViewModel.SelectAsset(focus, toggle: false, range: true);
            RestoreMosaicSelectionHighlights();
            return true;
        }

        var slots = TryBuildMosaicSlots();
        int Step() => MosaicModifierSelect.StepFocus(flags, slots, focusIndex, keyCode);

        if (MosaicModifierSelect.MovesFocusOnly(shift, ctrl, keyCode))
        {
            var next = Step();
            if (next < 0)
            {
                return true;
            }

            var target = ViewModel.Assets[next];
            ViewModel.SetSelectionFocus(target);
            BringMosaicIndexIntoView(next);
            return true;
        }

        if (MosaicModifierSelect.AddsRangeWithCtrlShiftArrow(shift, ctrl, keyCode))
        {
            var next = Step();
            if (next < 0)
            {
                return true;
            }

            var target = ViewModel.Assets[next];
            ViewModel.EnsureSelectMode(SelectMode.EntryFromModifier());
            ViewModel.SelectAsset(target, toggle: false, range: true, addRange: true);
            RestoreMosaicSelectionHighlights();
            BringMosaicIndexIntoView(next);
            return true;
        }

        if (MosaicModifierSelect.ExtendsWithShiftArrow(shift, ctrl, keyCode))
        {
            var next = Step();
            if (next < 0)
            {
                return true;
            }

            var target = ViewModel.Assets[next];
            ViewModel.EnsureSelectMode(SelectMode.EntryFromModifier());
            ViewModel.SelectAsset(target, toggle: false, range: true);
            RestoreMosaicSelectionHighlights();
            BringMosaicIndexIntoView(next);
            return true;
        }

        return false;
    }

    /// <summary>Justified slots for Up/Down row stride (same math as thumb plan).</summary>
    private IReadOnlyList<MosaicSlot>? TryBuildMosaicSlots()
    {
        var width = GpuMosaicActive ? GpuMosaic.ViewportWidth : GrdAssets.ActualWidth;
        if (width < 1 || ViewModel.Assets.Count == 0)
        {
            return null;
        }

        var specs = new MosaicSpec[ViewModel.Assets.Count];
        for (var i = 0; i < ViewModel.Assets.Count; i++)
        {
            var asset = ViewModel.Assets[i];
            specs[i] = asset.IsFolderHeader
                ? new MosaicSpec(
                    MosaicSlotKind.FullHeader,
                    0,
                    asset.IsFolderCollapsed,
                    MosaicRows.MiniHeaderWidth(asset.FolderGroupTitle, asset.FolderItemCount))
                : new MosaicSpec(MosaicSlotKind.Asset, MosaicRows.ClampTileAspect(asset.AspectRatio));
        }

        return MosaicRows.Layout(
            specs,
            width,
            ViewModel.MosaicRowHeight,
            MosaicLayout.ItemSpacing,
            MosaicLayout.HeaderHeight,
            MosaicLayout.CaptionHeight);
    }

    private void BringMosaicIndexIntoView(int index)
    {
        if ((uint)index >= (uint)ViewModel.Assets.Count)
        {
            return;
        }

        if (GpuMosaicActive)
        {
            GpuMosaic.SetFocusIndex(index);
            GpuMosaic.ScrollIndexIntoView(index);
            GpuMosaic.NotifySelectionChanged();
            return;
        }

        _suppressMosaicSelection = true;
        try
        {
            var tag = ViewModel.Assets[index].MosaicTag;
            if (string.IsNullOrEmpty(tag))
            {
                return;
            }

            var container = FindRealizedItemContainerByTag(GrdAssets, tag);
            container?.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = false });
        }
        finally
        {
            _suppressMosaicSelection = false;
            RestoreMosaicSelectionHighlights();
        }
    }

    /// <summary>
    /// Double-tap, Enter, and UIA InvokePattern (not a single pointer tap while
    /// SelectionMode is Single/Multiple — see ItemsView.CanRaiseItemInvoked).
    /// </summary>
    private void GrdAssets_ItemInvoked(ItemsView sender, ItemsViewItemInvokedEventArgs e)
    {
        if (e.InvokedItem is not AssetItem item)
        {
            return;
        }

        if (item.IsFolderHeader)
        {
            RequestMosaicFocusAfterNav();
            ViewModel.SelectFolderGroup(item);
            return;
        }

        if (!GalleryMedia.ShouldOpenOverlayFromItemInvoke(
                ViewModel.IsGalleryOverlayOpen,
                item.IsFolderHeader))
        {
            return;
        }

        OpenOverlayFor(item);
    }

    private void OpenOverlayFor(AssetItem item)
    {
        if (item.IsFolderHeader)
        {
            return;
        }

        EnsureSelectedForContext(item);
        ViewModel.OpenOverlayCommand.Execute(item);
    }

    private AssetItem? FindAssetItem(object? source)
    {
        for (var current = source as DependencyObject; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (current is not FrameworkElement element)
            {
                continue;
            }

            if (element.DataContext is AssetItem bound)
            {
                return bound;
            }

            var key = GalleryMedia.FindAssetId(element.Tag, element.DataContext);
            if (string.IsNullOrEmpty(key))
            {
                continue;
            }

            var match = ViewModel.Assets.FirstOrDefault(item =>
                GalleryMedia.MatchesMosaicKey(item.Id, item.MosaicTag, key));
            if (match is not null)
            {
                return match;
            }
        }

        return null;
    }

    private void AssetItem_RightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        _suppressTouchContextFlyout = false;
        var item = FindAssetItem(sender) ?? FindAssetItem(e.OriginalSource);
        if (item is null || !TouchGestures.OpensContextFromRightClick(item.IsFolderHeader))
        {
            e.Handled = true;
            return;
        }

        EnsureSelectedForContext(item);
    }

    private void AssetItem_ContextRequested(object sender, ContextRequestedEventArgs e)
    {
        // Shift+F10 / Menu: no pointer position — clear stale touch so the menu opens.
        var hasPointer = e.TryGetPosition(sender as UIElement, out _);
        if (!hasPointer)
        {
            _lastPressWasTouch = false;
            _suppressTouchContextFlyout = false;
        }

        // Outside select mode, touch long-press enters select — not the menu.
        // In select mode, touch long-press opens the batch ContextFlyout.
        var allowTouch = TouchGestures.OpensContextFromTouchHold(ViewModel.IsSelectMode);
        if ((TouchGestures.SuppressesContextForTouch(_lastPressWasTouch, hasPointer)
                || _suppressTouchContextFlyout)
            && !allowTouch)
        {
            _suppressTouchContextFlyout = false;
            e.Handled = true;
            return;
        }

        _suppressTouchContextFlyout = false;
        var item = FindAssetItem(sender) ?? FindAssetItem(e.OriginalSource);
        if (item is null || !TouchGestures.OpensContextFromRightClick(item.IsFolderHeader))
        {
            e.Handled = true;
            return;
        }

        EnsureSelectedForContext(item);
    }

    /// <summary>it-01: stamp Implied by… header + Filter by {name}; disable Edit without a source.</summary>
    private void ImpliedChipMenu_Opening(object sender, object e)
    {
        if (sender is not MenuFlyout flyout)
        {
            return;
        }

        var chip = flyout.Target is FrameworkElement { Tag: AssignedTagItem bound }
            ? bound
            : flyout.Target is FrameworkElement fe
                ? fe.DataContext as AssignedTagItem
                : null;
        if (chip is null)
        {
            return;
        }

        foreach (var entry in flyout.Items)
        {
            if (entry is not MenuFlyoutItem item || item.Tag is not string kind)
            {
                continue;
            }

            switch (kind)
            {
                case "header":
                    item.Text = ImpliedChipMenu.HeaderText(chip.NearestImpliedByName);
                    break;
                case "filter":
                    item.Text = ImpliedChipMenu.FilterByLabel(chip.TagName);
                    break;
                case "edit":
                    item.IsEnabled = ImpliedChipMenu.CanEditRule(chip.NearestImpliedById);
                    break;
            }
        }
    }

    private void AssetMenu_Opening(object sender, object e)
    {
        if (sender is not MenuFlyout flyout)
        {
            return;
        }

        var allowTouch = TouchGestures.OpensContextFromTouchHold(ViewModel.IsSelectMode);
        if ((_suppressTouchContextFlyout
                || TouchGestures.SuppressesContextForTouch(_lastPressWasTouch, hasPointerPosition: true))
            && !allowTouch)
        {
            _suppressTouchContextFlyout = false;
            flyout.Hide();
            return;
        }

        _suppressTouchContextFlyout = false;
        var item = flyout.Target is FrameworkElement target ? FindAssetItem(target) : null;
        if (item is null || !TouchGestures.OpensContextFromRightClick(item.IsFolderHeader))
        {
            flyout.Hide();
            return;
        }

        EnsureSelectedForContext(item);
        ConfigureAssetMenu(flyout);
        PopulateMoveRecents(flyout);
    }

    /// <summary>
    /// Single-tile menu vs select-mode batch menu (header + Keep/Reject/…/Clear).
    /// Batch shows Add to room disabled (Rooms backend still queued). Menu role uses
    /// <c>Tag</c> (not AutomationId) for batch chrome. Count comes from <c>_selection</c>.
    /// </summary>
    private void ConfigureAssetMenu(MenuFlyout flyout)
    {
        var batch = ViewModel.IsSelectMode;
        var count = ViewModel.SelectionCount;
        var collapsed = ViewModel.CountCollapsedSelected();
        var showHeader = batch && count > 0;
        foreach (var entry in flyout.Items)
        {
            var id = entry is FrameworkElement fe
                ? fe.Tag as string ?? AutomationProperties.GetAutomationId(fe)
                : "";
            switch (id)
            {
                case "MnuBatchHeader":
                    if (entry is MenuFlyoutItem header)
                    {
                        header.Text = SelectMode.BatchMenuHeader(count, collapsed);
                        AutomationProperties.SetName(
                            header,
                            string.IsNullOrEmpty(header.Text) ? "Selection count" : header.Text);
                    }

                    entry.Visibility = showHeader ? Visibility.Visible : Visibility.Collapsed;
                    break;
                case "MnuBatchHeaderSep":
                    entry.Visibility = showHeader ? Visibility.Visible : Visibility.Collapsed;
                    break;
                case "MnuKeep":
                case "MnuSelectAll":
                case "MnuClearSelection":
                case "MnuBatchTailSep":
                    entry.Visibility = batch ? Visibility.Visible : Visibility.Collapsed;
                    break;
                case "MnuReject":
                    entry.Visibility = batch ? Visibility.Visible : Visibility.Collapsed;
                    if (entry is MenuFlyoutItem reject)
                    {
                        ApplyCriticalMenuForeground(reject, batch);
                    }

                    break;
                case "MnuOpen":
                case "MnuOpenInNewWindow":
                case "MnuShowInExplorer":
                case "MnuCopyPath":
                    entry.Visibility = batch ? Visibility.Collapsed : Visibility.Visible;
                    break;
                case "MnuAddToRoom":
                    // Visible in both menus; disabled in batch until Rooms backend is ready.
                    entry.Visibility = Visibility.Visible;
                    if (entry is MenuFlyoutItem addRoom)
                    {
                        addRoom.IsEnabled = !batch;
                    }

                    break;
                case "MnuAddTag":
                    if (entry is MenuFlyoutItem addTag)
                    {
                        addTag.Text = batch ? "Add tags…" : "Add tag…";
                    }

                    break;
                case "MnuDelete":
                    if (entry is MenuFlyoutItem delete)
                    {
                        // Delete confirm already defaults Cancel (AskConfirmAsync → Close).
                        ApplyCriticalMenuForeground(delete, batch);
                    }

                    break;
            }
        }
    }

    private static void ApplyCriticalMenuForeground(MenuFlyoutItem item, bool critical)
    {
        item.ClearValue(Control.ForegroundProperty);
        if (!critical)
        {
            return;
        }

        if (Application.Current.Resources.TryGetValue(
                "SystemFillColorCriticalBrush",
                out var brush)
            && brush is Brush criticalBrush)
        {
            item.Foreground = criticalBrush;
        }
    }

    private void AssetMore_Click(object sender, RoutedEventArgs e)
    {
        _suppressTouchContextFlyout = false;
        _lastPressWasTouch = false;
        if (sender is not FrameworkElement fe)
        {
            return;
        }

        var item = FindAssetItem(fe);
        if (item is null || !TouchGestures.OpensContextFromRightClick(item.IsFolderHeader))
        {
            return;
        }

        EnsureSelectedForContext(item);
        var container = FindAncestor<ItemContainer>(fe);
        if (container?.ContextFlyout is FlyoutBase flyout)
        {
            // Anchor under the ⋮ (not the pointer). Right-click keeps default
            // ContextFlyout-at-pointer via ItemContainer.
            flyout.ShowAt(
                fe,
                new FlyoutShowOptions
                {
                    Placement = FlyoutPlacementMode.BottomEdgeAlignedRight,
                });
        }
    }

    /// <summary>
    /// Wire hover / focus / selected / flyout → opacity / hit-test / tab on
    /// <c>BtnAssetMore</c> (see <see cref="TileMoreChrome"/>).
    /// </summary>
    private void BtnAssetMore_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button)
        {
            return;
        }

        if (button.Tag is TileMoreReveal existing)
        {
            existing.Detach();
            _tileMoreReveals.Remove(existing);
        }

        var tile = FindAncestor<Grid>(button);
        // Named asset face grid only — skip folder-header grids.
        while (tile is not null && tile.Name != "GrdAssetTile")
        {
            tile = FindAncestor<Grid>(VisualTreeHelper.GetParent(tile));
        }

        var container = FindAncestor<ItemContainer>(button);
        if (tile is null || container is null)
        {
            return;
        }

        var reveal = new TileMoreReveal(this, button, container);
        button.Tag = reveal;
        _tileMoreReveals.Add(reveal);
        reveal.Attach();
        reveal.Apply();
    }

    private void BtnAssetMore_Unloaded(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.Tag is not TileMoreReveal reveal)
        {
            return;
        }

        reveal.Detach();
        _tileMoreReveals.Remove(reveal);
        if (ReferenceEquals(button.Tag, reveal))
        {
            button.Tag = null;
        }
    }

    private void RefreshTileMoreReveals()
    {
        foreach (var reveal in _tileMoreReveals.ToArray())
        {
            reveal.Apply();
        }
    }

    /// <summary>Per-realized mosaic tile ⋮ reveal tracker (ItemsView recycle-safe).</summary>
    private sealed class TileMoreReveal
    {
        private readonly LibraryPage _page;
        private readonly Button _button;
        private readonly ItemContainer _container;
        private AssetItem? _item;
        private FlyoutBase? _flyout;
        private bool _pointerOver;
        private bool _focused;
        private bool _flyoutOpen;
        private bool _attached;
        private bool _shown;

        public TileMoreReveal(
            LibraryPage page,
            Button button,
            ItemContainer container)
        {
            _page = page;
            _button = button;
            _container = container;
        }

        public void Attach()
        {
            if (_attached)
            {
                return;
            }

            _attached = true;
            _container.PointerEntered += OnPointerEntered;
            _container.PointerExited += OnPointerExited;
            _container.PointerCanceled += OnPointerCanceled;
            _container.PointerCaptureLost += OnPointerCaptureLost;
            _container.GotFocus += OnGotFocus;
            _container.LostFocus += OnLostFocus;
            _button.GotFocus += OnGotFocus;
            _button.LostFocus += OnLostFocus;
            _button.DataContextChanged += OnDataContextChanged;
            BindItem(_page.FindAssetItem(_button) ?? _button.DataContext as AssetItem);
            BindFlyout(_container.ContextFlyout);
            // Track hover via enter/exit/cancel/capture-lost (no pointer-over property).
            _pointerOver = false;
            _focused = HasKeyboardFocusInside();
        }

        public void Detach()
        {
            if (!_attached)
            {
                return;
            }

            _attached = false;
            _container.PointerEntered -= OnPointerEntered;
            _container.PointerExited -= OnPointerExited;
            _container.PointerCanceled -= OnPointerCanceled;
            _container.PointerCaptureLost -= OnPointerCaptureLost;
            _container.GotFocus -= OnGotFocus;
            _container.LostFocus -= OnLostFocus;
            _button.GotFocus -= OnGotFocus;
            _button.LostFocus -= OnLostFocus;
            _button.DataContextChanged -= OnDataContextChanged;
            BindItem(null);
            BindFlyout(null);
            _pointerOver = false;
            _focused = false;
            _flyoutOpen = false;
        }

        public void Apply()
        {
            if (!_attached)
            {
                return;
            }

            var selected = _item?.IsSelected == true || _container.IsSelected;
            var show = TileMoreChrome.ShouldShow(
                _pointerOver,
                _focused,
                selected,
                _flyoutOpen,
                _page.ViewModel.IsSelectMode,
                _page.ViewModel.SelectionCount);
            if (show == _shown
                && _button.Opacity == (show ? 1 : 0)
                && _button.IsHitTestVisible == show
                && _button.IsTabStop == TileMoreChrome.IsTabStop(show))
            {
                return;
            }

            _shown = show;
            ApplyRevealVisual(_button, show);
        }

        private static void ApplyRevealVisual(Button button, bool show)
        {
            button.Opacity = TileMoreChrome.Opacity(show);
            button.IsHitTestVisible = show;
            button.IsTabStop = TileMoreChrome.IsTabStop(show);
        }

        private void BindItem(AssetItem? item)
        {
            if (ReferenceEquals(_item, item))
            {
                return;
            }

            if (_item is not null)
            {
                _item.PropertyChanged -= OnItemPropertyChanged;
            }

            _item = item;
            if (_item is not null)
            {
                _item.PropertyChanged += OnItemPropertyChanged;
            }
        }

        private void BindFlyout(FlyoutBase? flyout)
        {
            if (ReferenceEquals(_flyout, flyout))
            {
                return;
            }

            if (_flyout is not null)
            {
                _flyout.Opened -= OnFlyoutOpened;
                _flyout.Closed -= OnFlyoutClosed;
            }

            _flyout = flyout;
            _flyoutOpen = false;
            if (_flyout is not null)
            {
                _flyout.Opened += OnFlyoutOpened;
                _flyout.Closed += OnFlyoutClosed;
            }
        }

        private void OnDataContextChanged(FrameworkElement sender, DataContextChangedEventArgs args)
        {
            // Recycled ItemContainer keeps pointer handlers — clear sticky hover.
            _pointerOver = false;
            _flyoutOpen = false;
            _focused = HasKeyboardFocusInside();
            BindItem(_page.FindAssetItem(_button) ?? args.NewValue as AssetItem);
            BindFlyout(_container.ContextFlyout);
            Apply();
        }

        private void OnItemPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName is null or nameof(AssetItem.IsSelected))
            {
                Apply();
            }
        }

        private void OnPointerEntered(object sender, PointerRoutedEventArgs e)
        {
            _pointerOver = true;
            Apply();
        }

        private void OnPointerExited(object sender, PointerRoutedEventArgs e) =>
            ClearPointerOver();

        private void OnPointerCanceled(object sender, PointerRoutedEventArgs e) =>
            ClearPointerOver();

        private void OnPointerCaptureLost(object sender, PointerRoutedEventArgs e) =>
            ClearPointerOver();

        private void ClearPointerOver()
        {
            _pointerOver = false;
            Apply();
        }

        private void OnGotFocus(object sender, RoutedEventArgs e)
        {
            _focused = true;
            Apply();
        }

        private void OnLostFocus(object sender, RoutedEventArgs e)
        {
            // Focus may move tile → ⋮ (or back); wait a tick before hiding.
            _ = _page.DispatcherQueue.TryEnqueue(() =>
            {
                if (!_attached)
                {
                    return;
                }

                _focused = HasKeyboardFocusInside();
                Apply();
            });
        }

        private void OnFlyoutOpened(object? sender, object e)
        {
            _flyoutOpen = true;
            Apply();
        }

        private void OnFlyoutClosed(object? sender, object e)
        {
            _flyoutOpen = false;
            // Keep last enter/exit pointer flag; PointerEntered re-fires if still over.
            _focused = HasKeyboardFocusInside();
            Apply();
        }

        private bool HasKeyboardFocusInside()
        {
            if (_container.FocusState != FocusState.Unfocused
                || _button.FocusState != FocusState.Unfocused)
            {
                return true;
            }

            if (_button.XamlRoot is null)
            {
                return false;
            }

            var focused = FocusManager.GetFocusedElement(_button.XamlRoot) as DependencyObject;
            return focused is not null && IsInside(_container, focused);
        }

        private static bool IsInside(DependencyObject root, DependencyObject? node)
        {
            for (var cur = node; cur is not null; cur = VisualTreeHelper.GetParent(cur))
            {
                if (ReferenceEquals(cur, root))
                {
                    return true;
                }
            }

            return false;
        }
    }

    private static T? FindAncestor<T>(DependencyObject? start) where T : DependencyObject
    {
        for (var cur = start; cur is not null; cur = VisualTreeHelper.GetParent(cur))
        {
            if (cur is T match)
            {
                return match;
            }
        }

        return null;
    }

    private void SyncMouseCanDragArm(PointerRoutedEventArgs e)
    {
        if (e.Pointer.PointerDeviceType != PointerDeviceType.Mouse)
        {
            DisarmCanDrag();
            return;
        }

        if (GpuMosaicActive)
        {
            var local = e.GetCurrentPoint(GpuMosaic).Position;
            var item = ResolveMosaicPressItem(e.OriginalSource, local);
            var arm = item is not null
                && AssetDrag.PreArmsCanDragOnMouseHover(
                    isMouse: true,
                    ViewModel.IsSelectMode,
                    item.IsSelected,
                    item.IsFolderHeader,
                    ViewModel.IsGalleryOverlayOpen);
            GpuMosaic.CanDrag = arm;
            if (arm)
            {
                PrefetchAssetDragGhost(item);
            }

            if (_canDragArmed is not null)
            {
                _canDragArmed.CanDrag = false;
                _canDragArmed = null;
            }

            return;
        }

        var container = FindAncestor<ItemContainer>(e.OriginalSource as DependencyObject);
        var gridItem = container is null ? null : FindAssetItem(container);
        var gridArm = gridItem is not null
            && AssetDrag.PreArmsCanDragOnMouseHover(
                isMouse: true,
                ViewModel.IsSelectMode,
                gridItem.IsSelected,
                gridItem.IsFolderHeader,
                ViewModel.IsGalleryOverlayOpen);
        if (!gridArm || container is null)
        {
            DisarmCanDrag();
            return;
        }

        if (ReferenceEquals(_canDragArmed, container))
        {
            return;
        }

        DisarmCanDrag();
        container.CanDrag = true;
        _canDragArmed = container;
        PrefetchAssetDragGhost(gridItem);
    }

    private void DisarmCanDrag()
    {
        if (GpuMosaicActive)
        {
            GpuMosaic.CanDrag = false;
        }

        if (_canDragArmed is null)
        {
            return;
        }

        _canDragArmed.CanDrag = false;
        _canDragArmed = null;
    }

    private void GalleryOverlay_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        _lastPressWasTouch = e.Pointer.PointerDeviceType == PointerDeviceType.Touch;
        _lastPressWasMouse = e.Pointer.PointerDeviceType == PointerDeviceType.Mouse;
        if (ViewModel.OverlayGallery is { IsMesh: true })
        {
            MeshViewerSession.LastInputWasTouch = _lastPressWasTouch;
            SyncOverlayMeshTouchChrome();
            CardViewerDetails.RefreshMeshTouchpadCaption();
        }
        // New press starts a new long-press gesture (flyout once per hold).
        _overlayHoldFlyoutShown = false;
    }

    /// <summary>
    /// B4: true old→new name/position chip cross-fade at pager commit start.
    /// </summary>
    private void OnOverlayChipCrossFade()
    {
        var gallery = ViewModel.OverlayGallery;
        if (gallery is null || !ViewerSettings.TouchGesturesEnabled)
        {
            return;
        }

        EnsureOverlayPagerChips();
        // Capture old before navigate; StillRevision updates new-chip text.
        var oldTitle = gallery.Title;
        var oldPos = gallery.PositionLabel;
        PagerChipCrossFade.Begin(
            DispatcherQueue,
            _pagerChipNew!,
            _pagerChipOld!,
            _pagerChipOldTitle!,
            _pagerChipOldPos!,
            oldTitle,
            oldPos,
            collapseNewOnComplete: true);
    }

    private void EnsureOverlayPagerChips()
    {
        if (_pagerChipOld is not null)
        {
            return;
        }

        _pagerChipOld = PagerChipCrossFade.CreateChip(out _pagerChipOldTitle!, out _pagerChipOldPos!);
        _pagerChipNew = PagerChipCrossFade.CreateChip(out _pagerChipNewTitle!, out _pagerChipNewPos!);
        // Ephemeral — shown only during cross-fade, then collapsed.
        _pagerChipNew.Visibility = Visibility.Collapsed;
        _pagerChipNew.Opacity = 0;
        Canvas.SetZIndex(_pagerChipOld, 3);
        Canvas.SetZIndex(_pagerChipNew, 3);
        if (GrdGalleryOverlay.Children is { } children)
        {
            children.Add(_pagerChipNew);
            children.Add(_pagerChipOld);
        }
    }

    private void SyncOverlayPagerChipText()
    {
        if (_pagerChipNewTitle is null || ViewModel.OverlayGallery is not { } g)
        {
            return;
        }

        _pagerChipNewTitle.Text = g.Title;
        _pagerChipNewPos!.Text = g.PositionLabel;
    }

    private void OnOverlayReviewSwipe(TouchGestures.SwipeAction action)
    {
        // Browse swipes (IsReviewMode=false) are prev/next only — #128.
        // Review Reject/Keep/Skip go through the session (sibling _rejected,
        // skip undo, progress); never move files outside Review mode.
        // Paused-video swipe uses ClassifyReviewSwipe when IsReviewMode.
        if (ViewModel.IsReviewMode)
        {
            switch (action)
            {
                case TouchGestures.SwipeAction.Reject:
                case TouchGestures.SwipeAction.Keep:
                case TouchGestures.SwipeAction.Skip:
                    ViewModel.CommitReviewSwipe(action);
                    break;
            }

            return;
        }

        switch (action)
        {
            case TouchGestures.SwipeAction.BrowsePrevious:
                ViewModel.OverlayGallery?.GoPreviousCommand.Execute(null);
                break;
            case TouchGestures.SwipeAction.BrowseNext:
                ViewModel.OverlayGallery?.GoNextCommand.Execute(null);
                break;
        }
    }

    private void GalleryOverlayVideo_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if (!TouchGestures.IsTouchOnly(_lastPressWasTouch)
            || !ViewerSettings.TouchGesturesEnabled
            || MpeOverlay.MediaPlayer?.PlaybackSession is not { } session)
        {
            return;
        }

        var pos = e.GetPosition(MpeOverlay);
        var yFromBottom = MpeOverlay.ActualHeight - pos.Y;
        if (TouchGestures.BlocksGestureOverVideoControls(
                VideoBrowseSwipeBinder.IsTransportChromeVisible(MpeOverlay.TransportControls),
                yFromBottom))
        {
            return;
        }

        var zone = TouchGestures.ClassifyVideoDoubleTap(pos.X, MpeOverlay.ActualWidth);
        if (zone == TouchGestures.VideoDoubleTapZone.CenterZoom)
        {
            // Video center: play/pause (tap already does); no still zoom cycle.
            return;
        }

        var delta = TimeSpan.FromSeconds(
            zone == TouchGestures.VideoDoubleTapZone.LeftSeekBack
                ? -TouchGestures.VideoSeekSeconds
                : TouchGestures.VideoSeekSeconds);
        var next = session.Position + delta;
        if (next < TimeSpan.Zero)
        {
            next = TimeSpan.Zero;
        }

        // PlaybackSession.NaturalDuration is already a TimeSpan (not WinRT Duration).
        var duration = session.NaturalDuration;
        if (duration > TimeSpan.Zero && next > duration)
        {
            next = duration;
        }

        session.Position = next;
        e.Handled = true;
    }

    private VideoBrowseSwipeBinder? _videoBrowseSwipe;
    private bool _overlayHoldFlyoutShown;

    private bool VideoBrowseSwipeAllowedNow()
    {
        // Playing OK — binder routes scrub-bar vs page (docs/specs/swipe-nav.md).
        // AllowsVideoBrowseSwipe stays paused-only for #128 callers/tests.
        return ViewModel.OverlayGallery?.IsVideo == true
            && ViewerSettings.TouchGesturesEnabled;
    }

    private void SyncVideoBrowseSwipeHitTest() => _videoBrowseSwipe?.SyncAllowed();

    private void OverlayPlayback_StateChanged(
        Windows.Media.Playback.MediaPlaybackSession sender,
        object args) =>
        DispatcherQueue.TryEnqueue(SyncVideoBrowseSwipeHitTest);

    private void ViewerToolbar_Holding(object sender, HoldingRoutedEventArgs e)
    {
        // Gaps between toolbar buttons must not open the asset context menu.
        e.Handled = true;
    }

    private void GalleryOverlay_Holding(object sender, HoldingRoutedEventArgs e)
    {
        // Fallback when Holding reaches the overlay chrome (still uses LongPressCommitted
        // because Manipulation cancels Holding on the image). One flyout per hold.
        if (e.HoldingState != HoldingState.Started
            || !TouchGestures.IsTouchOnly(_lastPressWasTouch)
            || !ViewerSettings.TouchGesturesEnabled
            || !SelectMode.ViewerHoldOpensContext(
                ViewModel.IsGalleryOverlayOpen, ViewModel.IsReviewMode))
        {
            return;
        }

        if (ViewModel.OverlayGallery is { IsMesh: true })
        {
            // SmoothMeshSurface owns model long-press so a hold on the mesh
            // does not also bubble a second flyout from the overlay chrome.
            return;
        }

        if (ShowOverlayAssetContextFlyout(BtnGalleryMore))
        {
            e.Handled = true;
        }
    }

    private void OnOverlayStillLongPress()
    {
        if (!ViewerSettings.TouchGesturesEnabled
            || !SelectMode.ViewerHoldOpensContext(
                ViewModel.IsGalleryOverlayOpen, ViewModel.IsReviewMode))
        {
            return;
        }

        ShowOverlayAssetContextFlyout(SrfOverlayStill);
    }

    private void MnuOverlaySelect_Click(object sender, RoutedEventArgs e) =>
        ViewModel.SelectOverlayCurrentFromMenu();

    private void OverlayAssetMenu_Opening(object sender, object e)
    {
        if (ViewModel.OverlayGallery?.Current is not { IsFolderHeader: false } current)
        {
            if (sender is MenuFlyout flyout)
            {
                flyout.Hide();
            }

            return;
        }

        // Commands act on Library selection — keep overlay current selected.
        EnsureSelectedForContext(current);
        var isMesh = ViewModel.OverlayGallery is { IsMesh: true };
        MnuOverlayOpenInNewWindow.Visibility = isMesh ? Visibility.Visible : Visibility.Collapsed;
        SepOverlayBeforePopOut.Visibility = isMesh ? Visibility.Visible : Visibility.Collapsed;
    }

    private bool ShowOverlayAssetContextFlyout(FrameworkElement anchor, Windows.Foundation.Point? position = null)
    {
        if (ViewModel.OverlayGallery?.Current is not { IsFolderHeader: false } current)
        {
            return false;
        }

        // Holding + LongPressCommitted can both fire — one flyout per gesture.
        if (_overlayHoldFlyoutShown && FlyOverlayAsset.IsOpen)
        {
            return false;
        }

        _overlayHoldFlyoutShown = true;
        EnsureSelectedForContext(current);
        if (position is { } pt)
        {
            FlyOverlayAsset.ShowAt(anchor, new FlyoutShowOptions { Position = pt });
        }
        else
        {
            FlyOverlayAsset.ShowAt(anchor);
        }

        return true;
    }

    private void SyncViewerOverlayAutoHide()
    {
        if (ViewModel.IsGalleryOverlayOpen)
        {
            _viewerOverlayAutoHide ??= new ViewerOverlayAutoHide(
                GrdGalleryOverlay,
                GrdViewerOverlayNav,
                BtnGalleryPrev,
                BtnGalleryNext,
                BtnGalleryClose,
                BtnGalleryImageInfo);
            _viewerOverlayAutoHide.Attach();
            SyncOverlayMeshTouchChrome();
        }
        else
        {
            _viewerOverlayAutoHide?.Detach();
        }
    }

    private ViewerFocusZone _viewerFocusZone = ViewerFocusZone.Image;


    private void GalleryOverlay_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (ViewModel.OverlayGallery is null)
        {
            return;
        }

        _viewerOverlayAutoHide?.Show(resetIdle: true);
        if (ViewModel.OverlayGallery is { IsMesh: true } && MeshViewerSession.LastInputWasTouch)
        {
            MeshViewerSession.LastInputWasTouch = false;
            SyncOverlayMeshTouchChrome();
            CardViewerDetails.RefreshMeshTouchpadCaption();
        }

        var control = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control)
            .HasFlag(CoreVirtualKeyStates.Down);
        var shift = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift)
            .HasFlag(CoreVirtualKeyStates.Down);
        var alt = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Menu)
            .HasFlag(CoreVirtualKeyStates.Down);
        if (TryHandleOverlayMeshKey(e, shift, control))
        {
            e.Handled = true;
            return;
        }

        if (ViewModel.TryHandleReviewShortcut(
                control,
                (int)e.Key,
                FocusIsTextInput(e.OriginalSource),
                isRepeat: e.KeyStatus.WasKeyDown))
        {
            e.Handled = true;
            return;
        }

        if (ViewModel.OverlayGallery.TryHandleChannelShortcut(
                shift,
                (int)e.Key,
                ViewModel.IsReviewMode,
                control,
                alt))
        {
            e.Handled = true;
            return;
        }

        if (ViewModel.OverlayGallery.TryHandleViewerShortcut(control, alt, (int)e.Key))
        {
            if (GalleryScale.TogglesDetails(control, alt, (int)e.Key))
            {
                if (OverlayDetailsChromeVisible)
                {
                    CardViewerDetails.FocusCard();
                    _viewerFocusZone = ViewerFocusZone.Details;
                }
                else
                {
                    BtnGalleryImageInfo.Focus(FocusState.Programmatic);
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

        if (GalleryVolume.PassesVolumeFocusKeys(VolOverlay.OwnsFocus(e.OriginalSource), (int)e.Key))
        {
            return;
        }

        if (VolOverlay.TryHandleViewerKey(
                ViewModel.OverlayGallery.IsVideo,
                FocusIsTextInput(e.OriginalSource),
                shift,
                e.Key))
        {
            e.Handled = true;
            return;
        }

        switch (e.Key)
        {
            case VirtualKey.Escape:
                if (OverlayMeshMaterialsOpen)
                {
                    CloseOverlayMeshMaterials();
                    e.Handled = true;
                    break;
                }

                if (ViewModel.OverlayGallery.TryCloseDetailsFirst())
                {
                    BtnGalleryImageInfo.Focus(FocusState.Programmatic);
                    _viewerFocusZone = ViewerFocusZone.Controls;
                    e.Handled = true;
                    break;
                }

                ViewModel.CloseOverlayCommand.Execute(null);
                e.Handled = true;
                break;
            case VirtualKey.Left:
            case VirtualKey.Right:
                if (TryExecuteGalleryOverlayHorizontalNav((int)e.Key, e.OriginalSource))
                {
                    e.Handled = true;
                }

                break;
            case VirtualKey.PageUp:
            case VirtualKey.PageDown:
                if (ViewModel.IsReviewMode)
                {
                    e.Handled = true;
                    break;
                }

                if (ViewModel.OverlayGallery is { IsMesh: true }
                    && ViewerFocusCycle.AllowsArrowNavigate(_viewerFocusZone))
                {
                    if (e.Key == VirtualKey.PageUp)
                    {
                        ViewModel.OverlayGallery.GoPreviousCommand.Execute(null);
                    }
                    else
                    {
                        ViewModel.OverlayGallery.GoNextCommand.Execute(null);
                    }

                    e.Handled = true;
                }

                break;
            case VirtualKey.Home:
            case VirtualKey.End:
                if (ViewModel.IsReviewMode)
                {
                    e.Handled = true;
                }

                break;
        }
    }

    private bool TryExecuteGalleryOverlayHorizontalNav(int virtualKey, object? focusSource)
    {
        if (ViewModel.OverlayGallery is null)
        {
            return false;
        }

        var action = GalleryOverlayArrowKeys.ClassifyHorizontalNav(
            virtualKey,
            ViewModel.IsReviewMode,
            _viewerFocusZone,
            FocusIsTextInput(focusSource),
            FocusIsGifSlider(focusSource),
            VolOverlay.OwnsFocus(focusSource));
        return ExecuteGalleryOverlayHorizontalNav(action);
    }

    private bool TryExecuteGalleryOverlayHorizontalNavFromRoot(KeyRoutedEventArgs e)
    {
        if (!GalleryOverlayArrowKeys.ShouldRouteFromLibraryRoot(ViewModel.IsGalleryOverlayOpen)
            || ViewModel.OverlayGallery is null)
        {
            return false;
        }

        var action = GalleryOverlayArrowKeys.ClassifyHorizontalNav(
            (int)e.Key,
            ViewModel.IsReviewMode,
            _viewerFocusZone,
            FocusIsTextInput(e.OriginalSource),
            FocusIsGifSlider(e.OriginalSource),
            VolOverlay.OwnsFocus(e.OriginalSource));
        if (!ExecuteGalleryOverlayHorizontalNav(action))
        {
            return false;
        }

        _viewerOverlayAutoHide?.Show(resetIdle: true);
        return true;
    }

    private bool ExecuteGalleryOverlayHorizontalNav(GalleryOverlayArrowKeys.HorizontalNavAction action)
    {
        switch (action)
        {
            case GalleryOverlayArrowKeys.HorizontalNavAction.BlockInReview:
                return true;
            case GalleryOverlayArrowKeys.HorizontalNavAction.GoPrevious:
                ViewModel.OverlayGallery!.GoPreviousCommand.Execute(null);
                return true;
            case GalleryOverlayArrowKeys.HorizontalNavAction.GoNext:
                ViewModel.OverlayGallery!.GoNextCommand.Execute(null);
                return true;
            default:
                return false;
        }
    }

    private void CycleViewerFocus()
    {
        _viewerFocusZone = ViewerFocusCycle.Next(
            _viewerFocusZone,
            OverlayDetailsChromeVisible);
        switch (_viewerFocusZone)
        {
            case ViewerFocusZone.Controls:
                BtnGalleryImageInfo.Focus(FocusState.Programmatic);
                break;
            case ViewerFocusZone.Details:
                CardViewerDetails.FocusCard();
                break;
            default:
                GrdGalleryOverlay.Focus(FocusState.Programmatic);
                break;
        }
    }

    private void GalleryOverlay_BackdropPressed(object sender, PointerRoutedEventArgs e)
    {
        ViewModel.CloseOverlayCommand.Execute(null);
        e.Handled = true;
    }

    private static bool FocusIsTextInput(object? source)
    {
        for (var current = source as DependencyObject; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (current is TextBox or RichEditBox or PasswordBox or AutoSuggestBox or NumberBox)
            {
                return true;
            }

            if (current is ComboBox { IsEditable: true })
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

    private void EnsureSelectedForContext(AssetItem item)
    {
        if (item.IsFolderHeader || string.IsNullOrEmpty(item.Id))
        {
            return;
        }

        var already = item.IsSelected
            || (!GpuMosaicActive
                && GrdAssets.SelectedItems.OfType<AssetItem>().Any(a => a.Id == item.Id));
        if (already)
        {
            return;
        }

        var index = ViewModel.Assets.IndexOf(item);
        if (index < 0)
        {
            return;
        }

        // Select mode: add the pressed tile — never replace the selection.
        if (SelectMode.AddsPressedToSelection(ViewModel.IsSelectMode, alreadySelected: false))
        {
            AddToMosaicSelection(item, index);
            return;
        }

        if (!SelectMode.ReplacesSelectionForContext(ViewModel.IsSelectMode))
        {
            return;
        }

        if (GpuMosaicActive)
        {
            ViewModel.SetSelection([item], loadPreview: false);
            GpuMosaic.SetFocusIndex(index);
            RestoreMosaicSelectionHighlights();
            return;
        }

        for (var i = 0; i < ViewModel.Assets.Count; i++)
        {
            if (GrdAssets.IsSelected(i))
            {
                GrdAssets.Deselect(i);
            }
        }

        GrdAssets.Select(index);
    }

    /// <summary>
    /// Add <paramref name="item"/> to the mosaic multi-selection without clearing others.
    /// </summary>
    private void AddToMosaicSelection(AssetItem item, int index)
    {
        var selected = new List<AssetItem>();
        for (var i = 0; i < ViewModel.Assets.Count; i++)
        {
            var asset = ViewModel.Assets[i];
            if (asset.IsFolderHeader)
            {
                continue;
            }

            if (asset.IsSelected
                || (!GpuMosaicActive && GrdAssets.IsSelected(i))
                || asset.Id == item.Id)
            {
                selected.Add(asset);
            }
        }

        if (selected.All(a => a.Id != item.Id))
        {
            selected.Add(item);
        }

        if (GpuMosaicActive)
        {
            ViewModel.SetSelection(selected, loadPreview: false);
            GpuMosaic.SetFocusIndex(index);
            RestoreMosaicSelectionHighlights();
            return;
        }

        _suppressMosaicSelection = true;
        try
        {
            if (!GrdAssets.IsSelected(index))
            {
                GrdAssets.Select(index);
            }
        }
        finally
        {
            _suppressMosaicSelection = false;
        }

        ViewModel.SetSelection(selected, loadPreview: false);
    }

    private void OnMosaicReset()
    {
        HideStickyFolderHeader();
        if (!IsLoaded)
        {
            return;
        }

        _mosaicGeneration++;
        _thumbsMayUpgrade = false;
        // Next usable SizeChanged must count as first-usable again.
        _lastThumbPlanHostWidth = 0;
        // Do NOT ClearMosaicFocusAfterNav here — RequestMosaicFocusAfterNav runs before
        // Populate's MosaicReset; clearing would kill folder/breadcrumb arrow focus.
        _thumbSkipped.Clear();
        foreach (var id in _thumbQueue.CancelOutstanding())
        {
            if (_thumbJobs.TryGetValue(id, out var cts))
            {
                cts.Cancel();
            }
        }

        _thumbJobs.Clear();
        _realizedTiles.Clear();
        MosaicLayout.Relayout();
        if (_restoreScrollPending && _sectionToggleGpuAnchorValid && GpuMosaicActive)
        {
            GpuMosaic.RestoreAnchor(_sectionToggleGpuAnchor);
        }

        if (!_restoreScrollPending)
        {
            RefreshGpuMosaic();
        }

        UpdateStickyFolderHeader();
    }

    private void OnMosaicChunkAppended()
    {
        if (!IsLoaded)
        {
            return;
        }

        InvalidateMosaicLayout();
        RefreshRealizedTiles();
        UpdateStickyFolderHeader();
        if (ViewModel.Assets.Count == 0)
        {
            return;
        }

        var generation = _mosaicGeneration;
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            if (generation != _mosaicGeneration)
            {
                return;
            }

            RefreshRealizedTiles();
            _thumbsMayUpgrade = true;
            ScheduleThumbPlan("chunk");
            // Focus-after-nav settles in FinishMosaicFocusAfterPopulate (MosaicRestoreReady).
        });
    }

    /// <summary>
    /// End of <c>PopulateMosaicAsync</c>: clear focus request when zero tiles, else try focus.
    /// </summary>
    private void FinishMosaicFocusAfterPopulate()
    {
        var hasTiles = false;
        foreach (var asset in ViewModel.Assets)
        {
            if (!asset.IsFolderHeader)
            {
                hasTiles = true;
                break;
            }
        }

        if (!hasTiles)
        {
            ClearMosaicFocusAfterNav();
            return;
        }

        TryFocusMosaicAfterNav();
    }

    private void TileImage_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is Image image)
        {
            EnsureTileTagCallback(image);
            BindTileImage(image);
        }
    }

    private void TileImage_DataContextChanged(FrameworkElement sender, DataContextChangedEventArgs args)
    {
        if (sender is Image image)
        {
            EnsureTileTagCallback(image);
            BindTileImage(image, args.NewValue as AssetItem);
        }
    }

    private void TileImage_Unloaded(object sender, RoutedEventArgs e)
    {
        if (sender is Image image)
        {
            if (_tileTagCallbacks.TryGetValue(image, out var token))
            {
                image.UnregisterPropertyChangedCallback(FrameworkElement.TagProperty, token);
                _tileTagCallbacks.Remove(image);
            }

            _realizedTiles.Remove(image);
        }
    }

    private void OnTileTagChanged(DependencyObject sender, DependencyProperty dp)
    {
        if (sender is Image image)
        {
            BindTileImage(image);
        }
    }

    private void EnsureTileTagCallback(Image image)
    {
        if (_tileTagCallbacks.ContainsKey(image))
        {
            return;
        }

        var token = image.RegisterPropertyChangedCallback(FrameworkElement.TagProperty, OnTileTagChanged);
        _tileTagCallbacks[image] = token;
    }

    private void RefreshRealizedTiles()
    {
        foreach (var image in _tileTagCallbacks.Keys.ToList())
        {
            BindTileImage(image);
        }
    }

    private void BindTileImage(Image image, AssetItem? hinted = null)
    {
        var item = FindAssetItem(image) ?? hinted ?? image.DataContext as AssetItem;
        if (item is null || item.IsFolderHeader)
        {
            _realizedTiles.Remove(image);
            return;
        }

        _realizedTiles[image] = item;
        if (item.ThumbImage is not null)
        {
            _thumbQueue.MarkSatisfied(item.Id);
            return;
        }

        // Never start StorageFile / shell-thumb work during ItemsRepeater Measure
        // (Tag bind → OnTileTagChanged). GetFileFromPathAsync pumps the STA and
        // WinUI FailFastWithStowedExceptions (0xc000027b) — see dump PID 155568.
        // The queue runs later, off this measure pass, in viewport order.
        ScheduleThumbPlan("realize");
    }

    private void ScheduleThumbPlan(string reason)
    {
        if (!_thumbsMayUpgrade && reason is not ("return" or "library-show"))
        {
            return;
        }

        _planReason = reason;
        if (_planQueued)
        {
            return;
        }

        _planQueued = true;
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            _planQueued = false;
            if (!_thumbsMayUpgrade && _planReason is not ("return" or "library-show"))
            {
                return;
            }

            ApplyThumbPlan(_planReason);
        });
    }

    private void ApplyThumbPlan(string reason)
    {
        if (!_thumbsMayUpgrade && reason != "return")
        {
            return;
        }

        TryHookMosaicScroll();
        var width = GpuMosaicActive ? GpuMosaic.ViewportWidth : GrdAssets.ActualWidth;
        if (width < 1 || ViewModel.Assets.Count == 0)
        {
            return;
        }

        var scale = RasterScale();
        var viewport = CurrentThumbViewport();
        var specs = new MosaicSpec[ViewModel.Assets.Count];
        for (var i = 0; i < ViewModel.Assets.Count; i++)
        {
            var asset = ViewModel.Assets[i];
            specs[i] = asset.IsFolderHeader
                ? new MosaicSpec(
                    MosaicSlotKind.FullHeader,
                    0,
                    asset.IsFolderCollapsed,
                    MosaicRows.MiniHeaderWidth(asset.FolderGroupTitle, asset.FolderItemCount))
                : new MosaicSpec(MosaicSlotKind.Asset, MosaicRows.ClampTileAspect(asset.AspectRatio));
        }

        var slots = MosaicRows.Layout(
            specs,
            width,
            ViewModel.MosaicRowHeight,
            MosaicLayout.ItemSpacing,
            MosaicLayout.HeaderHeight,
            MosaicLayout.CaptionHeight);
        var tiles = new List<ThumbTile>();
        var cacheHits = 0;
        var count = Math.Min(ViewModel.Assets.Count, slots.Count);
        for (var i = 0; i < count; i++)
        {
            var item = ViewModel.Assets[i];
            if (item.IsFolderHeader || string.IsNullOrEmpty(item.Id) || _thumbSkipped.Contains(item.Id))
            {
                continue;
            }

            if (item.ThumbImage is not null)
            {
                _thumbQueue.MarkSatisfied(item.Id);
                continue;
            }

            var slot = slots[i];
            var (decodeWidth, decodeHeight) = ThumbScheduler.DecodePixels(slot.Width, slot.Height, scale);
            var cacheKey = ThumbMemoryCache<ImageSource>.KeyFor(item.ThumbPath, decodeWidth, decodeHeight);
            if (!string.IsNullOrEmpty(cacheKey) && _thumbMemory.TryGet(cacheKey, out var cached) && cached is not null)
            {
                item.ThumbImage = cached;
                item.ThumbLoadStarted = true;
                _thumbQueue.MarkSatisfied(item.Id);
                cacheHits++;
                continue;
            }

            // ThumbLoadStarted is true while a job is in flight. Keep the tile in
            // the wanted set so a later plan does not cancel it. The queue will
            // not start a second copy.
            if (!GalleryMedia.ShouldLoadTileThumb(
                    item.IsOrphan,
                    alreadyStarted: false,
                    item.ThumbImage is not null,
                    item.ThumbPath,
                    item.ContentHash))
            {
                continue;
            }

            tiles.Add(new ThumbTile(item.Id, slot.X, slot.Y, slot.Width, slot.Height));
        }

        var plan = _thumbQueue.Plan(tiles, viewport, ThumbScheduler.PrefetchBandDip);
        foreach (var id in plan.Cancel)
        {
            CancelThumbJob(id);
        }

        foreach (var id in plan.Start)
        {
            var item = FindAssetById(id);
            if (item is null)
            {
                _thumbQueue.Abandon(id);
                continue;
            }

            var index = ViewModel.Assets.IndexOf(item);
            var slot = (uint)index < (uint)slots.Count
                ? slots[index]
                : new MosaicSlot(0, 0, ViewModel.MosaicRowHeight, ViewModel.MosaicRowHeight);
            StartThumbJob(item, slot, scale);
        }

        var now = Environment.TickCount64;
        var interesting = plan.Start.Count > 0 || plan.Cancel.Count > 0 || cacheHits > 0 || reason is "return" or "scroll";
        if (interesting && (reason != "scroll" || now - _lastPlanLogMs >= 200))
        {
            _lastPlanLogMs = now;
            ThumbTimingLog.Write(ThumbTimingLog.PlanLine(
                reason,
                plan.InFlight,
                plan.Cap,
                plan.Start.Count,
                plan.Cancel.Count,
                cacheHits,
                Environment.CurrentManagedThreadId));
        }
    }

    private void StartThumbJob(AssetItem item, MosaicSlot slot, double scale)
    {
        if (_thumbJobs.ContainsKey(item.Id))
        {
            // The previous decode is still winding down and no longer holds a slot.
            _thumbQueue.TryAbandon(item.Id, _thumbQueue.TicketFor(item.Id));
            return;
        }

        var (decodeWidth, decodeHeight) = ThumbScheduler.DecodePixels(slot.Width, slot.Height, scale);
        var cacheKey = ThumbMemoryCache<ImageSource>.KeyFor(item.ThumbPath, decodeWidth, decodeHeight);
        if (!string.IsNullOrEmpty(cacheKey) && _thumbMemory.TryGet(cacheKey, out var cached) && cached is not null)
        {
            item.ThumbImage = cached;
            item.ThumbLoadStarted = true;
            _thumbQueue.Complete(item.Id);
            var thread = Environment.CurrentManagedThreadId;
            ThumbTimingLog.Write(ThumbTimingLog.TileLine(
                "hit",
                "hit",
                0,
                decodeWidth,
                decodeHeight,
                _thumbQueue.InFlight,
                _thumbQueue.Cap,
                thread,
                thread,
                thread));
            ScheduleThumbPlan("cache-hit");
            return;
        }

        item.ThumbLoadStarted = true;
        var ticket = _thumbQueue.TicketFor(item.Id);
        var cts = new CancellationTokenSource();
        _thumbJobs[item.Id] = cts;
        var filePath = item.Path;
        var hash = item.ContentHash;
        var kind = item.Kind;
        var orphan = item.IsOrphan;
        var online = item.IsOnlineOnly || CloudFile.IsOnlineOnly(item.Path);
        var thumbPath = item.ThumbPath;
        var job = LoadThumbJobAsync(item, cts, ticket, filePath, hash, kind, orphan, online, thumbPath, decodeWidth, decodeHeight);
        _ = job.ContinueWith(
            static (_, state) => ((CancellationTokenSource)state!).Dispose(),
            cts,
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    private async Task LoadThumbJobAsync(
        AssetItem item,
        CancellationTokenSource cts,
        int ticket,
        string filePath,
        string? hash,
        AssetKind kind,
        bool orphan,
        bool online,
        string? thumbPath,
        int decodeWidth,
        int decodeHeight)
    {
        var startThread = Environment.CurrentManagedThreadId;
        var disk = string.IsNullOrEmpty(thumbPath) ? "generate" : "hit";
        var decodeMs = 0.0;
        var decodeThread = startThread;
        ThumbDecodeOutcome outcome;
        try
        {
            outcome = await ThumbDecodeRun.RunAsync(cts.Token, async token =>
        {
            var path = thumbPath;
            var sw = Stopwatch.StartNew();
            if (GalleryMedia.ShouldRequestMosaicThumb(orphan, filePath, hash, path, online))
            {
                disk = "generate";
                var generated = await AppServices.Thumbnails
                    .EnsureThumbnailAsync(filePath, hash, kind, cancellationToken: token)
                    .ConfigureAwait(false);
                path = generated?.Path ?? path;
            }

            token.ThrowIfCancellationRequested();
            if (string.IsNullOrEmpty(path))
            {
                await UiDispatch.RunAsync(() =>
                {
                    if (OwnsThumbJob(item.Id, cts))
                    {
                        _thumbSkipped.Add(item.Id);
                    }
                });
                return;
            }

            var shown = PathForPixelDecode(path) ?? path;
            var decoded = await AppServices.Thumbnails
                .DecodeCappedBgraAsync(shown, decodeWidth, decodeHeight, token)
                .ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            decodeMs = sw.Elapsed.TotalMilliseconds;
            decodeThread = Environment.CurrentManagedThreadId;
            if (decoded is null)
            {
                await UiDispatch.RunAsync(() =>
                {
                    if (OwnsThumbJob(item.Id, cts))
                    {
                        _thumbSkipped.Add(item.Id);
                    }
                });
                return;
            }

            var pixels = decoded.Value;
            await UiDispatch.RunAsync(() =>
            {
                if (!OwnsThumbJob(item.Id, cts) || token.IsCancellationRequested || item.ThumbImage is not null)
                {
                    if (item.ThumbImage is not null && OwnsThumbJob(item.Id, cts))
                    {
                        _thumbJobs.Remove(item.Id);
                        _thumbQueue.TryComplete(item.Id, ticket);
                    }

                    return;
                }

                var bitmap = BgraBitmap(pixels.Bgra, pixels.Width, pixels.Height);
                if (bitmap is null)
                {
                    _thumbSkipped.Add(item.Id);
                    return;
                }

                item.ThumbPath = shown;
                _thumbMemory.Set(ThumbMemoryCache<ImageSource>.KeyFor(shown, decodeWidth, decodeHeight), bitmap);
                item.ThumbImage = bitmap;
                item.ThumbLoadStarted = true;
                _thumbJobs.Remove(item.Id);
                _thumbQueue.TryComplete(item.Id, ticket);
                ThumbTimingLog.Write(ThumbTimingLog.TileLine(
                    "decode",
                    disk,
                    decodeMs,
                    pixels.Width,
                    pixels.Height,
                    _thumbQueue.InFlight,
                    _thumbQueue.Cap,
                    startThread,
                    decodeThread,
                    Environment.CurrentManagedThreadId));
            });
            }).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // StillDecode / ThumbnailService rethrow OCE — never cache cancel as a skip.
            var cancelled = cts.IsCancellationRequested || ErrorReporter.IsCancellation(ex);
            outcome = new ThumbDecodeOutcome(cancelled, 0);
            await UiDispatch.RunAsync(() =>
            {
                if (!OwnsThumbJob(item.Id, cts))
                {
                    return;
                }

                item.ThumbLoadStarted = false;
                if (!cancelled)
                {
                    _thumbSkipped.Add(item.Id);
                }
            });
        }

        await UiDispatch.RunAsync(() =>
        {
            if (OwnsThumbJob(item.Id, cts))
            {
                _thumbJobs.Remove(item.Id);
                if (item.ThumbImage is null)
                {
                    _thumbQueue.TryAbandon(item.Id, ticket);
                    item.ThumbLoadStarted = false;
                    if (outcome.Cancelled)
                    {
                        ThumbTimingLog.Write(ThumbTimingLog.TileLine(
                            "cancel",
                            disk,
                            outcome.Milliseconds,
                            decodeWidth,
                            decodeHeight,
                            _thumbQueue.InFlight,
                            _thumbQueue.Cap,
                            startThread,
                            decodeThread,
                            Environment.CurrentManagedThreadId));
                    }
                }
            }

            ScheduleThumbPlan("job-done");
        });
    }

    private bool OwnsThumbJob(string id, CancellationTokenSource cts) =>
        _thumbJobs.TryGetValue(id, out var current) && ReferenceEquals(current, cts);

    private void CancelThumbJob(string id)
    {
        // Signal the decode and keep the queue slot until LoadThumbJobAsync returns.
        if (_thumbJobs.TryGetValue(id, out var cts))
        {
            cts.Cancel();
        }
    }

    private AssetItem? FindAssetById(string id)
    {
        foreach (var asset in ViewModel.Assets)
        {
            if (asset.Id == id)
            {
                return asset;
            }
        }

        return null;
    }

    private double RasterScale()
    {
        try
        {
            var scale = XamlRoot?.RasterizationScale ?? 1.0;
            return scale < 1 ? 1 : scale;
        }
        catch
        {
            return 1;
        }
    }

    private ThumbRect CurrentThumbViewport()
    {
        if (GpuMosaicActive)
        {
            return new ThumbRect(
                0,
                GpuMosaic.VerticalOffset,
                GpuMosaic.ViewportWidth,
                GpuMosaic.ViewportHeight);
        }

        if (_mosaicScrollViewer is not null)
        {
            return new ThumbRect(
                0,
                _mosaicScrollViewer.VerticalOffset,
                Math.Max(1, _mosaicScrollViewer.ViewportWidth),
                Math.Max(1, _mosaicScrollViewer.ViewportHeight));
        }

        if (_mosaicScrollView is not null)
        {
            return new ThumbRect(
                0,
                _mosaicScrollView.VerticalOffset,
                Math.Max(1, _mosaicScrollView.ViewportWidth),
                Math.Max(1, _mosaicScrollView.ViewportHeight));
        }

        return new ThumbRect(0, 0, Math.Max(1, GrdAssets.ActualWidth), Math.Max(1, GrdAssets.ActualHeight));
    }

    private void TryHookMosaicScroll()
    {
        if (_scrollHooked)
        {
            return;
        }

        _mosaicScrollViewer = FindDescendant<ScrollViewer>(GrdAssets);
        if (_mosaicScrollViewer is not null)
        {
            _mosaicScrollViewer.ViewChanged += (_, _) =>
            {
                ScheduleThumbPlan("scroll");
                UpdateStickyFolderHeader();
            };
            _scrollHooked = true;
            return;
        }

        _mosaicScrollView = FindDescendant<ScrollView>(GrdAssets);
        if (_mosaicScrollView is not null)
        {
            _mosaicScrollView.ViewChanged += (_, _) =>
            {
                ScheduleThumbPlan("scroll");
                UpdateStickyFolderHeader();
            };
            _scrollHooked = true;
        }
    }

    private void UpdateStickyFolderHeader()
    {
        if (!ViewModel.ShowFolderSectionsChrome
            || ViewModel.FlattenSubfolders
            || ViewModel.Assets.Count == 0)
        {
            HideStickyFolderHeader();
            return;
        }

        var offset = CurrentMosaicVerticalOffset();
        // Same inputs as the repeater: last arrange width + XAML spacing/caption/header.
        var headers = GpuMosaicActive
            ? GpuMosaic.PinnableHeaderSlots()
            : MosaicLayout.LastPinnableHeaders;
        var laidOutWidth = GpuMosaicActive ? GpuMosaic.ViewportWidth : MosaicLayout.LastLaidOutWidth;
        if (headers.Count == 0 || laidOutWidth < 1)
        {
            HideStickyFolderHeader();
            return;
        }

        var stickyIndex = MosaicRows.FindStickyHeaderIndex(headers, offset);
        if (stickyIndex < 0)
        {
            HideStickyFolderHeader();
            return;
        }

        var slot = headers[stickyIndex];
        if ((uint)slot.Index >= (uint)ViewModel.Assets.Count
            || slot.Y + slot.Height > offset + 0.5)
        {
            HideStickyFolderHeader();
            return;
        }

        var active = ViewModel.Assets[slot.Index];
        if (!active.IsFolderHeader || active.IsPacked)
        {
            HideStickyFolderHeader();
            return;
        }

        _stickySection = active;
        TxtStickyFolderTitle.Text = active.FolderGroupTitle;
        TxtStickyFolderCount.Text = active.FolderCountText;
        BrdStickyFolderCount.Visibility = active.ShowFolderCount ? Visibility.Visible : Visibility.Collapsed;
        BtnStickyCollapse.Visibility = Visibility.Visible;
        IcnStickyCollapse.Icon = active.IsFolderCollapsed
            ? FluentIcons.Common.Icon.ChevronRight
            : FluentIcons.Common.Icon.ChevronDown;
        BtnStickyCollapse.SetValue(
            AutomationProperties.NameProperty,
            active.FolderCollapseAutomationName);
        var flatten = ViewModel.FlattenSubfolders;
        TglStickyFlatten.Checked -= TglStickyFlatten_Changed;
        TglStickyFlatten.Unchecked -= TglStickyFlatten_Changed;
        TglStickyFlatten.IsChecked = flatten;
        TglStickyFlatten.Checked += TglStickyFlatten_Changed;
        TglStickyFlatten.Unchecked += TglStickyFlatten_Changed;
        BrdStickyFolderHeader.Visibility = Visibility.Visible;
    }

    private double CurrentMosaicVerticalOffset() =>
        GpuMosaicActive
            ? GpuMosaic.VerticalOffset
            : _mosaicScrollViewer?.VerticalOffset
                ?? _mosaicScrollView?.VerticalOffset
                ?? 0;

    private int OnSectionToggleStarting()
    {
        // Depth counter — not _suppressMosaicSelection — so mode/range/header
        // finally blocks cannot clear the guard while Assets rebuild.
        _restoreScrollOffset = CurrentMosaicVerticalOffset();
        _restoreScrollPending = true;
        if (GpuMosaicActive)
        {
            _sectionToggleGpuAnchor = GpuMosaic.CaptureAnchor();
            _sectionToggleGpuAnchorValid = true;
        }
        else
        {
            _sectionToggleGpuAnchorValid = false;
        }

        return _sectionToggleGuard.Start();
    }

    private void OnSectionToggleEpochArmed(int epoch)
    {
        // Newer republish wins; older MosaicRestoreReady / enqueued scroll must no-op.
        _sectionToggleRestoreEpoch = epoch;
    }

    private void OnMosaicRestoreReady(int epoch)
    {
        // Every successful Populate ends here (including empty / folder pick) —
        // settle mosaic focus-after-nav before section-toggle early returns.
        FinishMosaicFocusAfterPopulate();

        if (epoch != _sectionToggleRestoreEpoch)
        {
            // Superseded populate — do not apply this toggle's scroll/focus.
            // Leave _restoreScrollPending for the newer armed epoch.
            return;
        }

        if (!_restoreScrollPending && string.IsNullOrEmpty(ViewModel.PendingSectionFocusPath))
        {
            return;
        }

        // Focus runs in Ended under _suppressMosaicSelection — Select+Restore
        // must be atomic or expand SelectionChanged wipes multi-select (87e299d).
        _sectionToggleFocusPath = ViewModel.PendingSectionFocusPath;
        ViewModel.PendingSectionFocusPath = null;
        var offset = _restoreScrollOffset;
        var restoreScroll = _restoreScrollPending;
        _restoreScrollPending = false;
        var restoreEpoch = epoch;

        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Normal, () =>
        {
            // Drop stale enqueued restores if a newer toggle armed meanwhile.
            if (restoreEpoch != _sectionToggleRestoreEpoch)
            {
                return;
            }

            InvalidateMosaicLayout();
            // Force extent to refresh after collapsed tiles leave the display list
            // before clamping / restoring scroll (last-section collapse).
            GrdAssets.UpdateLayout();
            if (restoreScroll)
            {
                offset = ClampMosaicVerticalOffset(offset);
                if (GpuMosaicActive)
                {
                    GpuMosaic.ScrollTo(offset);
                }
                else
                {
                    _mosaicScrollViewer?.ChangeView(null, offset, null, disableAnimation: true);
                    _mosaicScrollView?.ScrollTo(
                        0,
                        offset,
                        new ScrollingScrollOptions(ScrollingAnimationMode.Disabled));
                }
            }

            _sectionToggleGpuAnchorValid = false;
            UpdateStickyFolderHeader();
        });
    }

    private void OnSectionToggleEnded(int epoch, int guardGeneration)
    {
        // gen ≤ Loaded mark → stale (ignore). Otherwise always decrement so
        // overlapping toggles cannot leave depth stuck at 1 (B1).
        if (!_sectionToggleGuard.TryEnd(guardGeneration, out var shouldRestore))
        {
            return;
        }

        if (!shouldRestore)
        {
            return;
        }

        // Depth hit 0: Focus + re-stamp ItemsView while SelectionChanged is
        // suppressed. Without suppress, RestoreMosaicSelectionHighlights'
        // per-index Select fires SelectionChanged and expand drops multi-select
        // (tiles are displayed again so MergeVisibleWithHiddenSelected cannot
        // preserve them). Matches 87e299d EndSectionToggleSelectionGuard order.
        _restoreScrollPending = false;
        _sectionToggleGpuAnchorValid = false;
        ViewModel.PendingSectionFocusPath = null;
        _suppressMosaicSelection = true;
        try
        {
            var path = _sectionToggleFocusPath;
            _sectionToggleFocusPath = null;
            if (!string.IsNullOrEmpty(path))
            {
                FocusFolderHeader(path);
            }

            RestoreMosaicSelectionHighlights();
        }
        finally
        {
            _suppressMosaicSelection = false;
        }

        if (epoch == _sectionToggleRestoreEpoch)
        {
            _sectionToggleRestoreEpoch = 0;
        }
    }

    /// <summary>
    /// NavigationCacheMode keeps this page across Unloaded. Leaving during a
    /// section republish nulls <see cref="LibraryViewModel.SectionToggleEnded"/>,
    /// so depth never decrements — stamp a reset mark (do not zero generation)
    /// and re-stamp highlights on every Loaded.
    /// </summary>
    private void ResetSectionToggleGuardOnLoaded()
    {
        _sectionToggleGuard.OnLoaded();
        _restoreScrollPending = false;
        _sectionToggleGpuAnchorValid = false;
        _sectionToggleRestoreEpoch = 0;
        _sectionToggleFocusPath = null;
        ViewModel.PendingSectionFocusPath = null;
        _suppressMosaicSelection = true;
        try
        {
            RestoreMosaicSelectionHighlights();
        }
        finally
        {
            _suppressMosaicSelection = false;
        }
    }

    private double ClampMosaicVerticalOffset(double offset)
    {
        if (GpuMosaicActive)
        {
            return MosaicSectionScrollRestore.ClampAfterExtentChange(
                offset,
                GpuMosaic.Slots,
                GpuMosaic.ViewportHeight);
        }

        var viewport = _mosaicScrollViewer?.ViewportHeight
            ?? _mosaicScrollView?.ViewportHeight
            ?? 0;
        var extent = _mosaicScrollViewer?.ExtentHeight
            ?? _mosaicScrollView?.ExtentHeight
            ?? 0;
        return MosaicSectionScrollRestore.ClampVerticalOffset(offset, viewport, extent);
    }

    private void RequestGalleryOverlayFocus()
    {
        GrdGalleryOverlay.Focus(FocusState.Programmatic);
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            if (ViewModel.IsGalleryOverlayOpen)
            {
                GrdGalleryOverlay.Focus(FocusState.Programmatic);
            }
        });
    }

    private void FocusFolderHeader(string sectionPath)
    {
        var index = -1;
        for (var i = 0; i < ViewModel.Assets.Count; i++)
        {
            var asset = ViewModel.Assets[i];
            if (asset.IsFolderHeader
                && string.Equals(asset.FolderGroupPath, sectionPath, StringComparison.OrdinalIgnoreCase))
            {
                index = i;
                break;
            }
        }

        if (index < 0)
        {
            return;
        }

        // ItemsView has no TryGetElement in WASDK 2.3 — Select realizes the
        // container for focus. Caller must keep _suppressMosaicSelection so
        // SelectionChanged cannot wipe asset selection; RestoreMosaicSelectionHighlights
        // re-applies the real selection afterward (same order as 87e299d).
        GrdAssets.Select(index);
        var tag = ViewModel.Assets[index].MosaicTag;
        if (string.IsNullOrEmpty(tag))
        {
            return;
        }

        var container = FindRealizedItemContainerByTag(GrdAssets, tag);
        container?.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = false });
        container?.Focus(FocusState.Programmatic);
    }

    /// <summary>
    /// Breadth-first over realized <see cref="ItemContainer"/>s only (capped) —
    /// not a full visual-tree walk of every tile descendant.
    /// </summary>
    private static FrameworkElement? FindRealizedItemContainerByTag(DependencyObject root, string tag)
    {
        var queue = new Queue<DependencyObject>();
        queue.Enqueue(root);
        var visited = 0;
        const int maxNodes = 500;
        while (queue.Count > 0 && visited < maxNodes)
        {
            var node = queue.Dequeue();
            visited++;
            if (node is ItemContainer container)
            {
                if (container.Tag is string text
                    && string.Equals(text, tag, StringComparison.Ordinal))
                {
                    return container;
                }

                // Tag lives on the ItemContainer; skip its deep content tree.
                continue;
            }

            var count = VisualTreeHelper.GetChildrenCount(node);
            for (var i = 0; i < count; i++)
            {
                queue.Enqueue(VisualTreeHelper.GetChild(node, i));
            }
        }

        return null;
    }

    private void HideStickyFolderHeader()
    {
        _stickySection = null;
        BrdStickyFolderHeader.Visibility = Visibility.Collapsed;
    }

    private void BtnStickyCollapse_Click(object sender, RoutedEventArgs e)
    {
        if (_stickySection is not null)
        {
            ViewModel.ToggleFolderSectionCommand.Execute(_stickySection);
        }
    }

    private void BtnStickyFolderOpen_Click(object sender, RoutedEventArgs e)
    {
        if (_stickySection is not null)
        {
            RequestMosaicFocusAfterNav();
            ViewModel.SelectFolderGroup(_stickySection);
        }
    }

    private void TglStickyFlatten_Changed(object sender, RoutedEventArgs e)
    {
        var want = TglStickyFlatten.IsChecked == true;
        if (ViewModel.FlattenSubfolders != want)
        {
            ViewModel.FlattenSubfolders = want;
        }
    }

    private static T? FindDescendant<T>(DependencyObject root) where T : DependencyObject
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T found)
            {
                return found;
            }

            var nested = FindDescendant<T>(child);
            if (nested is not null)
            {
                return nested;
            }
        }

        return null;
    }

    private void LogLibraryShow(bool pageReused)
    {
        ThumbTimingLog.Write(ThumbTimingLog.LibraryShowLine(
            pageReused,
            previewKept: pageReused,
            _thumbQueue.InFlight,
            _thumbQueue.Cap,
            _thumbMemory.Count,
            Environment.CurrentManagedThreadId));
    }

    private void HookOverlayGallery()
    {
        if (_hookedOverlay is not null)
        {
            _hookedOverlay.PropertyChanged -= OverlayGallery_PropertyChanged;
        }

        _hookedOverlay = ViewModel.OverlayGallery;
        if (_hookedOverlay is not null)
        {
            _hookedOverlay.PropertyChanged += OverlayGallery_PropertyChanged;
        }
    }

    private void OverlayGallery_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(GalleryViewModel.StillRevision)
            or nameof(GalleryViewModel.IsVideo)
            or nameof(GalleryViewModel.IsImage)
            or nameof(GalleryViewModel.Surface))
        {
            UpdateOverlayMedia();
        }

        if (e.PropertyName is nameof(GalleryViewModel.StillRevision)
            or nameof(GalleryViewModel.Title)
            or nameof(GalleryViewModel.PositionLabel))
        {
            SyncOverlayPagerChipText();
        }

        if (e.PropertyName is nameof(GalleryViewModel.LoopVideo))
        {
            ApplyOverlayLoop();
        }

        if (e.PropertyName is nameof(GalleryViewModel.ShowDetails))
        {
            SyncOverlayToolbarMaxWidth();
        }
    }

    private async Task AssignPreviewAsync(
        int epoch,
        CancellationToken token,
        string? decodePath,
        int decodeWidth,
        int decodeHeight,
        double scale,
        string source,
        int longEdge)
    {
        CappedBgra? decoded = null;
        var decodeThread = Environment.CurrentManagedThreadId;
        var outcome = await ThumbDecodeRun.RunAsync(token, async ct =>
        {
            if (string.IsNullOrEmpty(decodePath) || AppServices.Thumbnails is null)
            {
                return;
            }

            decoded = await AppServices.Thumbnails
                .DecodeCappedBgraAsync(decodePath, decodeWidth, decodeHeight, ct)
                .ConfigureAwait(false);
            decodeThread = Environment.CurrentManagedThreadId;
        }).ConfigureAwait(false);

        if (outcome.Cancelled || epoch != Volatile.Read(ref _previewEpoch))
        {
            if (outcome.Cancelled)
            {
                ThumbTimingLog.Write(ThumbTimingLog.PreviewLine(
                    capped: true,
                    decodeWidth,
                    decodeHeight,
                    scale,
                    source,
                    longEdge,
                    outcome.Milliseconds,
                    decodeThread,
                    decodeThread));
            }

            return;
        }

        var frame = decoded;
        var milliseconds = frame?.Milliseconds ?? outcome.Milliseconds;
        await UiDispatch.RunAsync(() =>
        {
            if (epoch != _previewEpoch)
            {
                return;
            }

            ImgPreview.Source = frame is { } pixels
                ? BgraBitmap(pixels.Bgra, pixels.Width, pixels.Height)
                : null;
            ThumbTimingLog.Write(ThumbTimingLog.PreviewLine(
                capped: true,
                frame?.Width ?? decodeWidth,
                frame?.Height ?? decodeHeight,
                scale,
                source,
                longEdge,
                milliseconds,
                decodeThread,
                Environment.CurrentManagedThreadId));
        });
    }

    private async void UpdatePreview()
    {
        // Hidden — no decode, pause any preview video. Overlay still decodes.
        if (_previewPaneMode is not (PaneMode.Docked or PaneMode.Overlay))
        {
            PausePreviewPaneMedia();
            return;
        }

        var epoch = Interlocked.Increment(ref _previewEpoch);
        _previewCts?.Cancel();
        _previewCts = new CancellationTokenSource();
        var previewToken = _previewCts.Token;
        if (ViewModel.IsImagePreview && ViewModel.PreviewPath is not null)
        {
            var scale = RasterScale();
            var dipWidth = ImgPreview.ActualWidth > 1 ? ImgPreview.ActualWidth : 340;
            var dipHeight = ImgPreview.ActualHeight > 1 ? ImgPreview.ActualHeight : 220;
            var (decodeWidth, decodeHeight) = ThumbScheduler.DecodePixels(dipWidth, dipHeight, scale);
            var asset = ViewModel.SelectedAsset;
            var sameFile = asset is not null
                && string.Equals(asset.Path, ViewModel.PreviewPath, StringComparison.OrdinalIgnoreCase);
            var longEdge = sameFile ? ThumbScheduler.LongEdge(asset!.Width, asset.Height) : 0;
            var shown = ThumbScheduler.PreviewSource(
                ViewModel.PreviewPath,
                sameFile ? asset!.ThumbPath : null,
                longEdge,
                Math.Max(decodeWidth, decodeHeight));
            if (!string.IsNullOrEmpty(shown)
                && !string.Equals(shown, ViewModel.PreviewPath, StringComparison.OrdinalIgnoreCase)
                && (GalleryMedia.IsRemoteUri(shown) || !CloudFile.Exists(shown) || CloudFile.IsOnlineOnly(shown)))
            {
                shown = ViewModel.PreviewPath;
            }

            var source = string.Equals(shown, ViewModel.PreviewPath, StringComparison.OrdinalIgnoreCase)
                ? "original"
                : "disk-thumb";
            var decodePath = PathForPixelDecode(shown);
            _ = AssignPreviewAsync(epoch, previewToken, decodePath, decodeWidth, decodeHeight, scale, source, longEdge);
        }
        else
        {
            ImgPreview.Source = null;
        }

        if (ViewModel.IsVideoPreview && ViewModel.PreviewPath is not null
            && !AccessService.WouldHydrateOnOpen(ViewModel.PreviewPath))
        {
            try
            {
                var file = await StorageFile.GetFileFromPathAsync(ViewModel.PreviewPath);
                // Pane may have hidden mid-await — do not arm a collapsed player.
                if (epoch != Volatile.Read(ref _previewEpoch)
                    || _previewPaneMode is not (PaneMode.Docked or PaneMode.Overlay))
                {
                    return;
                }

                MpePreview.Source = MediaSource.CreateFromStorageFile(file);
            }
            catch
            {
                if (epoch == Volatile.Read(ref _previewEpoch))
                {
                    MpePreview.Source = null;
                }
            }
        }
        else
        {
            MpePreview.Source = null;
        }
    }

    private int _overlayMediaEpoch;

    private async void UpdateOverlayMedia()
    {
        var epoch = Interlocked.Increment(ref _overlayMediaEpoch);
        var gallery = ViewModel.OverlayGallery;
        SrfOverlayStill.IsReviewMode = ViewModel.IsReviewMode;
        SrfOverlayStill.Bind(ViewModel.IsGalleryOverlayOpen && gallery is { IsImage: true } ? gallery : null);
        SyncOverlayMesh();

        if (gallery is { IsVideo: true, CurrentPath: not null } video
            && !AccessService.WouldHydrateOnOpen(video.CurrentPath))
        {
            var wasMaximized = ViewerMediaElement.IsPresenterMaximized(App.Window?.AppWindow);
            BtnGalleryPlay.Visibility = Microsoft.UI.Xaml.Visibility.Visible;
            try
            {
                EnsureOverlayPlayer();
                var file = await StorageFile.GetFileFromPathAsync(video.CurrentPath);
                if (epoch != _overlayMediaEpoch)
                {
                    return;
                }

                MpeOverlay.Source = MediaSource.CreateFromStorageFile(file);
                ViewerMediaElement.SuppressFullWindow(MpeOverlay);
                ViewerMediaElement.RestoreIfVideoMaximized(App.Window?.AppWindow, wasMaximized);
                SyncVideoBrowseSwipeHitTest();
            }
            catch
            {
                if (epoch == _overlayMediaEpoch)
                {
                    MpeOverlay.Source = null;
                    SyncVideoBrowseSwipeHitTest();
                }
            }
        }
        else
        {
            BtnGalleryPlay.Visibility = Microsoft.UI.Xaml.Visibility.Collapsed;
            MpeOverlay.Source = null;
            SyncVideoBrowseSwipeHitTest();
        }
    }

    private void EnsureOverlayPlayer()
    {
        if (MpeOverlay.MediaPlayer is null)
        {
            MpeOverlay.SetMediaPlayer(new Windows.Media.Playback.MediaPlayer());
        }

        ViewerMediaElement.SuppressFullWindow(MpeOverlay);
        ApplyOverlayLoop();
        ApplyOverlayVolume();
        VolOverlay.AttachTransport(MpeOverlay.TransportControls);
        VolOverlay.VolumeChanged -= OverlayVolume_Changed;
        VolOverlay.VolumeChanged += OverlayVolume_Changed;
        VolOverlay.SyncFromStore();
        var session = MpeOverlay.MediaPlayer?.PlaybackSession;
        if (session is not null)
        {
            session.PlaybackStateChanged -= OverlayPlayback_StateChanged;
            session.PlaybackStateChanged += OverlayPlayback_StateChanged;
        }

        SyncVideoBrowseSwipeHitTest();
    }

    private void ApplyOverlayLoop()
    {
        var player = MpeOverlay.MediaPlayer;
        if (player is null)
        {
            return;
        }

        player.IsLoopingEnabled = ViewModel.OverlayGallery?.LoopVideo ?? GalleryChrome.DefaultLoopVideo;
    }

    private void ApplyOverlayVolume() =>
        Controls.VolumeControl.ApplyToPlayer(MpeOverlay.MediaPlayer);

    private void OverlayVolume_Changed(object? sender, EventArgs e) => ApplyOverlayVolume();

    private void BtnGalleryPlay_Click(object sender, RoutedEventArgs e)
    {
        EnsureOverlayPlayer();
        var player = MpeOverlay.MediaPlayer;
        if (player is null)
        {
            return;
        }

        player.Play();
        BtnGalleryPlay.Visibility = Microsoft.UI.Xaml.Visibility.Collapsed;
        SyncVideoBrowseSwipeHitTest();
    }

    private async Task<OrganizeChoice?> AskOrganizeChoiceAsync()
    {
        var inSource = new RadioButton { Content = "Stay in the current source folders", IsChecked = true, GroupName = "org" };
        AutomationProperties.SetAutomationId(inSource, "RadOrganizeInSource");
        var dest = new RadioButton { Content = "Move to a destination folder", GroupName = "org" };
        AutomationProperties.SetAutomationId(dest, "RadOrganizeDestination");
        var folderBox = new TextBox { Header = "Destination", IsReadOnly = true, PlaceholderText = "Pick a folder if moving out of source" };
        AutomationProperties.SetAutomationId(folderBox, "TxtOrganizeDestination");
        var pick = new Button { Content = "Pick destination" };
        AutomationProperties.SetAutomationId(pick, "BtnPickOrganizeDestination");
        string? destPath = null;
        pick.Click += async (_, _) => await ErrorReporter.RunAsync("Pick destination", null, async () =>
        {
            var folder = await AppServices.Access.PickFolderAsync();
            if (folder is not null)
            {
                destPath = folder.Path;
                folderBox.Text = folder.Path;
                dest.IsChecked = true;
            }
        });

        var folderTemplate = new TextBox
        {
            Header = "Folder template",
            Text = "{Character}/{tags:2}"
        };
        AutomationProperties.SetAutomationId(folderTemplate, "TxtFolderTemplate");
        var fileTemplate = new TextBox
        {
            Header = "Filename template",
            Text = "{Character}-{tags}.{ext}"
        };
        AutomationProperties.SetAutomationId(fileTemplate, "TxtFileTemplate");

        var panel = new StackPanel { Spacing = 12 };
        panel.Children.Add(new TextBlock
        {
            Text = "Choose where organized files go. Review the dry-run table before applying.",
            TextWrapping = TextWrapping.Wrap
        });
        panel.Children.Add(inSource);
        panel.Children.Add(dest);
        panel.Children.Add(folderBox);
        panel.Children.Add(pick);
        panel.Children.Add(folderTemplate);
        panel.Children.Add(fileTemplate);

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Organize assets",
            PrimaryButtonText = "Preview",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
            Content = panel
        };
        dialog.Style = Application.Current.Resources["DefaultContentDialogStyle"] as Style;
        var result = await dialog.ShowAsync();
        if (result != ContentDialogResult.Primary)
        {
            return null;
        }

        var useDest = dest.IsChecked == true;
        if (useDest && string.IsNullOrWhiteSpace(destPath))
        {
            ViewModel.InfoMessage = "Pick a destination folder or stay in source.";
            ViewModel.ShowInfo = true;
            return null;
        }

        return new OrganizeChoice
        {
            Policy = useDest ? DestinationPolicy.Destination : DestinationPolicy.InSource,
            DestinationRoot = destPath,
            FolderTemplate = string.IsNullOrWhiteSpace(folderTemplate.Text) ? "{Character}/{tags:2}" : folderTemplate.Text,
            FileTemplate = string.IsNullOrWhiteSpace(fileTemplate.Text) ? "{Character}-{tags}.{ext}" : fileTemplate.Text
        };
    }

    private async Task<DeleteRejectedChoice?> AskDeleteRejectedAsync(DeleteRejectedPrompt prompt)
    {
        var dialog = new DeleteRejectedDialog(prompt) { XamlRoot = XamlRoot };
        var result = await dialog.ShowAsync();
        return result == ContentDialogResult.Primary ? dialog.Choice : null;
    }

    private async Task<bool> AskConfirmAsync(string title, string body, string primary)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = title,
            Content = body,
            PrimaryButtonText = primary,
            CloseButtonText = "Cancel",
            // Cancel is the accent/safe default (#101 / selection mockups v2).
            DefaultButton = ContentDialogButton.Close
        };
        dialog.Style = Application.Current.Resources["DefaultContentDialogStyle"] as Style;
        if (string.Equals(primary, SelectCommandBar.DeletePrimary, StringComparison.Ordinal)
            && Application.Current.Resources.TryGetValue("SystemFillColorCriticalBrush", out var critical)
            && critical is Brush criticalBrush
            && Application.Current.Resources.TryGetValue("TextOnAccentFillColorPrimaryBrush", out var onAccent)
            && onAccent is Brush onAccentBrush)
        {
            var deleteStyle = new Style(typeof(Button));
            deleteStyle.Setters.Add(new Setter(Control.BackgroundProperty, criticalBrush));
            deleteStyle.Setters.Add(new Setter(Control.ForegroundProperty, onAccentBrush));
            dialog.PrimaryButtonStyle = deleteStyle;
        }

        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    /// <summary>T2: &gt;10 chip × confirm — flyout anchored to the chip's Remove button (t2-04a).</summary>
    private async Task<bool> AskChipRemoveConfirmAsync(AssignedTagItem item, int affectedFiles)
    {
        var anchor = FindDescendantByAutomationId(LstTags, item.RemoveAutomationId) as FrameworkElement
            ?? LstTags;
        return await ShowRemoveConfirmFlyoutAsync(
            anchor,
            TagRemoveConfirm.ChipFlyoutTitle(item.TagName, affectedFiles),
            TagRemoveConfirm.ChipFlyoutBody);
    }

    /// <summary>T2: &gt;10 Remove from all confirm — flyout on the bar button.</summary>
    private Task<bool> AskBarRemoveConfirmAsync(string tagNames, int affectedFiles) =>
        ShowRemoveConfirmFlyoutAsync(
            BtnRemoveFromAll,
            TagRemoveConfirm.ChipFlyoutTitle(tagNames, affectedFiles),
            TagRemoveConfirm.ChipFlyoutBody);

    private async Task<bool> ShowRemoveConfirmFlyoutAsync(
        FrameworkElement anchor,
        string title,
        string body)
    {
        var tcs = new TaskCompletionSource<bool>();
        var titleBlock = new TextBlock
        {
            Text = title,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap
        };
        var bodyBlock = new TextBlock
        {
            Text = body,
            Margin = new Thickness(0, 4, 0, 0),
            TextWrapping = TextWrapping.Wrap,
            Style = Application.Current.Resources["CaptionTextBlockStyle"] as Style,
            Foreground = Application.Current.Resources["TextFillColorSecondaryBrush"] as Brush
        };
        var removeBtn = new Button
        {
            Content = TagRemoveConfirm.Primary,
            Style = Application.Current.Resources["AccentButtonStyle"] as Style,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            MinWidth = 100
        };
        AutomationProperties.SetAutomationId(removeBtn, "BtnChipRemoveConfirm");
        var cancelBtn = new Button
        {
            Content = TagRemoveConfirm.Cancel,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            MinWidth = 100
        };
        AutomationProperties.SetAutomationId(cancelBtn, "BtnChipRemoveCancel");
        var actions = new Grid { Margin = new Thickness(0, 12, 0, 0), ColumnSpacing = 8 };
        actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(removeBtn, 0);
        Grid.SetColumn(cancelBtn, 1);
        actions.Children.Add(removeBtn);
        actions.Children.Add(cancelBtn);

        var root = new StackPanel { Spacing = 0, Width = 280 };
        root.Children.Add(titleBlock);
        root.Children.Add(bodyBlock);
        root.Children.Add(actions);

        var flyout = new Flyout
        {
            Content = root,
            Placement = Microsoft.UI.Xaml.Controls.Primitives.FlyoutPlacementMode.Bottom
        };
        AutomationProperties.SetAutomationId(flyout, "FlyChipRemoveConfirm");

        void Complete(bool remove)
        {
            flyout.Hide();
            tcs.TrySetResult(remove);
        }

        removeBtn.Click += (_, _) => Complete(true);
        cancelBtn.Click += (_, _) => Complete(false);
        flyout.Closed += (_, _) => tcs.TrySetResult(false);
        flyout.ShowAt(anchor);
        return await tcs.Task;
    }

    private static DependencyObject? FindDescendantByAutomationId(DependencyObject root, string automationId)
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is FrameworkElement fe
                && string.Equals(
                    AutomationProperties.GetAutomationId(fe),
                    automationId,
                    StringComparison.Ordinal))
            {
                return child;
            }

            var nested = FindDescendantByAutomationId(child, automationId);
            if (nested is not null)
            {
                return nested;
            }
        }

        return null;
    }

    /// <summary>T2-04b Remove tags… anchored flyout: filter, select all, most-used, usage bars.</summary>
    private async Task<IReadOnlyList<string>?> AskRemoveTagsAsync()
    {
        var picks = ViewModel.RemovableTags;
        if (picks.Count == 0)
        {
            return null;
        }

        foreach (var pick in picks)
        {
            pick.IsChecked = false;
        }

        var fileCount = Math.Max(ViewModel.SelectionCount, picks.Max(p => p.SelectionTotal));
        var tcs = new TaskCompletionSource<IReadOnlyList<string>?>();
        var visible = new System.Collections.ObjectModel.ObservableCollection<RemovableTagPick>(picks);

        var title = new TextBlock
        {
            Text = TagRemoveConfirm.DialogTitle(fileCount),
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            FontSize = 16,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(16, 0, 16, 0)
        };
        AutomationProperties.SetAutomationId(title, "TxtRemoveTagsTitle");

        var hint = new TextBlock
        {
            Text = TagRemoveConfirm.DialogHint,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(16, 4, 16, 10),
            Style = Application.Current.Resources["CaptionTextBlockStyle"] as Style,
            Foreground = Application.Current.Resources["TextFillColorSecondaryBrush"] as Brush
        };

        var filter = new TextBox
        {
            PlaceholderText = TagRemoveFlyout.FilterPlaceholder,
            Margin = new Thickness(16, 0, 16, 8)
        };
        AutomationProperties.SetAutomationId(filter, "TxtRemoveTagsFilter");
        AutomationProperties.SetName(filter, TagRemoveFlyout.FilterPlaceholder);

        var selectAll = new CheckBox
        {
            Content = TagRemoveFlyout.SelectAllLabel,
            MinWidth = 0,
            IsThreeState = true,
            IsChecked = false,
            VerticalAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetAutomationId(selectAll, "ChkRemoveTagsSelectAll");

        var sortLabel = new TextBlock
        {
            Text = TagRemoveFlyout.SortMostUsedLabel,
            VerticalAlignment = VerticalAlignment.Center,
            Style = Application.Current.Resources["CaptionTextBlockStyle"] as Style,
            Foreground = Application.Current.Resources["TextFillColorSecondaryBrush"] as Brush
        };
        AutomationProperties.SetAutomationId(sortLabel, "TxtRemoveTagsSort");

        var selectRow = new Grid { Margin = new Thickness(16, 0, 16, 6), ColumnSpacing = 10 };
        selectRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        selectRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(selectAll, 0);
        Grid.SetColumn(sortLabel, 1);
        sortLabel.HorizontalAlignment = HorizontalAlignment.Right;
        selectRow.Children.Add(selectAll);
        selectRow.Children.Add(sortLabel);

        var list = new ListView
        {
            SelectionMode = ListViewSelectionMode.None,
            MaxHeight = 288,
            ItemsSource = visible,
            Margin = new Thickness(4, 0, 4, 0)
        };
        AutomationProperties.SetAutomationId(list, "LstRemoveTags");
        list.ItemTemplate = BuildRemovableTagTemplate();
        list.ContainerContentChanging += RemovableTag_ContainerContentChanging;

        var impliedNames = ViewModel.ImpliedAssignedTags.Select(t => t.TagName).ToList();
        var impliedNote = new Border
        {
            Margin = new Thickness(16, 8, 16, 0),
            Padding = new Thickness(10, 8, 10, 8),
            CornerRadius = new CornerRadius(4),
            Background = Application.Current.Resources["ControlFillColorSecondaryBrush"] as Brush,
            Visibility = impliedNames.Count > 0 ? Visibility.Visible : Visibility.Collapsed
        };
        var impliedText = new TextBlock
        {
            Text = TagRemoveFlyout.ImpliedNote(impliedNames),
            TextWrapping = TextWrapping.Wrap,
            Style = Application.Current.Resources["CaptionTextBlockStyle"] as Style,
            Foreground = Application.Current.Resources["TextFillColorSecondaryBrush"] as Brush
        };
        AutomationProperties.SetAutomationId(impliedText, "TxtRemoveTagsImplied");
        impliedNote.Child = impliedText;

        var summary = new TextBlock
        {
            VerticalAlignment = VerticalAlignment.Center,
            Style = Application.Current.Resources["CaptionTextBlockStyle"] as Style,
            Foreground = Application.Current.Resources["TextFillColorSecondaryBrush"] as Brush,
            Text = TagRemoveConfirm.AssignmentSummary(0)
        };
        AutomationProperties.SetAutomationId(summary, "TxtRemoveTagsSummary");

        var removeBtn = new Button
        {
            Content = TagRemoveConfirm.RemoveButtonLabel(0),
            Style = Application.Current.Resources["AccentButtonStyle"] as Style,
            IsEnabled = false,
            MinWidth = 120
        };
        AutomationProperties.SetAutomationId(removeBtn, "BtnRemoveTagsConfirm");
        var cancelBtn = new Button
        {
            Content = TagRemoveConfirm.Cancel,
            MinWidth = 88
        };
        AutomationProperties.SetAutomationId(cancelBtn, "BtnRemoveTagsCancel");

        var footer = new Grid { Margin = new Thickness(16, 12, 16, 0), ColumnSpacing = 8 };
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(summary, 0);
        Grid.SetColumn(removeBtn, 1);
        Grid.SetColumn(cancelBtn, 2);
        footer.Children.Add(summary);
        footer.Children.Add(removeBtn);
        footer.Children.Add(cancelBtn);

        var root = new StackPanel { Spacing = 0, Width = 396, Padding = new Thickness(0, 14, 0, 12) };
        root.Children.Add(title);
        root.Children.Add(hint);
        root.Children.Add(filter);
        root.Children.Add(selectRow);
        root.Children.Add(list);
        root.Children.Add(impliedNote);
        root.Children.Add(footer);

        var flyout = new Flyout
        {
            Content = root,
            Placement = Microsoft.UI.Xaml.Controls.Primitives.FlyoutPlacementMode.Bottom
        };
        AutomationProperties.SetAutomationId(flyout, "FlyRemoveTags");

        var completed = false;
        void Complete(IReadOnlyList<string>? result)
        {
            if (completed)
            {
                return;
            }

            completed = true;
            flyout.Hide();
            tcs.TrySetResult(result);
        }

        void ApplyFilter()
        {
            var filtered = TagRemoveFlyout.FilterByName(picks, filter.Text, p => p.Name);
            visible.Clear();
            foreach (var row in filtered)
            {
                visible.Add(row);
            }

            RefreshChrome();
        }

        void RefreshChrome()
        {
            var checkedCount = TagRemoveFlyout.CheckedTagCount(picks.Select(p => p.IsChecked));
            removeBtn.IsEnabled = checkedCount > 0;
            removeBtn.Content = TagRemoveConfirm.RemoveButtonLabel(checkedCount);
            summary.Text = TagRemoveConfirm.AssignmentSummary(
                TagRemoveFlyout.CheckedAssignmentCount(picks.Select(p => (p.IsChecked, p.AppliedCount))));
            selectAll.IsChecked = TagRemoveFlyout.SelectAllState(visible.Select(p => p.IsChecked));
        }

        filter.TextChanged += (_, _) => ApplyFilter();
        selectAll.Click += (_, _) =>
        {
            var target = TagRemoveFlyout.SelectAllState(visible.Select(p => p.IsChecked)) != true;
            foreach (var row in visible)
            {
                row.IsChecked = target;
            }

            RefreshChrome();
        };

        foreach (var pick in picks)
        {
            pick.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName is nameof(RemovableTagPick.IsChecked) or null)
                {
                    RefreshChrome();
                }
            };
        }

        removeBtn.Click += (_, _) =>
            Complete(picks.Where(p => p.IsChecked).Select(p => p.TagId).ToList());
        cancelBtn.Click += (_, _) => Complete(null);
        flyout.Closed += (_, _) => tcs.TrySetResult(null);

        RefreshChrome();
        // Multi keeps BtnRemoveTags; single-image t8-03 anchors on the ⋯ button.
        FrameworkElement anchor = ViewModel.ShowRemoveTagsLink
            ? BtnRemoveTags
            : BtnTagsMore;
        flyout.ShowAt(anchor);
        return await tcs.Task;
    }

    private static void RemovableTag_ContainerContentChanging(
        ListViewBase sender,
        ContainerContentChangingEventArgs args)
    {
        if (args.InRecycleQueue || args.Item is not RemovableTagPick pick)
        {
            return;
        }

        // Tag-colour dot (not accent) — DataTemplate Binding cannot convert hex → Brush.
        if (FindDescendantByAutomationId(args.ItemContainer, "BrdRemoveTagDot") is Border dot)
        {
            dot.Background = TagColor.ChipFill(pick.DotColor);
        }
    }

    private static DataTemplate BuildRemovableTagTemplate() =>
        (DataTemplate)Microsoft.UI.Xaml.Markup.XamlReader.Load(
            """
            <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                          xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
              <Grid ColumnSpacing="10" Padding="12,0" Height="36">
                <Grid.ColumnDefinitions>
                  <ColumnDefinition Width="Auto"/>
                  <ColumnDefinition Width="Auto"/>
                  <ColumnDefinition Width="*"/>
                  <ColumnDefinition Width="Auto"/>
                </Grid.ColumnDefinitions>
                <CheckBox Grid.Column="0"
                          IsChecked="{Binding IsChecked, Mode=TwoWay}"
                          MinWidth="0"
                          VerticalAlignment="Center"/>
                <Border x:Name="BrdRemoveTagDot"
                        Grid.Column="1"
                        Width="8" Height="8" CornerRadius="4"
                        VerticalAlignment="Center"
                        AutomationProperties.AutomationId="BrdRemoveTagDot"/>
                <TextBlock Grid.Column="2" Text="{Binding Name}" VerticalAlignment="Center"
                           TextTrimming="CharacterEllipsis"/>
                <StackPanel Grid.Column="3" Orientation="Horizontal" Spacing="8"
                            VerticalAlignment="Center">
                  <Border Width="60" Height="4" CornerRadius="2" VerticalAlignment="Center"
                          Background="{ThemeResource ControlAltFillColorTertiaryBrush}">
                    <Border HorizontalAlignment="Left" Height="4" CornerRadius="2"
                            Width="{Binding UsageBarWidth}"
                            Background="{ThemeResource TextFillColorSecondaryBrush}"/>
                  </Border>
                  <TextBlock Text="{Binding CountLabel}" VerticalAlignment="Center"
                             Width="46" TextAlignment="Right"
                             Foreground="{ThemeResource TextFillColorSecondaryBrush}"
                             Style="{StaticResource CaptionTextBlockStyle}"/>
                </StackPanel>
              </Grid>
            </DataTemplate>
            """);

    private async Task<Room?> AskRoomAsync(IReadOnlyList<Room> rooms)
    {
        var list = new ListView
        {
            ItemsSource = rooms,
            ItemTemplate = Application.Current.Resources["RoomPickTemplate"] as DataTemplate,
            SelectedIndex = 0,
            MaxHeight = 240
        };
        AutomationProperties.SetAutomationId(list, "LstPickRoom");
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Add to room",
            Content = list,
            PrimaryButtonText = "Add",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary
        };
        dialog.Style = Application.Current.Resources["DefaultContentDialogStyle"] as Style;
        var result = await dialog.ShowAsync();
        return result == ContentDialogResult.Primary ? list.SelectedItem as Room : null;
    }

    private async void BtnGallerySetThumb_Click(object sender, RoutedEventArgs e)
    {
        var gallery = ViewModel.OverlayGallery;
        if (gallery is null || !gallery.CanSetVideoThumb)
        {
            return;
        }

        await ErrorReporter.RunAsync(
            "Set mosaic thumbnail",
            msg =>
            {
                ViewModel.InfoMessage = msg;
                ViewModel.ShowInfo = true;
                ViewModel.StatusText = msg;
            },
            async () =>
            {
                EnsureOverlayPlayer();
                var item = gallery.Current;
                var path = gallery.CurrentPath;
                var hash = item?.ContentHash;
                if (item is null || string.IsNullOrEmpty(path) || string.IsNullOrEmpty(hash))
                {
                    throw new InvalidOperationException(gallery.SetVideoThumbTooltip);
                }

                var info = await VideoFrameThumb.CaptureMosaicAsync(
                    MpeOverlay.MediaPlayer,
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
                    BitmapImage? image = null;
                    try
                    {
                        image = new BitmapImage
                        {
                            CreateOptions = BitmapCreateOptions.IgnoreImageCache,
                            UriSource = new Uri(info.Value.Path, UriKind.Absolute)
                        };
                    }
                    catch
                    {
                        image = null;
                    }

                    gallery.ApplyMosaicThumb(info.Value.Path, image);
                    ViewModel.InfoMessage = "Mosaic thumbnail updated.";
                    ViewModel.ShowInfo = true;
                    ViewModel.StatusText = ViewModel.InfoMessage;
                });
            });
    }

}
