using Palace.Models;

namespace Palace.Helpers;

/// <summary>
/// Models page only with Prev/Next and ←/→, PageUp/PageDown.
/// Stills keep swipe-to-page.
/// </summary>
public static class MeshPaging
{
    public const double ModelNavHitDip = 44;

    /// <summary>
    /// After touch on a model, Prev/Next discs stay visible at rest until
    /// mouse or keyboard resumes the normal idle hide.
    /// </summary>
    public static bool KeepDiscsVisibleAtRest(bool isModel, bool lastInputWasTouch) =>
        isModel && lastInputWasTouch;
}
