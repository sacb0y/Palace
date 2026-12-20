namespace Palace.Helpers;

/// <summary>
/// One Review-mode pass over a queue of asset ids. Keep / Reject / Skip are
/// decisions; Skip leaves the file on disk and is undoable. Reject stores the
/// move <c>BatchId</c> so Undo can reverse that batch (only when it is still
/// newest). End of queue offers "Review n skipped". WinUI-free for Palace.Tests.
/// </summary>
public enum ReviewDecision
{
    Keep = 1,
    Reject = 2,
    Skip = 3
}

public readonly record struct ReviewHistoryEntry(
    ReviewDecision Decision,
    string AssetId,
    string? MoveBatchId);

public sealed class ReviewSession
{
    private readonly object _gate = new();
    private readonly List<string> _queue;
    private readonly List<ReviewHistoryEntry> _history = [];
    private readonly List<string> _skipped = [];
    private int _index;

    public ReviewSession(IEnumerable<string> assetIds)
    {
        _queue = assetIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        _index = 0;
    }

    public IReadOnlyList<string> Queue => _queue;

    public IReadOnlyList<string> Skipped
    {
        get
        {
            lock (_gate)
            {
                return _skipped.ToList();
            }
        }
    }

    public int Count => _queue.Count;

    public int Index
    {
        get
        {
            lock (_gate)
            {
                return _index;
            }
        }
    }

    public int DecidedCount
    {
        get
        {
            lock (_gate)
            {
                return _history.Count;
            }
        }
    }

    public int RejectedCount
    {
        get
        {
            lock (_gate)
            {
                return RejectedCountUnlocked();
            }
        }
    }

    /// <summary>
    /// Drop a Reject whose disk move failed so end-card counts match files
    /// that actually landed in <c>_rejected</c>. If that reject is still the
    /// latest decision, rewind the queue so the user can retry.
    /// </summary>
    public bool TryDropFailedReject(string assetId)
    {
        if (string.IsNullOrWhiteSpace(assetId))
        {
            return false;
        }

        lock (_gate)
        {
            var at = -1;
            for (var i = _history.Count - 1; i >= 0; i--)
            {
                var entry = _history[i];
                if (entry.Decision == ReviewDecision.Reject
                    && string.Equals(entry.AssetId, assetId, StringComparison.Ordinal))
                {
                    at = i;
                    break;
                }
            }

            if (at < 0)
            {
                return false;
            }

            var wasLast = at == _history.Count - 1;
            _history.RemoveAt(at);
            if (wasLast)
            {
                _index = Math.Max(0, _index - 1);
            }

            return true;
        }
    }

    public int KeepCount
    {
        get
        {
            lock (_gate)
            {
                return _history.Count(e => e.Decision == ReviewDecision.Keep);
            }
        }
    }

    public int SkipCount
    {
        get
        {
            lock (_gate)
            {
                return _skipped.Count;
            }
        }
    }

    public bool IsActive => Count > 0 && !IsComplete;

    public bool IsComplete
    {
        get
        {
            lock (_gate)
            {
                return IsCompleteUnlocked();
            }
        }
    }

    /// <summary>End-of-queue title, e.g. <c>All 48 reviewed</c>.</summary>
    public string EndTitle
    {
        get
        {
            lock (_gate)
            {
                return IsCompleteUnlocked() && Count > 0 ? $"All {_history.Count} reviewed" : "";
            }
        }
    }

    /// <summary>End-of-queue stats: <c>31 kept · 6 rejected · 11 skipped</c>.</summary>
    public string EndStats
    {
        get
        {
            lock (_gate)
            {
                return IsCompleteUnlocked()
                    ? $"{_history.Count(e => e.Decision == ReviewDecision.Keep)} kept · {RejectedCountUnlocked()} rejected · {_skipped.Count} skipped"
                    : "";
            }
        }
    }

    public string DeleteRejectedLabel
    {
        get
        {
            lock (_gate)
            {
                var rejected = RejectedCountUnlocked();
                return IsCompleteUnlocked() && rejected > 0 ? $"Delete rejected ({rejected})…" : "";
            }
        }
    }

    public bool CanDeleteRejected
    {
        get
        {
            lock (_gate)
            {
                return IsCompleteUnlocked() && RejectedCountUnlocked() > 0;
            }
        }
    }

    public string? CurrentId
    {
        get
        {
            lock (_gate)
            {
                return CurrentIdUnlocked();
            }
        }
    }

    /// <summary>
    /// Progress line. Counts skips and, when done, reviewed total:
    /// <c>3 of 20 · 2 skipped</c>, or <c>Done · 5 reviewed · 2 skipped</c>.
    /// </summary>
    public string ProgressText
    {
        get
        {
            lock (_gate)
            {
                if (Count == 0)
                {
                    return "No items to review";
                }

                if (IsCompleteUnlocked())
                {
                    return _skipped.Count == 0
                        ? $"Done · {_history.Count} reviewed"
                        : $"Done · {_history.Count} reviewed · {_skipped.Count} skipped";
                }

                var position = _index + 1;
                return _skipped.Count == 0
                    ? $"{position} of {Count}"
                    : $"{position} of {Count} · {_skipped.Count} skipped";
            }
        }
    }

