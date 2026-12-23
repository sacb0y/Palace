using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Palace.Helpers;
using Windows.Foundation;

namespace Palace.Controls;

/// <summary>
/// Horizontal wrap host for overlay toolbar buttons. Collapsed children take no
/// slot. WASDK 2.4 keeps inbox WrapLayout inaccessible, so this uses
/// <see cref="ChipWrap"/>.
/// </summary>
public sealed class WrapStackPanel : Panel
{
    public static readonly DependencyProperty SpacingProperty = DependencyProperty.Register(
        nameof(Spacing),
        typeof(double),
        typeof(WrapStackPanel),
        new PropertyMetadata(8d, OnLayoutPropertyChanged));

    public static readonly DependencyProperty PaddingProperty = DependencyProperty.Register(
        nameof(Padding),
        typeof(Thickness),
        typeof(WrapStackPanel),
        new PropertyMetadata(default(Thickness), OnLayoutPropertyChanged));

    public double Spacing
    {
        get => (double)GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    public Thickness Padding
    {
        get => (Thickness)GetValue(PaddingProperty);
        set => SetValue(PaddingProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var pad = Padding;
        var inner = InnerAvailable(availableSize, pad);
        var visible = VisibleChildren();
        var unconstrained = new Size(double.PositiveInfinity, double.PositiveInfinity);
        var sizes = new (double Width, double Height)[visible.Count];
        for (var i = 0; i < visible.Count; i++)
        {
            visible[i].Measure(unconstrained);
            sizes[i] = WrapMeasureSize(visible[i]);
        }

        foreach (var child in Children)
        {
            if (child.Visibility == Visibility.Collapsed)
            {
                child.Measure(new Size(0, 0));
            }
        }

        var width = ChipWrap.MeasureDesiredWidth(sizes, inner.Width, Spacing, Spacing);
        var slots = ChipWrap.Layout(sizes, FiniteOrNatural(inner.Width, sizes), Spacing, Spacing);
        return new Size(width + pad.Left + pad.Right, ChipWrap.ExtentHeight(slots) + pad.Top + pad.Bottom);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var pad = Padding;
        var innerWidth = Math.Max(1, finalSize.Width - pad.Left - pad.Right);
        var visible = VisibleChildren();
        var sizes = new (double Width, double Height)[visible.Count];
        for (var i = 0; i < visible.Count; i++)
        {
            sizes[i] = WrapMeasureSize(visible[i]);
        }

        var slots = ChipWrap.Layout(sizes, innerWidth, Spacing, Spacing);
        for (var i = 0; i < visible.Count; i++)
        {
            var slot = slots[i];
            visible[i].Arrange(new Rect(pad.Left + slot.X, pad.Top + slot.Y, slot.Width, slot.Height));
        }

        foreach (var child in Children)
        {
            if (child.Visibility == Visibility.Collapsed)
            {
                child.Arrange(new Rect(0, 0, 0, 0));
            }
        }

        return finalSize;
    }

    /// <summary>
    /// Only UserControl children use content size. In WinUI, Button,
    /// ToggleButton, and DropDownButton derive from ContentControl, and
    /// UserControl derives from Control. Matching ContentControl would wrap
    /// those buttons from inner content and drop Padding 8,4 plus template
    /// chrome. ImageChannelDropdown is the only UserControl on this toolbar.
    /// </summary>
    private static (double Width, double Height) WrapMeasureSize(UIElement child)
    {
        var desired = child.DesiredSize;
        if (child is not UserControl user
            || user.Content is not FrameworkElement content
            || content.Visibility == Visibility.Collapsed)
        {
            return ViewerOverlayChrome.ToolbarChildWrapSize(desired.Width, desired.Height, null, null);
        }

        return ViewerOverlayChrome.ToolbarChildWrapSize(
            desired.Width,
            desired.Height,
            content.DesiredSize.Width,
            content.DesiredSize.Height,
            content.Margin.Left + content.Margin.Right,
            content.Margin.Top + content.Margin.Bottom);
    }

    private List<UIElement> VisibleChildren()
    {
        var visible = new List<UIElement>();
        foreach (var child in Children)
        {
            if (child.Visibility != Visibility.Collapsed)
            {
                visible.Add(child);
            }
        }

        return visible;
    }

    private double FiniteOrNatural(double available, (double Width, double Height)[] sizes) =>
        ChipWrap.IsFinitePositive(available)
            ? available
            : Math.Max(1, ChipWrap.NaturalContentWidth(sizes, Spacing));

    private static Size InnerAvailable(Size availableSize, Thickness pad)
    {
        var width = ChipWrap.IsFinitePositive(availableSize.Width)
            ? Math.Max(1, availableSize.Width - pad.Left - pad.Right)
            : availableSize.Width;
        var height = ChipWrap.IsFinitePositive(availableSize.Height)
            ? Math.Max(1, availableSize.Height - pad.Top - pad.Bottom)
            : availableSize.Height;
        return new Size(width, height);
    }

    private static void OnLayoutPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is WrapStackPanel panel)
        {
            panel.InvalidateMeasure();
        }
    }
}
