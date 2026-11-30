namespace Palace.Helpers;

/// <summary>
/// Pure policy for SmoothStillSurface session lifetime (WinUI-free tests).
/// Gallery Bind can run before Loaded, and Unloaded TearDownSession leaves
/// <c>_gallery</c> bound — Loaded must restart when the session is dead.
/// </summary>
public static class SmoothStillSessionPolicy
{
    /// <summary>
    /// After Loaded (or same-gallery Bind): restart presenter/decode when a
    /// gallery is still bound but Unloaded / TearDown cleared the live session.
    /// </summary>
    public static bool NeedsSessionRestart(bool galleryBound, bool sessionLive) =>
        galleryBound && !sessionLive;
}
