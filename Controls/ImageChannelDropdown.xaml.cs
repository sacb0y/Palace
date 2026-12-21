using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Palace.ViewModels;

namespace Palace.Controls;

public sealed partial class ImageChannelDropdown : UserControl
{
    public static readonly DependencyProperty GalleryProperty =
        DependencyProperty.Register(
            nameof(Gallery),
            typeof(GalleryViewModel),
            typeof(ImageChannelDropdown),
            new PropertyMetadata(null));

    public static readonly DependencyProperty ChannelsAutomationIdProperty =
        DependencyProperty.Register(
            nameof(ChannelsAutomationId),
            typeof(string),
            typeof(ImageChannelDropdown),
            new PropertyMetadata("BtnGalleryChannels", OnChromeIdChanged));

    public ImageChannelDropdown()
    {
        InitializeComponent();
    }

    public GalleryViewModel? Gallery
    {
        get => (GalleryViewModel?)GetValue(GalleryProperty);
        set => SetValue(GalleryProperty, value);
    }

    public string ChannelsAutomationId
    {
        get => (string)GetValue(ChannelsAutomationIdProperty);
        set => SetValue(ChannelsAutomationIdProperty, value);
    }

    private static void OnChromeIdChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ImageChannelDropdown ctrl && e.NewValue is string id)
        {
            AutomationProperties.SetAutomationId(ctrl.BtnChannels, id);
        }
    }
}