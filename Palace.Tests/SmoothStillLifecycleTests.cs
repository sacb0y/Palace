using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

public sealed class SmoothStillLifecycleTests
{
    [Fact]
    public void BindBeforeLoaded_ThenLoaded_StartsArming()
    {
        // Persisted Smooth ON: Gallery Bind can run before Loaded.
        var (pending, bindEffect) = SmoothStillLifecycle.Bind(SmoothStillLifecycle.Idle);
        Assert.Equal(SmoothStillLifecycleEffect.None, bindEffect);
        Assert.True(pending.GalleryBound);
        Assert.False(pending.PanelLoaded);
        Assert.False(pending.SessionLive);
        Assert.False(pending.IsArming);
        Assert.False(pending.IsArmed);

        var (live, loadedEffect) = SmoothStillLifecycle.Loaded(pending);
        Assert.Equal(SmoothStillLifecycleEffect.StartSession, loadedEffect);
        Assert.True(live.GalleryBound);
        Assert.True(live.PanelLoaded);
        Assert.True(live.SessionLive);
        Assert.True(live.IsArming);
        Assert.False(live.IsArmed);
    }

    [Fact]
    public void PreviewArming_ThenMarkArmed_RevealsSmooth()
    {
        // Mid-arm preview → present-before-show → Armed (no indicator UI yet).
        var arming = new SmoothStillLifecycleState(
            GalleryBound: true,
            PanelLoaded: true,
            SessionLive: true,
            ViewportPhase: SmoothStillViewportPhase.Arming);
        Assert.True(arming.IsArming);
        Assert.False(arming.IsArmed);

        var armed = SmoothStillLifecycle.MarkArmed(arming);
        Assert.False(armed.IsArming);
        Assert.True(armed.IsArmed);
        Assert.Equal(SmoothStillViewportPhase.Armed, armed.ViewportPhase);
    }

    [Fact]
    public void BeginArming_AfterArmed_ReturnsToPreviewPhase()
    {
        var armed = new SmoothStillLifecycleState(
            GalleryBound: true,
            PanelLoaded: true,
            SessionLive: true,
            ViewportPhase: SmoothStillViewportPhase.Armed);
        var paging = SmoothStillLifecycle.BeginArming(armed);
        Assert.True(paging.IsArming);
        Assert.False(paging.IsArmed);
    }

    [Fact]
    public void UnloadedThenLoaded_RearmsIntoArming()
    {
        var live = new SmoothStillLifecycleState(
            GalleryBound: true,
            PanelLoaded: true,
            SessionLive: true,
            ViewportPhase: SmoothStillViewportPhase.Armed);

        var (torn, unloadEffect) = SmoothStillLifecycle.Unloaded(live);
        Assert.Equal(SmoothStillLifecycleEffect.TearDownSession, unloadEffect);
        Assert.True(torn.GalleryBound);
        Assert.False(torn.PanelLoaded);
        Assert.False(torn.SessionLive);
        Assert.False(torn.IsArming);
        Assert.False(torn.IsArmed);

        var (rearmed, loadedEffect) = SmoothStillLifecycle.Loaded(torn);
        Assert.Equal(SmoothStillLifecycleEffect.StartSession, loadedEffect);
        Assert.True(rearmed.SessionLive);
        Assert.True(rearmed.IsArming);
        Assert.False(rearmed.IsArmed);
    }

    [Fact]
    public void BindBeforeLoaded_WhileSessionLive_ClearsStaleLiveFlag()
    {
        // Stale SessionLive without PanelLoaded must not skip Loaded restart.
        var stale = new SmoothStillLifecycleState(
            GalleryBound: false,
            PanelLoaded: false,
            SessionLive: true,
            ViewportPhase: SmoothStillViewportPhase.Armed);

        var (pending, bindEffect) = SmoothStillLifecycle.Bind(stale);
        Assert.Equal(SmoothStillLifecycleEffect.TearDownSession, bindEffect);
        Assert.True(pending.GalleryBound);
        Assert.False(pending.SessionLive);
        Assert.False(pending.PanelLoaded);
        Assert.Equal(SmoothStillViewportPhase.Idle, pending.ViewportPhase);

        var (live, loadedEffect) = SmoothStillLifecycle.Loaded(pending);
        Assert.Equal(SmoothStillLifecycleEffect.StartSession, loadedEffect);
        Assert.True(live.IsArming);
    }

