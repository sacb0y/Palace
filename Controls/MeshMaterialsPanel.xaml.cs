using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Palace.Helpers;
using Palace.Services;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace Palace.Controls;

public sealed partial class MeshMaterialsPanel : UserControl
{
    private SmoothMeshSurface? _mesh;
    private string? _assetId;
    private string? _modelPath;
    private readonly List<MeshMaterialSlotView> _slots = [];

    public MeshMaterialsPanel()
    {
        InitializeComponent();
        Loaded += MeshMaterialsPanel_Loaded;
        Unloaded += MeshMaterialsPanel_Unloaded;
    }

    public event Action? CloseRequested;
    public event Action<string>? Notify;
    public nint OwnerHwnd { get; set; }

    public async Task BindAsync(SmoothMeshSurface mesh, string? assetId, string? modelPath)
    {
        _mesh = mesh;
        _assetId = assetId;
        _modelPath = modelPath;
        await ReloadAsync();
    }

    public async Task ReloadAsync()
    {
        if (_mesh is null)
        {
            PnlMaterialsList.Children.Clear();
            _slots.Clear();
            return;
        }

        var epoch = _mesh.LoadEpoch;
        var assetId = _assetId;
        if (!_mesh.SlotsReady)
        {
            return;
        }

        var native = _mesh.ListMaterialSlots();
        var folder = Path.GetDirectoryName(_modelPath ?? "") ?? "";
        IReadOnlyList<MeshMaterialOverrideRecord> overrides = [];
        if (!string.IsNullOrWhiteSpace(assetId))
        {
            overrides = await AppServices.Catalog.GetMeshMaterialOverridesAsync(assetId);
            if (!StillCurrent(epoch, assetId))
            {
                return;
            }
        }

        PnlMaterialsList.Children.Clear();
        _slots.Clear();
        var groups = MeshMaterialCatalog.Group(native, overrides, folder);
        foreach (var group in groups)
        {
            PnlMaterialsList.Children.Add(BuildGroup(group));
            _slots.AddRange(group.Slots);
        }

        var file = Path.GetFileName(_modelPath ?? "");
        TxtMaterialsSubtitle.Text = string.IsNullOrWhiteSpace(file)
            ? $"{_slots.Count} slots"
            : $"{file} · {_slots.Count} slots";
        TxtMaterialsSummary.Text = MeshMaterialCatalog.SummaryLine(_slots);
        BtnMaterialsReset.IsEnabled = _slots.Any(slot => slot.HasOverride);
    }

    public void FocusFirstMissing()
    {
        foreach (var row in Rows())
        {
            if (row.Tag is MeshMaterialSlotView slot && slot.Status == MeshMaterialStatus.Missing)
            {
                row.StartBringIntoView();
                row.Focus(FocusState.Programmatic);
                return;
            }
        }
    }

    private IEnumerable<Border> Rows()
    {
        foreach (var group in PnlMaterialsList.Children.OfType<StackPanel>())
        {
            foreach (var row in group.Children.OfType<Border>())
            {
                yield return row;
            }
        }
    }

