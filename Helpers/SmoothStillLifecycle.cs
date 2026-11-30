namespace Palace.Helpers;

/// <summary>
/// WinUI-free lifecycle for <c>SmoothStillSurface</c>: Bind / Bind(null) /
/// Loaded / Unloaded. Gallery Bind can run before Loaded; Unloaded tears the
/// session down but keeps the gallery binding — Loaded must re-arm.
/// </summary>
public readonly record struct SmoothStillLifecycleState(
    bool GalleryBound,
    bool PanelLoaded,
    bool SessionLive);

public enum SmoothStillLifecycleEffect
{
    None = 0,
    StartSession = 1,
    TearDownSession = 2,
}

/// <summary>Pure transitions — <c>SmoothStillSurface</c> applies the effects.</summary>
public static class SmoothStillLifecycle
{
    public static SmoothStillLifecycleState Idle { get; } = new(false, false, false);

    /// <summary>
    /// Gallery bind when Smooth should host. If the panel is not loaded yet,
    /// clear any stale SessionLive and wait for Loaded (do not leave a
    /// "live" flag that skips restart).
    /// </summary>
    public static (SmoothStillLifecycleState Next, SmoothStillLifecycleEffect Effect) Bind(
        SmoothStillLifecycleState state)
    {
        if (!state.PanelLoaded)
        {
            var pending = state with { GalleryBound = true, SessionLive = false };
            var tear = state.SessionLive
                ? SmoothStillLifecycleEffect.TearDownSession
                : SmoothStillLifecycleEffect.None;
            return (pending, tear);
        }

        if (state.GalleryBound && state.SessionLive)
        {
            return (state with { GalleryBound = true }, SmoothStillLifecycleEffect.None);
        }

        return (
            state with { GalleryBound = true, SessionLive = true },
            SmoothStillLifecycleEffect.StartSession);
    }

    /// <summary>Clear gallery binding and tear down any live session.</summary>
    public static (SmoothStillLifecycleState Next, SmoothStillLifecycleEffect Effect) BindClear(
        SmoothStillLifecycleState state)
    {
        var next = state with { GalleryBound = false, SessionLive = false };
        var effect = state.SessionLive || state.GalleryBound
            ? SmoothStillLifecycleEffect.TearDownSession
            : SmoothStillLifecycleEffect.None;
        return (next, effect);
    }

    /// <summary>Panel Loaded — start when gallery is bound and session is dead.</summary>
    public static (SmoothStillLifecycleState Next, SmoothStillLifecycleEffect Effect) Loaded(
        SmoothStillLifecycleState state)
    {
        var next = state with { PanelLoaded = true };
        if (state.GalleryBound && !state.SessionLive)
        {
            return (next with { SessionLive = true }, SmoothStillLifecycleEffect.StartSession);
        }

        return (next, SmoothStillLifecycleEffect.None);
    }

    /// <summary>Panel Unloaded — tear down session; keep GalleryBound.</summary>
    public static (SmoothStillLifecycleState Next, SmoothStillLifecycleEffect Effect) Unloaded(
        SmoothStillLifecycleState state)
    {
        var next = state with { PanelLoaded = false, SessionLive = false };
        var effect = state.SessionLive || state.PanelLoaded
            ? SmoothStillLifecycleEffect.TearDownSession
            : SmoothStillLifecycleEffect.None;
        return (next, effect);
    }
}
