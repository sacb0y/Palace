namespace Palace.Helpers;

/// <summary>
/// When Settings may rebuild Appearance preset ImageBrush swatches.
/// WinUI-free gate so tests cover the closed-window crash class without XAML.
/// </summary>
public static class ShellPresetSwatchLife
{
    /// <summary>
    /// Rebuild only while the Settings page is live. LoadAsync / ActualThemeChanged / ImageFailed
    /// must not create BitmapImage or ImageBrush after Unloaded (COMException 0x800710DD).
    /// </summary>
    public static bool ShouldRebuild(bool pageLive) => pageLive;

    /// <summary>
    /// ImageFailed may replace the tile only when the page is still live and the failed brush
    /// is still the current swatch (a newer rebuild may have already replaced it).
    /// </summary>
    public static bool ShouldApplyImageFailed(bool pageLive, bool swatchStillCurrent) =>
        pageLive && swatchStillCurrent;
}
