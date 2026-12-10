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
    public void PoolPrepStepper_FailThenSucceed_WithFakeClock()
    {
        // Fake clock: 1 tick = 1 ms.
        const long ticksPerMs = 1;
        var m = SmoothTilePoolPrepMachine.Reset;
        Assert.True(m.ShouldAttempt(nowQpc: 0, canPrep: true));

        m = m.AfterAttempt(ok: false, nowQpc: 0, ticksPerMs);
        Assert.False(m.PoolReady);
        Assert.Equal(1, m.FailCount);
        Assert.Equal(SmoothTilePoolPrepPolicy.BackoffMs(0), m.NextDueQpc);
        Assert.False(m.ShouldAttempt(nowQpc: m.NextDueQpc - 1, canPrep: true));
        Assert.True(m.ShouldAttempt(nowQpc: m.NextDueQpc, canPrep: true));

        m = m.AfterAttempt(ok: true, nowQpc: m.NextDueQpc, ticksPerMs);
        Assert.True(m.PoolReady);
        Assert.Equal(0, m.FailCount);
        Assert.False(m.IsExhausted);

        var arming = new SmoothStillLifecycleState(
            GalleryBound: true,
            PanelLoaded: true,
            SessionLive: true,
            ViewportPhase: SmoothStillViewportPhase.Arming);
        var armed = SmoothStillLifecycle.MarkArmed(arming);
        Assert.True(armed.IsArmed);
    }

    [Fact]
    public void PoolPrepStepper_FiveFails_ExhaustsThenMarkFailed()
    {
        const long ticksPerMs = 1;
        var m = SmoothTilePoolPrepMachine.Reset;
        long now = 0;
        for (var i = 0; i < SmoothTilePoolPrepPolicy.MaxAttempts; i++)
        {
            Assert.True(m.ShouldAttempt(now, canPrep: true), $"attempt {i + 1}");
            m = m.AfterAttempt(ok: false, nowQpc: now, ticksPerMs);
            if (!m.IsExhausted)
            {
                now = m.NextDueQpc;
            }
        }

        Assert.True(m.IsExhausted);
        Assert.False(m.ShouldAttempt(nowQpc: now + 60_000, canPrep: true));
        Assert.Equal(SmoothTilePoolPrepPolicy.FailedMessage,
            SmoothTilePoolPrepPolicy.AfterFailedAttempt(m.FailCount).FailedStatus);

        var arming = new SmoothStillLifecycleState(
            GalleryBound: true,
            PanelLoaded: true,
            SessionLive: true,
            ViewportPhase: SmoothStillViewportPhase.Arming);
        var failed = SmoothStillLifecycle.MarkFailed(arming);
        Assert.True(failed.IsFailed);
        Assert.True(failed.ShowsArmPreview);
        Assert.False(failed.IsArmed);
        Assert.False(failed.IsArming);
    }

    [Fact]
    public void ArmingWatchdog_ReloadOnceThenFail()
    {
        Assert.True(SmoothArmingWatchdog.ShouldReload(
            isArming: true,
            decodeInFlight: false,
            hasWorking: false,
            stallElapsedMs: SmoothArmingWatchdog.StallMs,
            reloadCount: 0));
        Assert.False(SmoothArmingWatchdog.ShouldFail(
            isArming: true,
            decodeInFlight: false,
            hasWorking: false,
            stallElapsedMs: SmoothArmingWatchdog.StallMs,
            reloadCount: 0));
        Assert.True(SmoothArmingWatchdog.ShouldFail(
            isArming: true,
            decodeInFlight: false,
            hasWorking: false,
            stallElapsedMs: SmoothArmingWatchdog.StallMs,
            reloadCount: SmoothArmingWatchdog.MaxReloads));
        Assert.False(SmoothArmingWatchdog.ShouldReload(
            isArming: true,
            decodeInFlight: true,
            hasWorking: false,
            stallElapsedMs: 60_000,
            reloadCount: 0));
        Assert.False(SmoothArmingWatchdog.ShouldFail(
            isArming: true,
            decodeInFlight: false,
            hasWorking: true,
            stallElapsedMs: 60_000,
            reloadCount: 1));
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
