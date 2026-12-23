namespace Palace.Helpers;

/// <summary>Details card footer line for model touchpad hints (§2.5).</summary>
public static class MeshTouchpadCaption
{
    public static string ForDetails(bool isModel)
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
            return baseLine + " · double-tap + drag pan";
        }

        return baseLine;
    }

    public static string NarratorHelp() =>
        MeshNavigationSettings.Style == TouchpadNavigationStyle.Classic
            ? "Drag to orbit; two fingers to zoom; Shift plus two fingers to pan."
            : "Two fingers orbit, pinch to zoom, Shift plus two fingers to pan.";
}