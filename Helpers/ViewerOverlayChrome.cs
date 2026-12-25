namespace Palace.Helpers;

/// <summary>
/// Shared metrics and auto-hide / disable policy for translucent circular viewer
/// chrome (<c>ViewerOverlayButtonStyle</c>). Used by overlay Close / Prev / Next
/// today; plate size is caller-owned so the same style can host smaller removes
/// or an Info toggle later. Off WinUI.
/// </summary>
public static class ViewerOverlayChrome
{
    public const int IdleHideMs = 2500;
    public const int FadeOutMs = 200;
    public const int FadeInMs = 100;

    public const double NavPlateDip = 40;
    public const double ClosePlateDip = 36;
    public const double MinHitTargetDip = 44;
    public const double EdgeInsetDip = 16;
    public const double GlyphDip = 16;

    /// <summary>
    /// Overlay toolbar must stop before More + Close on the top-right.
    /// Right stack margin 16 + More plate 40 + gap 8 + Close plate 36 + gap 8.
    /// </summary>
    public const double RightChromeReserveDip = EdgeInsetDip + NavPlateDip + 8 + ClosePlateDip + 8;

    /// <summary>Open Materials panel: 360 px card + 16 px right margin.</summary>
    public const double MaterialsPanelReserveDip = 376;

    /// <summary>
    /// Extra DIP on the overlay toolbar max width, only while Materials is
    /// closed, so one device pixel of layout rounding cannot wrap the last
    /// button. Stays inside the 8 DIP gaps before More and Close. An open
    /// Materials panel starts at the reserve edge, so that path gets no slack.
    /// Details hide uses <see cref="SpaceLeftOfMaterialsPanel"/> and does not
    /// include this slack.
    /// </summary>
    public const double PixelRoundingSlackDip = 1.5;

    /// <summary>
    /// Max width for the left overlay chrome so the toolbar cannot run under
    /// More / Close or past the overlay edge. When Materials is open, also
    /// keep wrapped rows and the Details card left of that panel.
    /// </summary>
    public static double LeftChromeMaxWidth(
        double overlayWidth,
        double leftMarginDip = EdgeInsetDip,
        bool materialsPanelOpen = false)
    {
        var right = materialsPanelOpen ? MaterialsPanelReserveDip : RightChromeReserveDip;
        var slack = materialsPanelOpen ? 0 : PixelRoundingSlackDip;
        return Math.Max(160, overlayWidth - leftMarginDip - right + slack);
    }

    /// <summary>Small gap between the Details card and an open Materials panel.</summary>
    public const double DetailsBesideMaterialsGapDip = 8;

    /// <summary>
    /// Overlay width left of an open Materials panel, after the 16 DIP left inset
    /// and the 376 DIP panel reserve.
    /// </summary>
    public static double SpaceLeftOfMaterialsPanel(double overlayWidth) =>
        overlayWidth - EdgeInsetDip - MaterialsPanelReserveDip;

    /// <summary>
    /// Hide the Details card while Materials is open when the remaining space
    /// cannot fit the drawn card at PanelWidth 270 plus a small gap. Does not
    /// change ShowDetails.
    /// </summary>
    public static bool HideDetailsBesideMaterials(
        double overlayWidth,
        bool materialsOpen,
        bool detailsOpen,
        double detailsWidth = 270,
        double gapDip = DetailsBesideMaterialsGapDip)
    {
        if (!materialsOpen || !detailsOpen || overlayWidth <= 0)
        {
            return false;
        }

        return SpaceLeftOfMaterialsPanel(overlayWidth) < detailsWidth + gapDip;
    }

    /// <summary>
    /// Previous-button chrome follows the card that is actually on screen.
    /// ShowDetails can stay true while the card is collapsed beside Materials.
    /// </summary>
    public static bool DetailsChromeVisible(bool showDetails, bool detailsCardCollapsed) =>
        showDetails && !detailsCardCollapsed;