    /// <summary>End-of-queue CTA label. Empty when there are no skips to re-review.</summary>
    public string ReviewSkippedLabel
    {
        get
        {
            lock (_gate)
            {
                return IsCompleteUnlocked() && _skipped.Count > 0 ? $"Review {_skipped.Count} skipped" : "";
            }
        }
    }

    public bool CanReviewSkipped
    {
        get
        {
            lock (_gate)
            {
                return IsCompleteUnlocked() && _skipped.Count > 0;
            }
        }
    }

    public bool CanUndo
    {
        get
        {
            lock (_gate)
            {
                return _history.Count > 0;
            }
        }
    }

    public bool CanDecide
    {
        get
        {
            lock (_gate)
            {
                return Count > 0 && !IsCompleteUnlocked() && CurrentIdUnlocked() is not null;
            }
        }
    }

    /// <summary>
    /// Record a decision and advance. For Reject, pass the move journal
    /// <paramref name="moveBatchId"/> so Undo can reverse that batch by id.
    /// </summary>
    public bool TryDecide(ReviewDecision decision, string? moveBatchId = null)
    {
        lock (_gate)
        {
            if (Count == 0 || IsCompleteUnlocked() || CurrentIdUnlocked() is not { } id)
            {
                return false;
            }

            _history.Add(new ReviewHistoryEntry(
                decision,
                id,
                decision == ReviewDecision.Reject ? moveBatchId : null));
            if (decision == ReviewDecision.Skip)
            {
                _skipped.Add(id);
            }

            _index++;
            return true;
        }
    }

    /// <summary>
    /// Peek the last decision without rolling the session back. Host undoes
    /// Reject on disk first, then <see cref="TryCommitUndo"/>.
    /// </summary>
    public bool TryPeekUndo(out ReviewHistoryEntry entry)
    {
        lock (_gate)
        {
            entry = default;
            if (_history.Count == 0)
            {
                return false;
            }

            entry = _history[^1];
            return true;
        }
    }

    /// <summary>
    /// Roll back the last decision after a successful disk undo (or Keep/Skip).
    /// Call only after Reject's batch undo succeeded — never on disk failure.
    /// </summary>
    public bool TryCommitUndo()
    {
        lock (_gate)
        {
            if (_history.Count == 0)
            {
                return false;
            }

            var entry = _history[^1];
            _history.RemoveAt(_history.Count - 1);
            _index = Math.Max(0, _index - 1);
            if (entry.Decision == ReviewDecision.Skip)
            {
                var skipAt = _skipped.LastIndexOf(entry.AssetId);
                if (skipAt >= 0)
                {
                    _skipped.RemoveAt(skipAt);
                }
            }

            return true;
        }
    }

    /// <summary>
    /// Start a new session over the skipped ids only. Empty when nothing was skipped.
    /// </summary>
    public ReviewSession? StartSkippedPass()
    {
        lock (_gate)
        {
            if (_skipped.Count == 0)
            {
                return null;
            }

            return new ReviewSession(_skipped.ToList());
        }
    }

    /// <summary>
    /// Record the move journal id on the matching Reject after the background
    /// move finishes. No-op when that reject is no longer in history.
    /// </summary>
    public bool TryAssignRejectBatch(string assetId, string? moveBatchId)
    {
        if (string.IsNullOrWhiteSpace(assetId))
        {
            return false;
        }

        lock (_gate)
        {
            for (var i = _history.Count - 1; i >= 0; i--)
            {
                var entry = _history[i];
                if (entry.Decision != ReviewDecision.Reject
                    || !string.Equals(entry.AssetId, assetId, StringComparison.Ordinal))
                {
                    continue;
                }

                _history[i] = entry with { MoveBatchId = moveBatchId };
                return true;
            }
        }

        return false;
    }

    private bool IsCompleteUnlocked() => Count == 0 || _index >= Count;

    private string? CurrentIdUnlocked() =>
        IsCompleteUnlocked() || Count == 0 ? null : _queue[_index];

    private int RejectedCountUnlocked() =>
        _history.Count(e => e.Decision == ReviewDecision.Reject);

    public static bool TryToDecision(TouchGestures.SwipeAction action, out ReviewDecision decision)
    {
        switch (action)
        {
            case TouchGestures.SwipeAction.Keep:
                decision = ReviewDecision.Keep;
                return true;
            case TouchGestures.SwipeAction.Reject:
                decision = ReviewDecision.Reject;
                return true;
            case TouchGestures.SwipeAction.Skip:
                decision = ReviewDecision.Skip;
                return true;
            default:
                decision = default;
                return false;
        }
    }
}
