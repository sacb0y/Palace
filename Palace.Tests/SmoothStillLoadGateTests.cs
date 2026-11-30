using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

/// <summary>Wimbly R9 — first-open double-load race (not watchdog truth-table).</summary>
public sealed class SmoothStillLoadGateTests
{
    private const string PathA = @"D:\sfw\glaze_10000x6400.png";
    private const string PathB = @"D:\sfw\other.png";

    [Fact]
    public void FirstOpen_RestartThenPropertyChanged_SameIdentity_DoesNotStartSecondLoad()
    {
        // RestartBoundSessionIfNeeded claims StillRevision+path, then ~2ms later
        // Gallery_PropertyChanged fires the same identity (6/10 R8 fail-seq).
        const int rev = 1;
        Assert.False(SmoothStillLoadGate.ShouldStartPropertyChangedLoad(
            sessionLive: true,
            stillRevision: rev,
            currentPath: PathA,
            loadClaimedRevision: rev,
            loadClaimedPath: PathA));
    }

    [Fact]
    public void Paging_NewRevisionOrPath_StartsLoad()
    {
        Assert.True(SmoothStillLoadGate.ShouldStartPropertyChangedLoad(
            sessionLive: true,
            stillRevision: 2,
            currentPath: PathB,
            loadClaimedRevision: 1,
            loadClaimedPath: PathA));
        Assert.True(SmoothStillLoadGate.ShouldStartPropertyChangedLoad(
            sessionLive: true,
            stillRevision: 2,
            currentPath: PathA,
            loadClaimedRevision: 1,
            loadClaimedPath: PathA));
    }

    [Fact]
    public void StaleEpoch_AfterSizeProbe_MustNotEnterWorkingDecode()
    {
        // Old race: Restart load epoch=4 still in size probe; PropertyChanged
        // load epoch=5 already in SmoothWorkingDecode; epoch=4 then called
        // DecodePathAsync and Cancel()'d the current job (canceled epoch=4
        // currentEpoch=4 when ordering inverted). Gate must reject stale.
        Assert.False(SmoothStillLoadGate.ShouldEnterWorkingDecode(
            loadEpoch: 4, bindEpoch: 5));
        Assert.True(SmoothStillLoadGate.ShouldEnterWorkingDecode(
            loadEpoch: 5, bindEpoch: 5));
    }

    [Fact]
    public void OldRace_WouldAllowStaleEnter_IsCaughtByGate()
    {
        // Documents the pre-R9 bug condition: if this were true, stale would
        // Cancel the in-flight Working decode for the current bind epoch.
        var staleWouldEnter = SmoothStillLoadGate.ShouldEnterWorkingDecode(4, 5);
        Assert.False(staleWouldEnter);
    }

    [Fact]
    public void CurrentEpochCancel_RetriesOnceThenStops()
    {
        Assert.True(SmoothStillLoadGate.ShouldRetryAfterCurrentCancel(0, maxReloads: 1));
        Assert.False(SmoothStillLoadGate.ShouldRetryAfterCurrentCancel(1, maxReloads: 1));
    }

    [Fact]
    public void SessionNotLive_PropertyChangedDoesNotStartLoad()
    {
        Assert.False(SmoothStillLoadGate.ShouldStartPropertyChangedLoad(
            sessionLive: false,
            stillRevision: 1,
            currentPath: PathA,
            loadClaimedRevision: int.MinValue,
            loadClaimedPath: null));
    }
}