    /// <summary>
    /// Wrap width for a toolbar child. Only UserControl children should pass
    /// content size. Button / ToggleButton / DropDownButton keep their own
    /// DesiredSize so Padding and template chrome stay in the slot.
    /// </summary>
    public static (double Width, double Height) ToolbarChildWrapSize(
        double controlWidth,
        double controlHeight,
        double? contentWidth,
        double? contentHeight,
        double contentMarginWidth = 0,
        double contentMarginHeight = 0)
    {
        if (contentWidth is > 0 && contentHeight is > 0)
        {
            return (contentWidth.Value + contentMarginWidth, contentHeight.Value + contentMarginHeight);
        }

        return (Math.Max(1, controlWidth), Math.Max(1, controlHeight));
    }

    /// <summary>Rest plate fill alpha (#000).</summary>
    public const double PlateRestOpacity = 0.50;

    /// <summary>Hover plate fill alpha (#000).</summary>
    public const double PlateHoverOpacity = 0.60;

    /// <summary>Pressed plate fill alpha (#000).</summary>
    public const double PlatePressedOpacity = 0.72;

    /// <summary>Disabled plate fill alpha (#000).</summary>
    public const double PlateDisabledOpacity = 0.30;

    /// <summary>Rest / hover glyph opacity (white).</summary>
    public const double GlyphRestOpacity = 1.0;

    /// <summary>Pressed glyph opacity (white).</summary>
    public const double GlyphPressedOpacity = 0.85;

    /// <summary>Disabled glyph opacity (white).</summary>
    public const double GlyphDisabledOpacity = 0.40;

    /// <summary>Default border alpha (#FFF).</summary>
    public const double BorderOpacity = 0.20;

    public const string PreviousName = "Previous";
    public const string NextName = "Next";
    public const string CloseName = "Close";

    public const string PreviousTooltip = "Previous (Left)";
    public const string NextTooltip = "Next (Right)";
    public const string CloseTooltip = "Close (Esc)";

    /// <summary>
    /// Auto-hide only when animations are on and a screen reader is not running.
    /// When either guard is true, chrome stays visible.
    /// </summary>
    public static bool AllowsAutoHide(bool animationsEnabled, bool screenReaderRunning) =>
        animationsEnabled && !screenReaderRunning;

    /// <summary>
    /// Idle hide is blocked while a chrome control is hovered or keyboard-focused,
    /// or when <see cref="AllowsAutoHide"/> is false.
    /// </summary>
    public static bool MayHide(
        bool isHovered,
        bool isFocused,
        bool animationsEnabled,
        bool screenReaderRunning) =>
        AllowsAutoHide(animationsEnabled, screenReaderRunning) && !isHovered && !isFocused;

    /// <summary>
    /// After <paramref name="idleMs"/> of no pointer/key activity, hide when
    /// <see cref="MayHide"/> allows it.
    /// </summary>
    public static bool ShouldHideAfterIdle(
        int idleMs,
        bool isHovered,
        bool isFocused,
        bool animationsEnabled,
        bool screenReaderRunning) =>
        idleMs >= IdleHideMs
        && MayHide(isHovered, isFocused, animationsEnabled, screenReaderRunning);

    /// <summary>
    /// Touch on a model keeps Prev/Next at rest; mouse or keyboard restores
    /// the 2.5 s idle hide.
    /// </summary>
    public static bool ShouldHideAfterIdle(
        int idleMs,
        bool isHovered,
        bool isFocused,
        bool animationsEnabled,
        bool screenReaderRunning,
        bool keepVisibleAtRest) =>
        !keepVisibleAtRest
        && ShouldHideAfterIdle(idleMs, isHovered, isFocused, animationsEnabled, screenReaderRunning);

    /// <summary>Target opacity for the chrome host (faded keeps tab order).</summary>
    public static double ChromeOpacity(bool visible) => visible ? 1.0 : 0.0;

    /// <summary>Fade duration in ms for the requested visibility change.</summary>
    public static int FadeDurationMs(bool visible) =>
        visible ? FadeInMs : FadeOutMs;

    /// <summary>
    /// When animations are off, skip the fade and snap. When a screen reader is
    /// on, never fade away (opacity stays 1).
    /// </summary>
    public static bool ShouldAnimateFade(bool animationsEnabled, bool screenReaderRunning) =>
        AllowsAutoHide(animationsEnabled, screenReaderRunning);

    public static bool CanGoPrevious(int index) => index > 0;

    public static bool CanGoNext(int index, int count) =>
        count > 0 && index >= 0 && index < count - 1;
}
