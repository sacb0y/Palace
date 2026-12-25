namespace Palace.Helpers;

/// <summary>Details card footer line for model touchpad / touch hints (§2.5).</summary>
public static class MeshTouchpadCaption
{
    public const string TouchHint = "Touch: one finger orbit · two fingers pan · pinch zoom";

    public const string TouchNarrator = "One finger orbits, two fingers pan, pinch to zoom.";

    public static string ForDetails(bool isModel) => ForDetails(isModel, lastInputWasTouch: false);

    public static string ForDetails(bool isModel, bool lastInputWasTouch)
    {
        if (!isModel)
        {
            return "";
        }

        var style = MeshNavigationSettings.Style;
        var baseLine = style == TouchpadNavigationStyle.Classic
            ? "Touchpad: drag orbit · two fingers zoom · Shift + two fingers pan"
            : "Touchpad: two fingers orbit · pinch zoom · Shift + two fingers pan";
        if (MeshNavigationSettings.DoubleTapPanEnabled && MeshNavigationSettings.RawTouchpadContactsAvailable)
        {
            baseLine += " · double-tap + drag pan";
        }

        return lastInputWasTouch ? baseLine + "\n" + TouchHint : baseLine;
    }

    public static string NarratorHelp() => NarratorHelp(lastInputWasTouch: false);

    public static string NarratorHelp(bool lastInputWasTouch)
    {
        var touchpad = MeshNavigationSettings.Style == TouchpadNavigationStyle.Classic
            ? "Drag to orbit; two fingers to zoom; Shift plus two fingers to pan."
            : "Two fingers orbit, pinch to zoom, Shift plus two fingers to pan.";
        return lastInputWasTouch ? touchpad + " " + TouchNarrator : touchpad;
    }
}
