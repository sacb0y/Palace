using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

public sealed class SmoothStillLifecycleTests
{
    [Fact]
    public void BindBeforeLoaded_ThenLoaded_ArmsSession()
    {
        // Persisted Smooth ON: Gallery Bind can run before Loaded.
        var (pending, bindEffect) = SmoothStillLifecycle.Bind(SmoothStillLifecycle.Idle);
        Assert.Equal(SmoothStillLifecycleEffect.None, bindEffect);
        Assert.True(pending.GalleryBound);
        Assert.False(pending.PanelLoaded);
        Assert.False(pending.SessionLive);

        var (live, loadedEffect) = SmoothStillLifecycle.Loaded(pending);
        Assert.Equal(SmoothStillLifecycleEffect.StartSession, loadedEffect);
        Assert.True(live.GalleryBound);
        Assert.True(live.PanelLoaded);
        Assert.True(live.SessionLive);
    }

    [Fact]
    public void UnloadedThenLoaded_RearmsSession()
    {
        var live = new SmoothStillLifecycleState(
            GalleryBound: true,
            PanelLoaded: true,
            SessionLive: true);

        var (torn, unloadEffect) = SmoothStillLifecycle.Unloaded(live);
        Assert.Equal(SmoothStillLifecycleEffect.TearDownSession, unloadEffect);
        Assert.True(torn.GalleryBound);
        Assert.False(torn.PanelLoaded);
        Assert.False(torn.SessionLive);

        var (rearmed, loadedEffect) = SmoothStillLifecycle.Loaded(torn);
        Assert.Equal(SmoothStillLifecycleEffect.StartSession, loadedEffect);
        Assert.True(rearmed.SessionLive);
        Assert.True(rearmed.PanelLoaded);
    }

    [Fact]
    public void BindBeforeLoaded_WhileSessionLive_ClearsStaleLiveFlag()
    {
        // Stale SessionLive without PanelLoaded must not skip Loaded restart.
        var stale = new SmoothStillLifecycleState(
            GalleryBound: false,
            PanelLoaded: false,
            SessionLive: true);

        var (pending, bindEffect) = SmoothStillLifecycle.Bind(stale);
        Assert.Equal(SmoothStillLifecycleEffect.TearDownSession, bindEffect);
        Assert.True(pending.GalleryBound);
        Assert.False(pending.SessionLive);
        Assert.False(pending.PanelLoaded);

        var (live, loadedEffect) = SmoothStillLifecycle.Loaded(pending);
        Assert.Equal(SmoothStillLifecycleEffect.StartSession, loadedEffect);
        Assert.True(live.SessionLive);
    }

    [Fact]
    public void BindWhileLoadedAndLive_IsNoOp()
    {
        var live = new SmoothStillLifecycleState(
            GalleryBound: true,
            PanelLoaded: true,
            SessionLive: true);
        var (next, effect) = SmoothStillLifecycle.Bind(live);
        Assert.Equal(SmoothStillLifecycleEffect.None, effect);
        Assert.True(next.SessionLive);
    }

    [Fact]
    public void BindClear_TearsDownAndClearsBinding()
    {
        var live = new SmoothStillLifecycleState(
            GalleryBound: true,
            PanelLoaded: true,
            SessionLive: true);
        var (next, effect) = SmoothStillLifecycle.BindClear(live);
        Assert.Equal(SmoothStillLifecycleEffect.TearDownSession, effect);
        Assert.False(next.GalleryBound);
        Assert.False(next.SessionLive);
        Assert.True(next.PanelLoaded);
    }
}
