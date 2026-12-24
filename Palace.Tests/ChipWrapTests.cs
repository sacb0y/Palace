using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

public sealed class ChipWrapTests
{
    [Fact]
    public void Layout_LoggedOverlayToolbarFitsOneRowDespiteRounding()
    {
        // Laptop 150% DIPs: arrange inner width 482 vs natural 482.00000381469727.
        var sizes = new (double Width, double Height)[]
        {
            (69.33333587646484, 30.7),
            (101.33333587646484, 30.7),
            (58.66666793823242, 30.7),
            (60, 30.7),
            (62, 30.7),
            (90.66666412353516, 40),
        };
        Assert.True(ChipWrap.NaturalContentWidth(sizes, 8) > 482);
        var slots = ChipWrap.Layout(sizes, width: 482, horizontalSpacing: 8, verticalSpacing: 8);
        Assert.Equal(sizes.Length, slots.Count);
        Assert.All(slots, slot => Assert.Equal(0, slot.Y));
    }

    [Fact]
    public void Overlay_narrow_acceptance_toolbar_fits_one_row_with_chrome_slack()
    {
        const double overlayWidth = 617.3333129882812;
        const double toolbarPadding = 12;
        const double naturalWidth = 482.0000038;
        var inner = ViewerOverlayChrome.LeftChromeMaxWidth(overlayWidth) - toolbarPadding;
        Assert.True(inner >= naturalWidth);

        var sizes = new (double Width, double Height)[]
        {
            (69.33333587646484, 30.7),
            (101.33333587646484, 30.7),
            (58.66666793823242, 30.7),
            (60, 30.7),
            (62, 30.7),
            (90.66666412353516, 40),
        };
        var slots = ChipWrap.Layout(sizes, inner, horizontalSpacing: 8, verticalSpacing: 8);
        Assert.Equal(sizes.Length, slots.Count);
        Assert.All(slots, slot => Assert.Equal(0, slot.Y));
    }

    [Fact]
    public void Overlay_toolbar_wraps_when_materials_closed_chrome_is_short_by_about_5_dip()
    {
        var sizes = new (double Width, double Height)[]
        {
            (69.33333587646484, 30.7),
            (101.33333587646484, 30.7),
            (58.66666793823242, 30.7),
            (60, 30.7),
            (62, 30.7),
            (90.66666412353516, 40),
        };
        var natural = ChipWrap.NaturalContentWidth(sizes, 8);
        // Materials closed: inner = overlay - 16 - 108 + 1.5 - 12.
        var overlay = natural - 5 + 16 + 108 - 1.5 + 12;
        var inner = ViewerOverlayChrome.LeftChromeMaxWidth(overlay) - 12;
        Assert.InRange(natural - inner, 4.5, 5.5);
        var slots = ChipWrap.Layout(sizes, inner, horizontalSpacing: 8, verticalSpacing: 8);
        Assert.True(slots[^1].Y > 0, "A toolbar about 5 DIP too narrow must still wrap");
    }

    [Fact]
    public void Overlay_toolbar_still_wraps_when_inner_width_is_short_by_more_than_20_dip()
    {
        var sizes = new (double Width, double Height)[]
        {
            (69.33333587646484, 30.7),
            (101.33333587646484, 30.7),
            (58.66666793823242, 30.7),
            (60, 30.7),
            (62, 30.7),
            (90.66666412353516, 40),
        };
        var natural = ChipWrap.NaturalContentWidth(sizes, 8);
        var slots = ChipWrap.Layout(sizes, natural - 21, horizontalSpacing: 8, verticalSpacing: 8);
        Assert.True(slots[^1].Y > 0, "A toolbar more than 20 DIP too narrow must still wrap");
    }

    [Fact]
    public void Layout_ItemExceedingWidthByOneDipStillWraps()
    {
        var slots = ChipWrap.Layout(
            [(100, 24), (100, 24)],
            width: 207,
            horizontalSpacing: 8,
            verticalSpacing: 6);
        // 100 + 8 + 100 = 208, which exceeds 207 by 1 DIP.
        Assert.Equal(0, slots[0].Y);
        Assert.True(slots[1].Y > 0);
        Assert.Equal(0, slots[1].X);
    }

    [Fact]
    public void Layout_WrapsWhenRowWouldOverflow()
    {
        var slots = ChipWrap.Layout(
            [(80, 24), (80, 24), (80, 24)],
            width: 180,
            horizontalSpacing: 6,
            verticalSpacing: 6);

        Assert.Equal(3, slots.Count);
        Assert.Equal(0, slots[0].Y);
        Assert.Equal(slots[0].Y, slots[1].Y);
        Assert.True(slots[2].Y >= slots[0].Y + slots[0].Height);
        Assert.Equal(0, slots[2].X);
        Assert.Equal(24 + 6 + 24, ChipWrap.ExtentHeight(slots));
    }