    [Fact]
    public void BindWhileLoadedAndLive_IsNoOp()
    {
        var live = new SmoothStillLifecycleState(
            GalleryBound: true,
            PanelLoaded: true,
            SessionLive: true,
            ViewportPhase: SmoothStillViewportPhase.Armed);
        var (next, effect) = SmoothStillLifecycle.Bind(live);
        Assert.Equal(SmoothStillLifecycleEffect.None, effect);
        Assert.True(next.SessionLive);
        Assert.True(next.IsArmed);
    }

    [Fact]
    public void BindClear_TearsDownAndClearsBinding()
    {
        var live = new SmoothStillLifecycleState(
            GalleryBound: true,
            PanelLoaded: true,
            SessionLive: true,
            ViewportPhase: SmoothStillViewportPhase.Arming);
        var (next, effect) = SmoothStillLifecycle.BindClear(live);
        Assert.Equal(SmoothStillLifecycleEffect.TearDownSession, effect);
        Assert.False(next.GalleryBound);
        Assert.False(next.SessionLive);
        Assert.True(next.PanelLoaded);
        Assert.False(next.IsArming);
        Assert.Equal(SmoothStillViewportPhase.Idle, next.ViewportPhase);
    }

    [Fact]
    public void MarkArmed_WithoutSession_StaysIdle()
    {
        var idle = SmoothStillLifecycle.MarkArmed(SmoothStillLifecycle.Idle);
        Assert.False(idle.IsArmed);
        Assert.Equal(SmoothStillViewportPhase.Idle, idle.ViewportPhase);
    }

    [Fact]
    public void PoolPrepFailOnce_ThenSucceed_Arms()
    {
        // Wimbly R7: transient TryPrepareV1TilePool fail → retry → MarkArmed.
        var arming = new SmoothStillLifecycleState(
            GalleryBound: true,
            PanelLoaded: true,
            SessionLive: true,
            ViewportPhase: SmoothStillViewportPhase.Arming);
        Assert.True(SmoothTilePoolPrepPolicy.ShouldRetry(1));
        var afterFail = SmoothTilePoolPrepPolicy.AfterFailedAttempt(1);
        Assert.True(afterFail.KeepRetrying);
        Assert.True(arming.IsArming);

        var armed = SmoothStillLifecycle.MarkArmed(arming);
        Assert.True(armed.IsArmed);
        Assert.False(armed.IsFailed);
    }

    [Fact]
    public void PoolPrepExhausted_MarkFailed_KeepsPreview()
    {
        var arming = new SmoothStillLifecycleState(
            GalleryBound: true,
            PanelLoaded: true,
            SessionLive: true,
            ViewportPhase: SmoothStillViewportPhase.Arming);
        Assert.False(SmoothTilePoolPrepPolicy.ShouldRetry(SmoothTilePoolPrepPolicy.MaxAttempts));
        var done = SmoothTilePoolPrepPolicy.AfterFailedAttempt(SmoothTilePoolPrepPolicy.MaxAttempts);
        Assert.False(done.KeepRetrying);
        Assert.Equal(SmoothTilePoolPrepPolicy.FailedMessage, done.FailedStatus);

        var failed = SmoothStillLifecycle.MarkFailed(arming);
        Assert.True(failed.IsFailed);
        Assert.True(failed.ShowsArmPreview);
        Assert.False(failed.IsArmed);
        Assert.False(failed.IsArming);
    }

    [Fact]
    public void Suspend_TearsDownButKeepsGalleryBound()
    {
        var live = new SmoothStillLifecycleState(
            GalleryBound: true,
            PanelLoaded: true,
            SessionLive: true,
            ViewportPhase: SmoothStillViewportPhase.Armed);
        var (next, effect) = SmoothStillLifecycle.Suspend(live);
        Assert.Equal(SmoothStillLifecycleEffect.TearDownSession, effect);
        Assert.True(next.GalleryBound);
        Assert.False(next.SessionLive);
        Assert.Equal(SmoothStillViewportPhase.Idle, next.ViewportPhase);
    }
}
