namespace Palace.Helpers;

/// <summary>
/// Settled StillRevision apply order for gallery chrome (Wimbly R11–R13).
/// <c>StillChromeSettled</c> becomes true in <c>finally</c> <b>before</b>
/// <c>StillRevision++</c> so StillRevision handlers (and Restart after Bind)
/// always see settled chrome.
/// </summary>
public static class GalleryStillSettledApply
{
    /// <summary>
    /// <paramref name="setStillChromeSettled"/>(false) → apply chrome →
    /// settled true (always, via finally) → <paramref name="bumpStillRevision"/>.
    /// Mid-apply exceptions cannot leave settled false forever (skips revision).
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