    [Fact]
    public void Layout_EmptyOrZeroWidthIsEmpty()
    {
        Assert.Empty(ChipWrap.Layout([], 180, 6, 6));
        Assert.Empty(ChipWrap.Layout([(40, 20)], 0, 6, 6));
    }

    [Fact]
    public void Overlay_image_toolbar_stays_one_row_when_channels_are_content_sized()
    {
        // Info, Heatmap, 1:1, Fit, Fill, RGB — content / MinWidth floor, not a stretched UserControl.
        var sizes = new (double Width, double Height)[]
        {
            (120, 32), (120, 32), (120, 32), (120, 32), (120, 32), (120, 40),
        };
        foreach (var overlay in new[] { 1300d, 1800d })
        {
            var available = ViewerOverlayChrome.LeftChromeMaxWidth(overlay);
            Assert.True(ChipWrap.NaturalContentWidth(sizes, 8) <= available);
            var slots = ChipWrap.Layout(sizes, available, horizontalSpacing: 8, verticalSpacing: 8);
            Assert.All(slots, slot => Assert.Equal(0, slot.Y));
        }

        // Laptop pixels: Info..Fill ~383 DIP, RGB pill ~91 DIP. Content wrap size keeps one row.
        var laptop = new (double Width, double Height)[]
        {
            (383, 32),
            ViewerOverlayChrome.ToolbarChildWrapSize(1676, 40, 91, 40),
        };
        var laptopSlots = ChipWrap.Layout(
            laptop,
            ViewerOverlayChrome.LeftChromeMaxWidth(1800),
            horizontalSpacing: 8,
            verticalSpacing: 8);
        Assert.All(laptopSlots, slot => Assert.Equal(0, slot.Y));

        // Plain buttons keep DesiredSize (Padding 8,4 + chrome). Only a
        // UserControl such as ImageChannelDropdown substitutes content size.
        var button = ViewerOverlayChrome.ToolbarChildWrapSize(120, 40, null, null);
        Assert.Equal(120, button.Width);
        Assert.Equal(40, button.Height);
        var wrap = File.ReadAllText(Path.Combine(RepoRoot(), "Controls", "WrapStackPanel.cs"));
        Assert.Contains("child is not UserControl user", wrap, StringComparison.Ordinal);
        Assert.DoesNotContain("ContentControl control", wrap, StringComparison.Ordinal);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Palace.Tests", "Palace.Tests.csproj")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Palace repo root not found.");
    }

    [Fact]
    public void Overlay_image_toolbar_wraps_rgb_alone_when_channels_measure_as_the_full_row()
    {
        var chrome = ViewerOverlayChrome.LeftChromeMaxWidth(1800);
        var sizes = new (double Width, double Height)[]
        {
            (120, 32), (120, 32), (120, 32), (120, 32), (120, 32), (chrome, 40),
        };
        var slots = ChipWrap.Layout(sizes, chrome, horizontalSpacing: 8, verticalSpacing: 8);
        Assert.Equal(0, slots[4].Y);
        Assert.True(slots[5].Y > 0, "A stretch-measured Channels control wraps alone");
    }

    [Fact]
    public void Overlay_mesh_toolbar_wraps_materials_when_the_row_exceeds_chrome_width()
    {
        // Info + Frame/Reset/Shading/Wireframe/Lighting/Background/Turntable + divider + Materials.
        var sizes = new (double Width, double Height)[]
        {
            (72, 32), (80, 32), (80, 32), (96, 32), (108, 32),
            (96, 32), (118, 32), (108, 32), (1, 20), (112, 32),
        };
        var available = ViewerOverlayChrome.LeftChromeMaxWidth(800);
        Assert.True(ChipWrap.NaturalContentWidth(sizes, 8) > available);
        var slots = ChipWrap.Layout(sizes, available, horizontalSpacing: 8, verticalSpacing: 8);
        Assert.Equal(sizes.Length, slots.Count);
        Assert.True(slots[^1].Y > 0, "Materials must wrap onto a fully visible row");
        Assert.True(slots[^1].X + slots[^1].Width <= available);
    }

    [Fact]
    public void Layout_SevenChipsAt1000_IsOneRow()
    {
        // Wimbly wrap FAIL: 7 content-sized chips (~90×32) must pack on one row @ 1000 DIP.
        var sizes = Enumerable.Repeat((90d, 32d), 7).ToArray();
        var slots = ChipWrap.Layout(sizes, width: 1000, horizontalSpacing: 6, verticalSpacing: 6);
        Assert.Equal(7, slots.Count);
        Assert.All(slots, s => Assert.Equal(0, s.Y));
        Assert.Equal(32, ChipWrap.ExtentHeight(slots));
        // Row span: 7*90 + 6*6 = 666 < 1000.
        Assert.True(slots[^1].X + slots[^1].Width < 1000);
    }

    [Fact]
    public void MeasureDesiredWidth_FiniteAvail_CapsAtAvailable()
    {
        // Chips that would be ~900 on one row; avail 400 → wrap; desired ≤ 400.
        var sizes = Enumerable.Repeat((100d, 32d), 9).ToArray();
        Assert.True(ChipWrap.NaturalContentWidth(sizes, 6) > 400);
        var desired = ChipWrap.MeasureDesiredWidth(sizes, availableWidth: 400, 6, 6);
        Assert.True(desired <= 400 + 0.01);
        Assert.True(desired > 0);
    }

    [Fact]
    public void MeasureDesiredWidth_Infinity_ReturnsNaturalNotPriorArrange()
    {
        // After a wide arrange (1200), infinite measure must report natural content
        // width — never the prior arrange / _arrangeWidth ratchet.
        var sizes = new (double Width, double Height)[] { (80, 32), (90, 32), (70, 32) };
        var natural = ChipWrap.NaturalContentWidth(sizes, 6);
        Assert.Equal(80 + 6 + 90 + 6 + 70, natural, 0.01);
        Assert.True(natural < 1200);

        var desired = ChipWrap.MeasureDesiredWidth(
            sizes,
            availableWidth: double.PositiveInfinity,
            horizontalSpacing: 6,
            verticalSpacing: 6);
        Assert.Equal(natural, desired, 0.01);
        Assert.NotEqual(1200, desired);
    }

    [Fact]
    public void ArrangeSlotWidth_Off_ReturnsSlotOnly()
    {
        Assert.Equal(
            80,
            ChipWrap.ArrangeSlotWidth(
                slotWidth: 80,
                slotX: 100,
                horizontalSpacing: 26,
                finalSizeWidth: 400,
                arrangeIntoTrailingGap: false));
    }

    [Fact]
    public void ArrangeSlotWidth_On_AddsSpacing()
    {
        Assert.Equal(
            106,
            ChipWrap.ArrangeSlotWidth(
                slotWidth: 80,
                slotX: 0,
                horizontalSpacing: 26,
                finalSizeWidth: 400,
                arrangeIntoTrailingGap: true));
    }

    [Fact]
    public void ArrangeSlotWidth_On_ClampsLastChipToFinalWidth()
    {
        // Last chip near row end: slot 80 @ x=360, spacing 26 → 106 would past 400.
        Assert.Equal(
            40,
            ChipWrap.ArrangeSlotWidth(
                slotWidth: 80,
                slotX: 360,
                horizontalSpacing: 26,
                finalSizeWidth: 400,
                arrangeIntoTrailingGap: true));
    }

    [Fact]
    public void Layout_ReserveTrailingGap_WrapsBeforeStarWouldClamp()
    {
        // Face 80 + gap 26 needs 106. At width 100, second chip must wrap so
        // ArrangeIntoTrailingGap can place the star in empty margin (not on face).
        var slots = ChipWrap.Layout(
            [(80, 24), (80, 24)],
            width: 100,
            horizontalSpacing: 26,
            verticalSpacing: 6,
            reserveTrailingGap: true);

        Assert.Equal(2, slots.Count);
        Assert.Equal(0, slots[0].Y);
        Assert.True(slots[1].Y > slots[0].Y);
        Assert.Equal(0, slots[1].X);

        // Without reserve, both fit on one row (80+26+80 = 186 needs wrap at 100 anyway
        // for the second chip's face alone). Use a width where face fits but face+gap does not.
        var faceFits = ChipWrap.Layout(
            [(80, 24), (80, 24)],
            width: 186,
            horizontalSpacing: 26,
            verticalSpacing: 6,
            reserveTrailingGap: false);
        Assert.All(faceFits, s => Assert.Equal(0, s.Y));

        var gapReserved = ChipWrap.Layout(
            [(80, 24), (80, 24)],
            width: 186,
            horizontalSpacing: 26,
            verticalSpacing: 6,
            reserveTrailingGap: true);
        // First chip at 0 needs 80+26=106; second at 106 needs 106+80=186 OK for face,
        // but reserve checks 106+80+26=212 > 186 → wrap.
        Assert.True(gapReserved[1].Y > gapReserved[0].Y);
    }
}
