namespace Palace.Helpers;

/// <summary>
/// Drag mosaic tiles onto a folder in the tree. Mouse only: touch / pen hold already means
/// "enter select mode", and in select mode a drag that starts on an unselected tile is a range select.
/// </summary>
public static class AssetDrag
{
    /// <summary>DataPackage property carrying newline-joined catalog asset ids.</summary>
    public const string DataKey = "PalaceAssetIds";

    /// <summary>Semi-transparent mosaic tile drag ghost (Fenrir UX).</summary>
    public const double DragPreviewOpacity = 0.575;

    /// <summary>Source tile opacity while the custom ghost follows the pointer.</summary>
    public const double DragSourceOpacity = 0.45;

    public static bool CanStart(bool isMouse, bool isSelectMode, bool isSelected, bool isFolderHeader, bool overlayOpen) =>
        isMouse && !isFolderHeader && !overlayOpen && (!isSelectMode || isSelected);

    /// <summary>
    /// <c>ItemContainer.CanDrag</c> steals touch pan from the mosaic ScrollViewer.
    /// Arm only for mouse folder-drag; keep false for touch / pen so finger drag
    /// scrolls (tap / long-press select stay intact).
    /// </summary>
    public static bool ArmsItemContainerCanDrag(
        bool isMouse,
        bool isSelectMode,
        bool isSelected,
        bool isFolderHeader,
        bool overlayOpen) =>
        CanStart(isMouse, isSelectMode, isSelected, isFolderHeader, overlayOpen);

    /// <summary>
    /// WinUI samples <c>CanDrag</c> at pointer-down before <c>PointerPressed</c>
    /// can arm it — so the first mouse drag fails if XAML starts false. Pre-arm
    /// on mouse hover (not press) so the first gesture starts real DnD; touch
    /// must leave CanDrag false.
    /// </summary>
    public static bool PreArmsCanDragOnMouseHover(
        bool isMouse,
        bool isSelectMode,
        bool isSelected,
        bool isFolderHeader,
        bool overlayOpen) =>
        ArmsItemContainerCanDrag(isMouse, isSelectMode, isSelected, isFolderHeader, overlayOpen);

    /// <summary>Mosaic touch pan scrolls only while the tile is not drag-armed.</summary>
    public static bool AllowsMosaicTouchScroll(bool itemContainerCanDrag) => !itemContainerCanDrag;

    /// <summary>
    /// ItemsView tiles must use <c>ManipulationMode=System</c> so the parent
    /// ScrollView/ScrollViewer receives touch pan. <c>None</c> (used historically
    /// for DoubleTapped) swallows finger-drag and leaves the mosaic stuck.
    /// Tap / double-tap / Holding still work with System.
    /// </summary>
    public const string MosaicItemManipulationMode = "System";

    public static bool MosaicItemAllowsParentTouchScroll(string manipulationMode) =>
        string.Equals(manipulationMode, MosaicItemManipulationMode, StringComparison.Ordinal);

    /// <summary>Range select yields to drag when the press lands on an already selected tile.</summary>
    public static bool YieldsRangeSelect(bool isMouse, bool isSelected) => isMouse && isSelected;

    /// <summary>The dragged tile plus the rest of the selection when it is part of it; else just the tile.</summary>
    public static IReadOnlyList<string> Ids(string itemId, bool itemSelected, IEnumerable<string> selectedIds)
    {
        if (!itemSelected)
        {
            return string.IsNullOrEmpty(itemId) ? [] : [itemId];
        }

        var ids = selectedIds.Where(id => !string.IsNullOrEmpty(id)).Distinct(StringComparer.Ordinal).ToList();
        if (!string.IsNullOrEmpty(itemId) && !ids.Contains(itemId, StringComparer.Ordinal))
        {
            ids.Insert(0, itemId);
        }

        return ids;
    }

    public static string Serialize(IEnumerable<string> ids) => string.Join('\n', ids);

    public static IReadOnlyList<string> Parse(object? value) =>
        value is string text
            ? text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct(StringComparer.Ordinal).ToList()
            : [];

    public static string Caption(int count, string folderName) =>
        count == 1 ? $"Move to {folderName}" : $"Move {count} files to {folderName}";

    public static string MultiBadge(int count) =>
        count <= 1 ? "" : $"{count} files";

    public static string ThumbVersion(string? contentHash, string? thumbPath) =>
        string.IsNullOrEmpty(contentHash) ? thumbPath ?? "" : contentHash;

    public static string GhostCacheKey(string? assetId, int selectionCount, string? thumbVersion) =>
        $"{assetId ?? ""}\n{Math.Max(1, selectionCount)}\n{thumbVersion ?? ""}";

    public static bool TryGetCachedGhostKey(
        string? cacheKey,
        string? assetId,
        int selectionCount,
        string? thumbVersion) =>
        !string.IsNullOrEmpty(cacheKey)
        && string.Equals(cacheKey, GhostCacheKey(assetId, selectionCount, thumbVersion), StringComparison.Ordinal);

    /// <summary>Premultiply one straight BGRA channel for PNG drag ghosts.</summary>
    public static byte PremultipliedChannel(byte straight, double opacity) =>
        (byte)Math.Clamp((int)Math.Round(straight * opacity, MidpointRounding.AwayFromZero), 0, 255);

    /// <summary>Scale premultiplied BGRA alpha (A channel) by preview opacity.</summary>
    public static void ScalePremultipliedBgraAlpha(Span<byte> premultipliedBgra, double opacity)
    {
        if (opacity >= 0.999)
        {
            return;
        }

        for (var i = 3; i < premultipliedBgra.Length; i += 4)
        {
            premultipliedBgra[i] = PremultipliedChannel(premultipliedBgra[i], opacity);
            premultipliedBgra[i - 1] = PremultipliedChannel(premultipliedBgra[i - 1], opacity);
            premultipliedBgra[i - 2] = PremultipliedChannel(premultipliedBgra[i - 2], opacity);
            premultipliedBgra[i - 3] = PremultipliedChannel(premultipliedBgra[i - 3], opacity);
        }
    }
}
