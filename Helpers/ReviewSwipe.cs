namespace Palace.Helpers;

/// <summary>
/// Review hotkeys only. Touch swipe classify lives in <see cref="TouchGestures"/>.
/// Z = reject, X = skip, C = keep (left-to-right Reject / Skip / Keep).
/// Ctrl+Z remains Undo; plain Z never undoes.
/// </summary>
public static class ReviewHotkeys
{
    public const int KeyLetterC = 67;
    public const int KeyLetterX = 88;
    public const int KeyLetterZ = 90;

    public static TouchGestures.SwipeAction FromKey(int virtualKey, bool controlDown = false)
    {
        if (controlDown)
        {
            return TouchGestures.SwipeAction.None;
        }

        return virtualKey switch
        {
            KeyLetterZ => TouchGestures.SwipeAction.Reject,
            KeyLetterX => TouchGestures.SwipeAction.Skip,
            KeyLetterC => TouchGestures.SwipeAction.Keep,
            _ => TouchGestures.SwipeAction.None
        };
    }

    public static bool IsDecisionKey(int virtualKey, bool controlDown = false) =>
        FromKey(virtualKey, controlDown) is TouchGestures.SwipeAction.Reject
            or TouchGestures.SwipeAction.Keep
            or TouchGestures.SwipeAction.Skip;

    public static bool IsUndoChord(bool controlDown, int virtualKey) =>
        controlDown && virtualKey == KeyLetterZ;
}