    private FrameworkElement BuildGroup(MeshMaterialGroupView group)
    {
        var root = new StackPanel { Spacing = 4 };
        var header = new Grid { Height = 28 };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var ball = new Border
        {
            Width = 14,
            Height = 14,
            CornerRadius = new CornerRadius(7),
            Margin = new Thickness(0, 0, 8, 0),
            Background = new SolidColorBrush(Windows.UI.Color.FromArgb(
                255,
                (byte)Math.Clamp(group.BaseR * 255, 0, 255),
                (byte)Math.Clamp(group.BaseG * 255, 0, 255),
                (byte)Math.Clamp(group.BaseB * 255, 0, 255))),
            VerticalAlignment = VerticalAlignment.Center
        };
        var title = new TextBlock
        {
            Text = group.MaterialName,
            Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 255, 255, 255)),
            VerticalAlignment = VerticalAlignment.Center
        };
        var mesh = new TextBlock
        {
            Text = group.MeshNames,
            Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(153, 255, 255, 255)),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0)
        };
        var names = new StackPanel { Orientation = Orientation.Horizontal };
        names.Children.Add(title);
        names.Children.Add(mesh);
        var count = new TextBlock
        {
            Text = group.Slots.Count.ToString(),
            Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(153, 255, 255, 255)),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(names, 1);
        Grid.SetColumn(count, 2);
        header.Children.Add(ball);
        header.Children.Add(names);
        header.Children.Add(count);
        root.Children.Add(header);
        foreach (var slot in group.Slots)
        {
            root.Children.Add(BuildRow(slot));
        }

        return root;
    }

    private FrameworkElement BuildRow(MeshMaterialSlotView slot)
    {
        var row = new Border
        {
            MinHeight = 56,
            Padding = new Thickness(6),
            CornerRadius = new CornerRadius(6),
            AllowDrop = true,
            IsTabStop = true,
            Tag = slot
        };
        row.DragOver += Row_DragOver;
        row.Drop += Row_Drop;
        var grid = new Grid { ColumnSpacing = 8 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.Children.Add(BuildThumb(slot));
        var text = new StackPanel { Spacing = 1 };
        var line1 = new Grid();
        line1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        line1.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        line1.Children.Add(new TextBlock
        {
            Text = slot.SlotTitle,
            Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 255, 255, 255))
        });
        var status = new TextBlock
        {
            Text = $"{slot.StatusGlyph} {slot.StatusLabel}",
            Foreground = StatusBrush(slot.Status)
        };
        Grid.SetColumn(status, 1);
        line1.Children.Add(status);
        text.Children.Add(line1);
        text.Children.Add(new TextBlock
        {
            Text = slot.FileName,
            Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(220, 255, 255, 255)),
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        text.Children.Add(new TextBlock
        {
            Text = slot.Line3,
            Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(153, 255, 255, 255)),
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap
        });
        if (slot.Status == MeshMaterialStatus.Missing)
        {
            var browse = new Button
            {
                Content = "Browse…",
                Margin = new Thickness(0, 4, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Left,
                Tag = slot
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(browse, "Browse…");
            browse.Click += Browse_Click;
            text.Children.Add(browse);
        }

        Grid.SetColumn(text, 1);
        grid.Children.Add(text);
        var more = new Button
        {
            Width = 28,
            Height = 28,
            Padding = new Thickness(0),
            Content = "⋯",
            Tag = slot
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(more, "Slot actions");
        more.Flyout = BuildMenu(slot);
        Grid.SetColumn(more, 2);
        grid.Children.Add(more);
        row.Child = grid;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(row, slot.NarratorName);
        return row;
    }

    private FrameworkElement BuildThumb(MeshMaterialSlotView slot)
    {
        var border = new Border
        {
            Width = 40,
            Height = 40,
            CornerRadius = new CornerRadius(4),
            Background = new SolidColorBrush(Windows.UI.Color.FromArgb(40, 255, 255, 255))
        };
        if (slot.Status == MeshMaterialStatus.Missing)
        {
            border.BorderBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 255, 209, 102));
            border.BorderThickness = new Thickness(1);
            border.Child = new TextBlock
            {
                Text = "⚠",
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            return border;
        }

        var image = new Image { Width = 40, Height = 40 };
        var path = slot.OverridePath ?? slot.Slot.ResolvedPath;
        if (!string.IsNullOrWhiteSpace(path) && File.Exists(path) && !CloudFile.IsOnlineOnly(path))
        {
            image.Source = new BitmapImage(new Uri(path));
        }
        else if (slot.Slot.Source == MeshMaterialSource.Embedded && _mesh is not null)
        {
            var index = IndexOf(slot);
            var rgba = _mesh.MaterialSlotThumb(index, out var w, out var h);
            if (rgba is not null && w > 0 && h > 0)
            {
                var bmp = new WriteableBitmap(w, h);
                using var stream = bmp.PixelBuffer.AsStream();
                // Native thumb is RGBA; WriteableBitmap wants BGRA.
                var bgra = new byte[rgba.Length];
                for (var i = 0; i + 3 < rgba.Length; i += 4)
                {
                    bgra[i] = rgba[i + 2];
                    bgra[i + 1] = rgba[i + 1];
                    bgra[i + 2] = rgba[i];
                    bgra[i + 3] = rgba[i + 3];
                }

                stream.Write(bgra, 0, bgra.Length);
                bmp.Invalidate();
                image.Source = bmp;
            }
        }

        border.Child = image;
        return border;
    }

    private int IndexOf(MeshMaterialSlotView slot)
    {
        var native = _mesh?.ListMaterialSlots() ?? [];
        for (var i = 0; i < native.Count; i++)
        {
            if (string.Equals(native[i].SlotKey, slot.Slot.SlotKey, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    private static SolidColorBrush StatusBrush(MeshMaterialStatus status) => status switch
    {
        MeshMaterialStatus.Missing => new SolidColorBrush(Windows.UI.Color.FromArgb(255, 255, 209, 102)),
        MeshMaterialStatus.Embedded => new SolidColorBrush(Windows.UI.Color.FromArgb(180, 255, 255, 255)),
        _ => new SolidColorBrush(Windows.UI.Color.FromArgb(255, 76, 194, 255))
    };

    private MenuFlyout BuildMenu(MeshMaterialSlotView slot)
    {
        var menu = new MenuFlyout();
        var browse = new MenuFlyoutItem { Text = "Browse…", Tag = slot };
        browse.Click += Browse_Click;
        menu.Items.Add(browse);
        var show = new MenuFlyoutItem
        {
            Text = "Show in Explorer",
            IsEnabled = slot.CanShowInExplorer,
            Tag = slot
        };
        show.Click += ShowInExplorer_Click;
        menu.Items.Add(show);
        if (slot.HasOverride)
        {
            menu.Items.Add(new MenuFlyoutSeparator());
            var clear = new MenuFlyoutItem { Text = "Clear override", Tag = slot };
            clear.Click += ClearOverride_Click;
            menu.Items.Add(clear);
        }

        return menu;
    }

    private async void Browse_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var slot = SlotFrom(sender);
            if (slot is null || !TryCapture(out var epoch, out var assetId))
            {
                return;
            }

            var picker = new FileOpenPicker { SuggestedStartLocation = PickerLocationId.ComputerFolder };
            foreach (var ext in MeshMaterialCatalog.ImageExtensions)
            {
                picker.FileTypeFilter.Add(ext);
            }

            InitializeWithWindow.Initialize(picker, OwnerHwnd != 0 ? OwnerHwnd : App.WindowHandle);
            var file = await picker.PickSingleFileAsync();
            if (file is null || !StillCurrent(epoch, assetId))
            {
                return;
            }

            await AssignAsync(slot, file.Path, epoch, assetId);
        }
        catch (Exception ex)
        {
            ShowNotice("Couldn't browse for a texture");
            Helpers.ErrorReporter.LogOnly("mesh-materials", ex);
        }
    }

    private async void ClearOverride_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var slot = SlotFrom(sender);
            if (slot is null || !TryCapture(out var epoch, out var assetId))
            {
                return;
            }

            await AppServices.Catalog.ClearMeshMaterialOverrideAsync(
                assetId,
                slot.Slot.SlotKey,
                MeshMaterialCatalog.ChannelKey(slot.Slot.Channel));
            if (!StillCurrent(epoch, assetId))
            {
                return;
            }

            _mesh?.ApplyMaterialTexture(slot.Slot.MaterialIndex, (int)slot.Slot.Channel, null);
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            ShowNotice("Couldn't clear that override");
            Helpers.ErrorReporter.LogOnly("mesh-materials", ex);
        }
    }

    private void ShowInExplorer_Click(object sender, RoutedEventArgs e)
    {
        var slot = SlotFrom(sender);
        var path = slot?.OverridePath ?? slot?.Slot.ResolvedPath;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return;
        }

        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = $"/select,\"{path}\"",
            UseShellExecute = true
        });
    }

    private async void BtnMaterialsReset_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!TryCapture(out var epoch, out var assetId))
            {
                return;
            }

            var count = await AppServices.Catalog.CountMeshMaterialOverridesAsync(assetId);
            if (count == 0 || !StillCurrent(epoch, assetId))
            {
                return;
            }

            var dialog = new ContentDialog
            {
                Title = "Reset to file",
                Content = $"Reset “Default” to the file's textures?\nRemoves {count} overrides in this set. The model file isn't changed.",
                PrimaryButtonText = "Reset",
                CloseButtonText = "Cancel",
                XamlRoot = XamlRoot
            };
            if (await dialog.ShowAsync() != ContentDialogResult.Primary || !StillCurrent(epoch, assetId))
            {
                return;
            }

            await AppServices.Catalog.ClearAllMeshMaterialOverridesAsync(assetId);
            if (!StillCurrent(epoch, assetId) || _mesh is null)
            {
                return;
            }

            foreach (var slot in _mesh.ListMaterialSlots())
            {
                _mesh.ApplyMaterialTexture(slot.MaterialIndex, (int)slot.Channel, null);
            }

            await ReloadAsync();
        }
        catch (Exception ex)
        {
            ShowNotice("Couldn't reset to the file textures");
            Helpers.ErrorReporter.LogOnly("mesh-materials", ex);
        }
    }

    private void BtnMaterialsClose_Click(object sender, RoutedEventArgs e) => CloseRequested?.Invoke();

    private void Row_DragOver(object sender, DragEventArgs e)
    {
        e.AcceptedOperation = DataPackageOperation.Copy;
        e.DragUIOverride.Caption = sender is FrameworkElement { Tag: MeshMaterialSlotView slot }
            ? $"Set {slot.Slot.MaterialName} · {slot.SlotTitle}"
            : "Set texture";
        e.Handled = true;
    }

    private async void Row_Drop(object sender, DragEventArgs e)
    {
        try
        {
            var slot = (sender as FrameworkElement)?.Tag as MeshMaterialSlotView;
            if (slot is null || !e.DataView.Contains(StandardDataFormats.StorageItems) || !TryCapture(out var epoch, out var assetId))
            {
                return;
            }

            var items = await e.DataView.GetStorageItemsAsync();
            if (!StillCurrent(epoch, assetId))
            {
                return;
            }

            var paths = items.OfType<StorageFile>().Select(file => file.Path).ToList();
            var reject = MeshMaterialCatalog.DropRejectReason(paths);
            if (reject is not null)
            {
                ShowNotice(reject);
                return;
            }

            await AssignAsync(slot, paths[0], epoch, assetId);
        }
        catch (Exception ex)
        {
            ShowNotice("Couldn't use that drop");
            Helpers.ErrorReporter.LogOnly("mesh-materials", ex);
        }
    }

    private async Task AssignAsync(MeshMaterialSlotView slot, string path, int epoch, string assetId)
    {
        if (!StillCurrent(epoch, assetId))
        {
            return;
        }

        if (CloudFile.IsOnlineOnly(path))
        {
            ShowNotice("Download to use · online-only");
            return;
        }

        if (!MeshMaterialCatalog.IsImagePath(path) || !File.Exists(path))
        {
            ShowNotice("Only image files can be used as textures");
            return;
        }

        await AppServices.Catalog.SetMeshMaterialOverrideAsync(
            assetId,
            slot.Slot.SlotKey,
            MeshMaterialCatalog.ChannelKey(slot.Slot.Channel),
            path);
        if (!StillCurrent(epoch, assetId) || _mesh is null)
        {
            return;
        }

        if (!_mesh.ApplyMaterialTexture(slot.Slot.MaterialIndex, (int)slot.Slot.Channel, path)
            && slot.Slot.Channel == MeshMaterialChannel.BaseColor)
        {
            ShowNotice("Couldn't read that texture");
        }

        await ReloadAsync();
    }

    private bool TryCapture(out int epoch, out string assetId)
    {
        epoch = _mesh?.LoadEpoch ?? 0;
        assetId = _assetId ?? "";
        return _mesh is not null && StillCurrent(epoch, assetId);
    }

    private bool StillCurrent(int epoch, string? assetId) =>
        _mesh is not null
        && MeshMaterialCatalog.ApplyStillCurrent(
            epoch,
            _mesh.LoadEpoch,
            assetId,
            _mesh.AssetId,
            _mesh.NativeHost != 0,
            _mesh.AttachedEpoch)
        && string.Equals(assetId, _assetId, StringComparison.Ordinal);

    private void ShowNotice(string message)
    {
        TxtMaterialsNotice.Text = message;
        TxtMaterialsNotice.Visibility = Visibility.Visible;
        Notify?.Invoke(message);
    }

    private static MeshMaterialSlotView? SlotFrom(object sender) =>
        (sender as FrameworkElement)?.Tag as MeshMaterialSlotView
        ?? ((sender as MenuFlyoutItem)?.Tag as MeshMaterialSlotView);

    private void MeshMaterialsPanel_Loaded(object sender, RoutedEventArgs e)
    {
    }

    private void MeshMaterialsPanel_Unloaded(object sender, RoutedEventArgs e)
    {
        _mesh = null;
    }
}
