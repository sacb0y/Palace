namespace Palace.Helpers;

/// <summary>
/// Viewport reveal phase while a Smooth session is live. Exposed for a future
/// loading indicator over the arm preview — no indicator UI until Gooey.
/// </summary>
public enum SmoothStillViewportPhase
{
    /// <summary>No live session (idle / torn down).</summary>
    Idle = 0,

    /// <summary>Session live; GPU not revealed — low-res preview may show.</summary>
    Arming = 1,

    /// <summary>V2 viewport armed and revealed (present-before-show done).</summary>
    Armed = 2,

    /// <summary>
    /// Tile-pool prep exhausted; preview stays, Smooth not revealed.
    /// Quiet Failed for a future Retry — no indicator UI yet.
    /// </summary>
    Failed = 3,
}

/// <summary>
/// WinUI-free lifecycle for <c>SmoothStillSurface</c>: Bind / Bind(null) /
/// Loaded / Unloaded / arming→armed / Failed. Gallery Bind can run before
/// Loaded; Unloaded tears the session down but keeps the gallery binding —
/// Loaded must re-arm. <see cref="IsArming"/> / <see cref="IsArmed"/> /
/// <see cref="IsFailed"/> drive preview and a future loading chrome.
/// </summary>
public readonly record struct SmoothStillLifecycleState(
    bool GalleryBound,
    bool PanelLoaded,
    bool SessionLive,
    SmoothStillViewportPhase ViewportPhase = SmoothStillViewportPhase.Idle)
{
    /// <summary>Session live and still waiting to reveal Smooth (preview OK).</summary>
    public bool IsArming =>
        SessionLive && ViewportPhase == SmoothStillViewportPhase.Arming;

    /// <summary>Smooth viewport revealed over the stage.</summary>
    public bool IsArmed =>
        SessionLive && ViewportPhase == SmoothStillViewportPhase.Armed;

    /// <summary>Pool prep gave up; preview may remain.</summary>
    public bool IsFailed =>
        SessionLive && ViewportPhase == SmoothStillViewportPhase.Failed;

    /// <summary>Show low-res preview under the swap-chain (Arming or Failed).</summary>
    public bool ShowsArmPreview =>
        SessionLive
        && ViewportPhase is SmoothStillViewportPhase.Arming
            or SmoothStillViewportPhase.Failed;
}

public enum SmoothStillLifecycleEffect
{
    None = 0,
    StartSession = 1,
    TearDownSession = 2,
}

/// <summary>Pure transitions — <c>SmoothStillSurface</c> applies the effects.</summary>
public static class SmoothStillLifecycle
{
    public static SmoothStillLifecycleState Idle { get; } = new(
        false, false, false, SmoothStillViewportPhase.Idle);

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
            var pending = state with
            {
                GalleryBound = true,
                SessionLive = false,
                ViewportPhase = SmoothStillViewportPhase.Idle,
            };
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
            state with
            {
                GalleryBound = true,
                SessionLive = true,
                ViewportPhase = SmoothStillViewportPhase.Arming,
            },
            SmoothStillLifecycleEffect.StartSession);
    }

    /// <summary>Clear gallery binding and tear down any live session.</summary>
    public static (SmoothStillLifecycleState Next, SmoothStillLifecycleEffect Effect) BindClear(
        SmoothStillLifecycleState state)
    {
        var next = state with
        {
            GalleryBound = false,
            SessionLive = false,
            ViewportPhase = SmoothStillViewportPhase.Idle,
        };
        var effect = state.SessionLive || state.GalleryBound
            ? SmoothStillLifecycleEffect.TearDownSession
            : SmoothStillLifecycleEffect.None;
        return (next, effect);
    }

    /// <summary>
    /// Stop hosting (GIF / Smooth off) but keep gallery bound for later Bind.
    /// </summary>
    public static (SmoothStillLifecycleState Next, SmoothStillLifecycleEffect Effect) Suspend(
        SmoothStillLifecycleState state)
    {
        var next = state with
        {
            SessionLive = false,
            ViewportPhase = SmoothStillViewportPhase.Idle,
        };
        var effect = state.SessionLive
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
            return (
                next with
                {
                    SessionLive = true,
                    ViewportPhase = SmoothStillViewportPhase.Arming,
                },
                SmoothStillLifecycleEffect.StartSession);
        }

        return (next, SmoothStillLifecycleEffect.None);
    }

    /// <summary>Panel Unloaded — tear down session; keep GalleryBound.</summary>
    public static (SmoothStillLifecycleState Next, SmoothStillLifecycleEffect Effect) Unloaded(
        SmoothStillLifecycleState state)
    {
        var next = state with
        {
            PanelLoaded = false,
            SessionLive = false,
            ViewportPhase = SmoothStillViewportPhase.Idle,
        };
        var effect = state.SessionLive || state.PanelLoaded
            ? SmoothStillLifecycleEffect.TearDownSession
            : SmoothStillLifecycleEffect.None;
        return (next, effect);
    }

    /// <summary>
    /// Paging / Unarm / pool retry reset — session stays live; Arming so
    /// preview can show until present-before-show or Failed.
    /// </summary>
    public static SmoothStillLifecycleState BeginArming(SmoothStillLifecycleState state)
    {
        if (!state.SessionLive)
        {
            return state with { ViewportPhase = SmoothStillViewportPhase.Idle };
        }

        return state with { ViewportPhase = SmoothStillViewportPhase.Arming };
    }

    /// <summary>
    /// After present-before-show Tick — Smooth owns the stage; hide arm preview.
    /// </summary>
    public static SmoothStillLifecycleState MarkArmed(SmoothStillLifecycleState state)
    {
        if (!state.SessionLive)
        {
            return state with { ViewportPhase = SmoothStillViewportPhase.Idle };
        }

        return state with { ViewportPhase = SmoothStillViewportPhase.Armed };
    }

    /// <summary>Tile-pool prep exhausted after retries — keep preview.</summary>
    public static SmoothStillLifecycleState MarkFailed(SmoothStillLifecycleState state)
    {
        if (!state.SessionLive)
        {
            return state with { ViewportPhase = SmoothStillViewportPhase.Idle };
        }

        return state with { ViewportPhase = SmoothStillViewportPhase.Failed };
    }
}
