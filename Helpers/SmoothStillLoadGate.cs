namespace Palace.Helpers;

/// <summary>
/// Pure first-open / paging load gate for <c>SmoothStillSurface</c>.
/// Prevents RestartBoundSessionIfNeeded + Gallery_PropertyChanged from both
/// starting a Working decode on the same StillRevision+path (Wimbly R9).
/// </summary>
public static class SmoothStillLoadGate
{
    /// <summary>
    /// Whether a gallery PropertyChanged (StillRevision / CurrentPath / Surface)
    /// should begin a new load while the session is already live.
    /// Same identity as the Restart (or prior) claim → skip (duplicate first-open).
    /// </summary>
    public static bool ShouldStartPropertyChangedLoad(
        bool sessionLive,
        int stillRevision,
        string? currentPath,
        int loadClaimedRevision,
        string? loadClaimedPath)
    {
        if (!sessionLive)
        {
            return false;
        }

        if (stillRevision == loadClaimedRevision
            && PathsEqual(currentPath, loadClaimedPath))
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// After size probe / before touching <c>SmoothWorkingDecode</c>: stale
    /// epochs must bail so they never Cancel the current decode job.
    /// </summary>
    public static bool ShouldEnterWorkingDecode(int loadEpoch, int bindEpoch) =>
        loadEpoch == bindEpoch;

    /// <summary>
    /// Current-epoch cancel: retry once, then Failed (do not wait for watchdog).
    /// </summary>
    public static bool ShouldRetryAfterCurrentCancel(int reloadCountAlready, int maxReloads) =>
        reloadCountAlready < maxReloads;

    public static bool PathsEqual(string? a, string? b) =>
        string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
