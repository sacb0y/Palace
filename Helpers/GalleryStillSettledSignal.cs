namespace Palace.Helpers;

/// <summary>
/// Settled StillRevision apply order for gallery chrome (Wimbly R11/R12).
/// <c>StillChromeSettled</c> becomes true in <c>finally</c> <b>before</b>
/// <c>StillRevision++</c> so StillRevision handlers (and Restart after Bind)
/// always see settled chrome.
/// </summary>
public static class GalleryStillSettledApply
{
    /// <summary>
    /// <paramref name="setStillChromeSettled"/>(false) → apply chrome →
    /// settled true (always, via finally) → <paramref name="bumpStillRevision"/>.
    /// Mid-apply exceptions cannot leave settled false forever.
    /// </summary>
    public static void Commit(
        Action<bool> setStillChromeSettled,
        Action applyChrome,
        Action bumpStillRevision)
    {
        ArgumentNullException.ThrowIfNull(setStillChromeSettled);
        ArgumentNullException.ThrowIfNull(applyChrome);
        ArgumentNullException.ThrowIfNull(bumpStillRevision);

        setStillChromeSettled(false);
        try
        {
            applyChrome();
        }
        finally
        {
            setStillChromeSettled(true);
        }

        bumpStillRevision();
    }
}

/// <summary>Pure Restart gate: begin Working only when chrome is settled.</summary>
public static class GalleryStillSettledSignal
{
    /// <summary>
    /// Smooth Restart may begin Working only when chrome is already settled
    /// (Unloaded→Loaded revive, or end-of-block StillRevision). Mid-apply
    /// Surface Bind must wait.
    /// </summary>
    public static bool MayRestartBeginLoad(bool stillChromeSettled) =>
        stillChromeSettled;
}
