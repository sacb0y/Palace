using Palace.Models;

namespace Palace.Helpers;

/// <summary>
/// Settled still chrome snapshot at the <c>StillRevision</c> signal.
/// <c>LoadCurrentAsync</c> bumps revision only after Surface / IsImage / path /
/// CanScrubGif / Scaling are set (Wimbly R11 — legacy Bind must not see None).
/// </summary>
public readonly record struct GalleryStillSettledSnapshot(
    GallerySurface Surface,
    bool IsImage,
    string? CurrentPath,
    bool CanScrubGif,
    ImageScaling Scaling);

/// <summary>Pure checks for the settled StillRevision consumer contract.</summary>
public static class GalleryStillSettledSignal
{
    /// <summary>
    /// True when a still consumer (legacy or Smooth) may Bind/Refresh from the
    /// revision signal — Surface/IsImage/path are coherent for a still.
    /// </summary>
    public static bool IsSettledStill(GalleryStillSettledSnapshot s) =>
        s.Surface == GallerySurface.Still
        && s.IsImage
        && !string.IsNullOrEmpty(s.CurrentPath);

    /// <summary>
    /// Smooth Restart may begin Working only when chrome is already settled
    /// (Unloaded→Loaded revive). Mid-<c>LoadCurrentAsync</c> Surface Bind must
    /// wait for the end-of-block StillRevision.
    /// </summary>
    public static bool MayRestartBeginLoad(bool stillChromeSettled) =>
        stillChromeSettled;
}
