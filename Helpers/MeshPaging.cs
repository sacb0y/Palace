using Palace.Models;

namespace Palace.Helpers;

/// <summary>
/// Models page only with Prev/Next and ←/→, PageUp/PageDown.
/// Stills keep swipe-to-page.
/// </summary>
public static class MeshPaging
{
    public const double ModelNavHitDip = 44;

    public static bool AllowsSwipePaging(GallerySurface surface) =>
        surface != GallerySurface.Mesh;

    public static bool IsPageKey(int virtualKey) =>
        virtualKey is 0x21 or 0x22; // PageUp, PageDown

    public static int PageDelta(int virtualKey) =>
        virtualKey switch
        {
            0x25 or 0x21 => -1, // Left, PageUp
            0x27 or 0x22 => 1,  // Right, PageDown
            _ => 0
        };

    public static bool PagesWithKey(GallerySurface surface, int virtualKey, bool shiftDown)
    {
        if (surface == GallerySurface.Mesh && shiftDown && virtualKey is 0x25 or 0x26 or 0x27 or 0x28)
        {
            return false;
        }

        if (surface == GallerySurface.Mesh)
        {
            return PageDelta(virtualKey) != 0;
        }

        return virtualKey is 0x25 or 0x27;
    }
}
