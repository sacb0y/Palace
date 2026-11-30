using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Palace.Controls;
using Palace.Helpers;
using Windows.Storage;
using VirtualKey = Windows.System.VirtualKey;
using VirtualKeyModifiers = Windows.System.VirtualKeyModifiers;

namespace Palace;

/// <summary>
/// Thin debug shell for Smooth Viewer. Hosts <see cref="SmoothStillSurface"/> and
/// forwards status lines + keyboard accelerators. Opened from Settings when the
/// smooth presenter toggle is on (default off).
/// </summary>
public sealed partial class SmoothPresenterWindow : Window
{
    private const VirtualKey VkOemPlus = (VirtualKey)0xBB;
    private const VirtualKey VkOemMinus = (VirtualKey)0xBD;

    private bool _activated;

    public SmoothPresenterWindow()
    {
        InitializeComponent();
        ExtendsContentIntoTitleBar = false;
        Closed += OnClosed;
        Activated += OnActivated;
        SrfSmooth.StatusChanged += text => TxtSmoothStatus.Text = text;
        SrfSmooth.TilesChanged += text => TxtSmoothTiles.Text = text;
        if (Content is FrameworkElement rootFe)
        {
            ApplyAppThemeFromSettings(rootFe);
            rootFe.ActualThemeChanged += (_, _) => SrfSmooth.RefreshHudTheme();
        }

        if (Content is UIElement root)
        {
            AddAccel(root, VirtualKey.R, () => SrfSmooth.RotateView(clockwise: true));
            AddAccel(root, VirtualKey.R, () => SrfSmooth.RotateView(clockwise: false), VirtualKeyModifiers.Shift);
            AddAccel(root, VirtualKey.Number0, SrfSmooth.ApplyFitZoom);
            AddAccel(root, VirtualKey.Number0, SrfSmooth.ApplyFitZoom, VirtualKeyModifiers.Control);
            AddAccel(root, VirtualKey.NumberPad0, SrfSmooth.ApplyFitZoom);
            AddAccel(root, VirtualKey.Number1, SrfSmooth.ApplyActualZoom);
            AddAccel(root, VirtualKey.Number1, SrfSmooth.ApplyActualZoom, VirtualKeyModifiers.Control);
            AddAccel(root, VirtualKey.NumberPad1, SrfSmooth.ApplyActualZoom);
            AddAccel(root, VirtualKey.G, SrfSmooth.TogglePixelGrid);
            AddAccel(root, VirtualKey.Add, () => SrfSmooth.NudgeZoom(inward: true));
            AddAccel(root, VirtualKey.Subtract, () => SrfSmooth.NudgeZoom(inward: false));
            AddAccel(root, VkOemPlus, () => SrfSmooth.NudgeZoom(inward: true));
            AddAccel(root, VkOemMinus, () => SrfSmooth.NudgeZoom(inward: false));
        }
    }

    private static void AddAccel(
        UIElement root,
        VirtualKey key,
        Action action,
        VirtualKeyModifiers modifiers = VirtualKeyModifiers.None)
    {
        var accel = new KeyboardAccelerator { Key = key, Modifiers = modifiers };
        accel.Invoked += (_, a) =>
        {
            action();
            a.Handled = true;
        };
        root.KeyboardAccelerators.Add(accel);
    }

    private static void ApplyAppThemeFromSettings(FrameworkElement root)
    {
        try
        {
            var stored = ApplicationData.Current.LocalSettings.Values["Theme"] as string;
            root.RequestedTheme = stored switch
            {
                "Light" => ElementTheme.Light,
                "Dark" => ElementTheme.Dark,
                _ => ElementTheme.Default
            };
        }
        catch (Exception ex)
        {
            ErrorReporter.LogOnly("Smooth theme", ex);
            root.RequestedTheme = ElementTheme.Default;
        }
    }

    private void OnActivated(object sender, WindowActivatedEventArgs args)
    {
        if (_activated || args.WindowActivationState == WindowActivationState.Deactivated)
        {
            return;
        }

        _activated = true;
        SrfSmooth.StartDebugFromDataDir();
    }

    private void OnClosed(object sender, WindowEventArgs args) => SrfSmooth.Bind(null);
}
