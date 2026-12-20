using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Palace.Helpers;
using Palace.Models;
using Palace.Services;

namespace Palace.ViewModels;

/// <summary>
/// Library: Review mode — swipe / hotkey keep·reject·skip over a queue.
/// Reject moves into sibling <c>_rejected</c>; Skip leaves the file and is undoable.
/// Touch swipe classify is <see cref="TouchGestures.ClassifyReviewSwipe"/> (Gesture PR).
/// Queue is frozen at start (filter/sort mid-review does not rebuild it).
/// </summary>
public partial class LibraryViewModel
{
    private ReviewSession? _review;
    private List<AssetItem> _reviewItems = [];
    private readonly ReviewApplyGate _reviewApply = new();
    private readonly ReviewRejectQueue _reviewRejectQueue = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ReviewProgressText))]
    [NotifyPropertyChangedFor(nameof(ReviewSkippedLabel))]
    [NotifyPropertyChangedFor(nameof(ShowReviewSkipped))]
    [NotifyPropertyChangedFor(nameof(ShowReviewChrome))]
    [NotifyPropertyChangedFor(nameof(ShowReviewDecideButtons))]
    [NotifyPropertyChangedFor(nameof(ShowReviewUndoButton))]
    [NotifyPropertyChangedFor(nameof(CanReviewDecide))]
    [NotifyPropertyChangedFor(nameof(CanReviewUndo))]
    public partial bool IsReviewMode { get; set; }

    public string ReviewProgressText => _review?.ProgressText ?? "";

    public string ReviewSkippedLabel => _review?.ReviewSkippedLabel ?? "";

    public bool ShowReviewSkipped => _review?.CanReviewSkipped == true;

    public bool ShowReviewChrome => IsReviewMode && IsGalleryOverlayOpen;

    /// <summary>
    /// Reject / Keep / Skip stay visible for the open item; disable while busy
    /// (no visibility blink).
    /// </summary>
    public bool ShowReviewDecideButtons =>
        IsReviewMode && IsGalleryOverlayOpen && _review is not null && !_review.IsComplete;

    public bool CanReviewDecide =>
        ShowReviewDecideButtons && !_reviewApply.IsBusy && _review?.CanDecide == true;

    /// <summary>Undo stays visible after the last item while history remains.</summary>
    public bool ShowReviewUndoButton =>
        IsReviewMode && IsGalleryOverlayOpen && _review?.CanUndo == true;

    public bool CanReviewUndo => ShowReviewUndoButton && !_reviewApply.IsBusy;

    /// <summary>
    /// Start Review on the selection when tiles are selected; otherwise the
    /// visible mosaic (non-headers, not already in <c>_rejected</c>). Opens the
    /// overlay on the first item. Queue is frozen for the session.
    /// </summary>
    [RelayCommand]
    private void StartReview()
    {
        var items = ReviewTargets();
        if (items.Count == 0)
        {
            Notify("Select assets or open a folder with files to review.");
            return;
        }

        _review = new ReviewSession(items.Select(i => i.Id));
        var order = _review.Queue
            .Select((id, index) => (id, index))
            .ToDictionary(x => x.id, x => x.index, StringComparer.Ordinal);
        _reviewItems = items
            .GroupBy(i => i.Id, StringComparer.Ordinal)
            .Select(g => g.First())
            .Where(i => order.ContainsKey(i.Id))
            .OrderBy(i => order[i.Id])
            .ToList();
        if (_reviewItems.Count == 0)
        {
            _review = null;
            Notify("Select assets or open a folder with files to review.");
            return;
        }

        IsReviewMode = true;
        OverlayGallery = new GalleryViewModel(_reviewItems, 0, _catalog);
        IsGalleryOverlayOpen = true;
        HydrateAfterLibraryOpen(_reviewItems[0]);
        BumpReview();
    }

    [RelayCommand]
    private void EndReview() => EndReviewCore(announce: false);

    /// <summary>
    /// Clears the session. Does <b>not</b> release <see cref="_reviewApply"/> —
    /// an in-flight Reject/Undo task’s <c>finally</c> owns that.
    /// </summary>
    private void EndReviewCore(bool announce)
    {
        var rejected = _review?.RejectedCount ?? 0;
        var hadSession = _review is not null;
        _review = null;
        _reviewItems = [];
        IsReviewMode = false;
        BumpReview();
        if (announce && hadSession)
        {
            Notify($"Review ended ({rejected} rejected)");
        }
    }

    [RelayCommand]
    private Task ReviewKeepAsync() => ApplyReviewDecisionAsync(ReviewDecision.Keep);

    [RelayCommand]
    private Task ReviewRejectAsync() => ApplyReviewDecisionAsync(ReviewDecision.Reject);

    [RelayCommand]
    private Task ReviewSkipAsync() => ApplyReviewDecisionAsync(ReviewDecision.Skip);

    [RelayCommand]
    private void ReviewSkipped()
    {
        if (_review is null || !_review.CanReviewSkipped || _reviewApply.IsBusy)
        {
            return;
        }

        if (_reviewRejectQueue.HasUnfinished)
        {
            _ = ReviewSkippedAfterDrainAsync();
            return;
        }

        StartSkippedPassCore();
    }

    private async Task ReviewSkippedAfterDrainAsync()
    {
        await _reviewRejectQueue.DrainAsync();
        await UiDispatch.RunAsync(() =>
        {
            if (_review is null || !_review.CanReviewSkipped || _reviewApply.IsBusy)
            {
                return;
            }

            StartSkippedPassCore();
        });
    }

    private void StartSkippedPassCore()
    {
        if (_review is null)
        {
            return;
        }

        var next = _review.StartSkippedPass();
        if (next is null)
        {
            return;
        }

        var byId = _reviewItems.ToDictionary(i => i.Id, StringComparer.Ordinal);
        _reviewItems = next.Queue
            .Where(byId.ContainsKey)
            .Select(id => byId[id])
            .ToList();
        if (_reviewItems.Count == 0)
        {
            EndReviewCore(announce: false);
            return;
        }

        _review = next;
        OverlayGallery = new GalleryViewModel(_reviewItems, 0, _catalog);
        IsGalleryOverlayOpen = true;
        HydrateAfterLibraryOpen(_reviewItems[0]);
        BumpReview();
    }

    [RelayCommand]
    private Task ReviewUndoAsync() =>
        ErrorReporter.RunAsync("Undo review", Notify, async () =>
        {
            var session = _review;
            if (session is null || !_reviewApply.TryBeginBusy())
            {
                return;
            }

            try
            {
                BumpReview();
                var projectId = AppServices.CurrentProject.Id;
                if (session.TryPeekUndo(out var pending) && pending.Decision == ReviewDecision.Reject)
                {
                    var prep = await _reviewRejectQueue.PrepareUndoAsync(pending.AssetId);
                    await UiDispatch.RunAsync(() => { });
                    if (!ReferenceEquals(_review, session))
                    {
                        return;
                    }

                    if (prep.Kind is ReviewRejectQueue.UndoPrepKind.CancelledQueued
                        or ReviewRejectQueue.UndoPrepKind.FailedNoDisk)
                    {
                        if (prep.Kind == ReviewRejectQueue.UndoPrepKind.FailedNoDisk
                            && !string.IsNullOrWhiteSpace(prep.MoveBatchId))
                        {
                            await UiDispatch.RunAsync(() =>
                                session.TryAssignRejectBatch(pending.AssetId, prep.MoveBatchId));
                        }
                        else
                        {
                            await UiDispatch.RunAsync(() =>
                            {
                                if (!session.TryPeekUndo(out var still)
                                    || still.Decision != ReviewDecision.Reject
                                    || !string.Equals(still.AssetId, pending.AssetId, StringComparison.Ordinal))
                                {
                                    BumpReview();
                                    return;
                                }

                                if (!session.TryCommitUndo())
                                {
                                    Notify("Couldn't roll back the review step.", Microsoft.UI.Xaml.Controls.InfoBarSeverity.Warning);
                                    return;
                                }

                                BumpReview();
                                SyncReviewGallery(preferId: pending.AssetId);
                            });
                            return;
                        }
                    }
                    else if (prep.Kind == ReviewRejectQueue.UndoPrepKind.ReadyToUndoDisk)
                    {
                        await UiDispatch.RunAsync(() =>
                            session.TryAssignRejectBatch(pending.AssetId, prep.MoveBatchId));
                    }
                    else if (prep.Kind == ReviewRejectQueue.UndoPrepKind.NotFound
                        && string.IsNullOrWhiteSpace(pending.MoveBatchId))
                    {
                        await UiDispatch.RunAsync(() =>
                        {
                            if (!session.TryCommitUndo())
                            {
                                Notify("Couldn't roll back the review step.", Microsoft.UI.Xaml.Controls.InfoBarSeverity.Warning);
                                return;
                            }

                            BumpReview();
                            SyncReviewGallery(preferId: pending.AssetId);
                        });
                        return;
                    }
                }

                if (!session.TryPeekUndo(out var entry))
                {
                    return;
                }

                string? undoMessage = null;
                var diskOk = true;
                if (entry.Decision == ReviewDecision.Reject)
                {
                    if (string.IsNullOrWhiteSpace(entry.MoveBatchId))
                    {
                        diskOk = false;
                        undoMessage = "Can't undo this reject — missing move journal.";
                    }
                    else
                    {
                        var result = await _fileOps.UndoBatchAsync(projectId, entry.MoveBatchId);
                        diskOk = result.Ok;
                        undoMessage = result.Message;
                        if (result.Ok && result.Moves.Count > 0)
                        {
                            await ApplyMovesToUiAsync(result.Moves, destinationDir: null);
                            await UiDispatch.RunAsync(() => OverlayGallery?.ApplyPathMoves(result.Moves));
                        }

                        await RefreshUndoStateAsync();
                    }
                }

                await UiDispatch.RunAsync(() =>
                {
                    if (!ReferenceEquals(_review, session))
                    {
                        return;
                    }

                    if (!diskOk)
                    {
                        if (!string.IsNullOrWhiteSpace(undoMessage))
                        {
                            Notify(undoMessage, Microsoft.UI.Xaml.Controls.InfoBarSeverity.Warning);
                        }

                        return;
                    }

                    if (!session.TryCommitUndo())
                    {
                        Notify("Couldn't roll back the review step.", Microsoft.UI.Xaml.Controls.InfoBarSeverity.Warning);
                        return;
                    }

                    BumpReview();
                    SyncReviewGallery(preferId: entry.AssetId);
                });
            }
            finally
            {
                await UiDispatch.RunAsync(() =>
                {
                    _reviewApply.End();
                    BumpReview();
                });
            }
        });

    /// <summary>
    /// Overlay hotkeys Z / X / C and Ctrl+Z while Review is active.
    /// Ignores text focus and key auto-repeat for decision keys.
    /// Swallows Ctrl+Z while busy so Review undo cannot get stuck behind a
    /// fall-through global Undo.
    /// </summary>
    public bool TryHandleReviewShortcut(
        bool controlDown,
        int keyCode,
        bool focusIsTextInput = false,
        bool isRepeat = false)
    {
        if (!IsReviewMode || focusIsTextInput)
        {
            return false;
        }

        if (ReviewHotkeys.IsUndoChord(controlDown, keyCode))
        {
            if (_reviewApply.IsBusy)
            {
                return true;
            }

            if (!CanReviewUndo)
            {
                // Let the page Ctrl+Z undo the global file-op journal instead.
                return false;
            }

            if (ReviewUndoCommand.CanExecute(null))
            {
                ReviewUndoCommand.Execute(null);
            }

            return true;
        }

        if (isRepeat && ReviewHotkeys.IsDecisionKey(keyCode, controlDown))
        {
            return true;
        }

        var action = ReviewHotkeys.FromKey(keyCode, controlDown);
        if (!ReviewSession.TryToDecision(action, out var decision))
        {
            return false;
        }

        _ = ApplyReviewDecisionAsync(decision);
        return true;
    }

    public void CommitReviewSwipe(TouchGestures.SwipeAction action)
    {
        if (!CanReviewDecide || !ReviewSession.TryToDecision(action, out var decision))
        {
            return;
        }

        _ = ApplyReviewDecisionAsync(decision);
    }

    private Task ApplyReviewDecisionAsync(ReviewDecision decision) =>
        ErrorReporter.RunAsync("Review", Notify, () => ApplyReviewDecisionCoreAsync(decision));

    private async Task ApplyReviewDecisionCoreAsync(ReviewDecision decision)
    {
        var session = _review;
        if (session is null
            || !_reviewApply.TryBegin(session.CurrentId, out var assetId))
        {
            return;
        }

        try
        {
            BumpReview();
            var item = FindReviewItem(assetId);
            if (item is null)
            {
                return;
            }

            string? rejectDest = null;
            string? rejectParent = null;
            if (decision == ReviewDecision.Reject)
            {
                if (ReviewReject.IsAlreadyRejected(item.Path))
                {
                    Notify("Already in _rejected.");
                    return;
                }

                rejectDest = ReviewReject.DestinationDir(item.Path);
                rejectParent = ReviewReject.ParentDir(item.Path);
                if (rejectDest is null || rejectParent is null)
                {
                    Notify("Can't reject this file.");
                    return;
                }
            }

            if (!ReferenceEquals(_review, session)
                || !_reviewApply.StillOnCaptured(session.CurrentId))
            {
                return;
            }

            if (!session.TryDecide(decision, moveBatchId: null))
            {
                return;
            }

            if (decision == ReviewDecision.Reject)
            {
                _reviewRejectQueue.Enqueue(
                    assetId,
                    item.Path,
                    rejectDest!,
                    rejectParent!,
                    AppServices.CurrentProject.Id,
                    session);
            }

            BumpReview();
            if (session.IsComplete)
            {
                return;
            }

            SyncReviewGallery();
        }
        finally
        {
            _reviewApply.End();
            BumpReview();
        }
    }

    /// <summary>
    /// Disk/catalog side of a Review Reject. Runs on the serialized queue so
    /// overlay advance is not blocked. UI updates hop through <see cref="UiDispatch"/>
    /// even after Review has ended.
    /// </summary>
    private async Task<ReviewRejectQueue.MoveOutcome> ExecuteReviewRejectMoveAsync(ReviewRejectQueue.Job job)
    {
        var projectId = string.IsNullOrWhiteSpace(job.ProjectId)
            ? AppServices.CurrentProject.Id
            : job.ProjectId;
        var moved = await ReviewRejectMove.ExecuteAsync(
            _fileOps,
            _catalog,
            job.AssetId,
            job.DestDir,
            job.ParentDir,
            projectId);

        if (moved.Moves.Count > 0)
        {
            await ApplyMovesToUiAsync(moved.Moves, moved.DestinationDir);
            await UiDispatch.RunAsync(() => OverlayGallery?.ApplyPathMoves(moved.Moves));
        }
        else if (moved.CreatedFolder)
        {
            await UiDispatch.RunAsync(() => RebuildFolderTreeAsync());
        }

        await RefreshUndoStateAsync();

        await UiDispatch.RunAsync(() =>
        {
            if (moved.Ok)
            {
                job.Session?.TryAssignRejectBatch(job.AssetId, moved.BatchId);
            }
            else
            {
                ReconcileFailedReviewReject(job);
            }

            if (!string.IsNullOrWhiteSpace(moved.Message))
            {
                StatusText = moved.Message;
            }

            if (!moved.Ok)
            {
                Notify(
                    string.IsNullOrWhiteSpace(moved.Message) ? "Couldn't reject this file." : moved.Message,
                    Microsoft.UI.Xaml.Controls.InfoBarSeverity.Warning);
            }

            BumpReview();
        });

        return new ReviewRejectQueue.MoveOutcome(moved.Ok, moved.BatchId, moved.Message);
    }

    private void ReconcileFailedReviewReject(ReviewRejectQueue.Job job)
    {
        var session = job.Session;
        if (session is null || !session.TryDropFailedReject(job.AssetId))
        {
            return;
        }

        if (ReferenceEquals(_review, session) && IsReviewMode)
        {
            SyncReviewGallery();
        }
    }

    private AssetItem? FindReviewItem(string assetId) =>
        _reviewItems.FirstOrDefault(i => string.Equals(i.Id, assetId, StringComparison.Ordinal));

    private List<AssetItem> ReviewTargets()
    {
        // No selection → full ordered mosaic (collapsed sections still count).
        if (_selection.Count > 0)
        {
            return _selection
                .Where(a => !a.IsFolderHeader && !ReviewReject.IsAlreadyRejected(a.Path))
                .ToList();
        }

        IReadOnlyList<AssetItem> source = _mosaicOrder.Count > 0 ? _mosaicOrder : Assets;
        return MosaicDelete.OrderedNonHeaderTargets(source, a => a.IsFolderHeader)
            .Where(a => !ReviewReject.IsAlreadyRejected(a.Path))
            .ToList();
    }

    private void SyncReviewGallery(string? preferId = null)
    {
        if (_review is null || OverlayGallery is null)
        {
            return;
        }

        var id = preferId ?? _review.CurrentId;
        if (id is null)
        {
            return;
        }

        OverlayGallery.TryShowAsset(id);
        HydrateAfterLibraryOpen(OverlayGallery.Current);
    }

    /// <summary>Finish queued Review Reject disk moves (used on window close).</summary>
    public Task DrainPendingReviewRejectsAsync() => _reviewRejectQueue.DrainAsync();

    private void BumpReview()
    {
        OnPropertyChanged(nameof(ReviewProgressText));
        OnPropertyChanged(nameof(ReviewSkippedLabel));
        OnPropertyChanged(nameof(ShowReviewSkipped));
        OnPropertyChanged(nameof(ShowReviewChrome));
        OnPropertyChanged(nameof(ShowReviewDecideButtons));
        OnPropertyChanged(nameof(ShowReviewUndoButton));
        OnPropertyChanged(nameof(CanReviewDecide));
        OnPropertyChanged(nameof(CanReviewUndo));
        OnPropertyChanged(nameof(ReviewEndTitle));
        OnPropertyChanged(nameof(ReviewEndStats));
        OnPropertyChanged(nameof(ReviewDeleteRejectedLabel));
        OnPropertyChanged(nameof(ShowReviewDeleteRejected));
        OnPropertyChanged(nameof(ShowReviewEndCard));
    }

    partial void OnIsGalleryOverlayOpenChanged(bool value)
    {
        if (!value && IsReviewMode)
        {
            EndReviewCore(announce: true);
        }

        OnPropertyChanged(nameof(ShowReviewChrome));
    }
}
