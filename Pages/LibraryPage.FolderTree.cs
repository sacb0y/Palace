using System.Collections.Specialized;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Palace.Helpers;
using Palace.Models;
using Palace.Services;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;

namespace Palace.Pages;

/// <summary>Library page: folder tree menu, inline folder name editor, and dragging tiles onto folders.</summary>
public sealed partial class LibraryPage
{
    private const int FolderEditSettleMs = 450;

    private FolderNode? _folderEditActive;
    private long _folderEditOpenedAtMs;
    private bool _folderEditDirty;
    private string _folderEditInitialText = string.Empty;
    private bool _folderEditSettleReclaimed;

    private bool _lastPressWasMouse = true;
    private bool _lastPressWasTouch;
    /// <summary>Touch long-press is select — suppress the ItemContainer context flyout.</summary>
    private bool _suppressTouchContextFlyout;

    public static IRelayCommand<FolderNode?> GetNewFolderCommand() => AppServices.Library.NewFolderCommand;

    public static IRelayCommand<FolderNode?> GetRenameFolderCommand() => AppServices.Library.RenameFolderCommand;

    public static IRelayCommand<FolderNode?> GetDeleteFolderCommand() => AppServices.Library.DeleteFolderCommand;

    public static IRelayCommand<FolderNode?> GetShowFolderInExplorerCommand() => AppServices.Library.ShowFolderInExplorerCommand;

    /// <summary>Ctrl+Shift+Del: Delete rejected (outside text boxes).</summary>
    private bool TryHandleDeleteRejectedKey(KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Delete
            || !IsKeyDown(VirtualKey.Control)
            || !IsKeyDown(VirtualKey.Shift)
            || IsKeyDown(VirtualKey.Menu)
            || FocusIsTextInput(e.OriginalSource))
        {
            return false;
        }

        if (!ViewModel.ShowDeleteRejectedToolbar
            || !ViewModel.DeleteRejectedFromToolbarCommand.CanExecute(null))
        {
            return false;
        }

        ViewModel.DeleteRejectedFromToolbarCommand.Execute(null);
        return true;
    }

    /// <summary>Ctrl+Shift+N: new folder in the selected folder (outside text boxes).</summary>
    private bool TryHandleNewFolderKey(KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.N
            || !IsKeyDown(VirtualKey.Control)
            || !IsKeyDown(VirtualKey.Shift)
            || IsKeyDown(VirtualKey.Menu)
            || ViewModel.IsGalleryOverlayOpen
            || FocusIsTextInput(e.OriginalSource))
        {
            return false;
        }

        ViewModel.NewFolderCommand.Execute(null);
        return true;
    }

    /// <summary>F2 renames and Delete removes (empty) the focused tree folder.</summary>
    private bool TryHandleTreeFolderKey(KeyRoutedEventArgs e)
    {
        if (e.Key is not (VirtualKey.F2 or VirtualKey.Delete)
            || e.OriginalSource is not TreeViewItem container
            || IsKeyDown(VirtualKey.Control)
            || IsKeyDown(VirtualKey.Menu))
        {
            return false;
        }

        var node = NodeOf(container) ?? TreFolders.ItemFromContainer(container) as FolderNode;
        if (node is null || node.IsEditing)
        {
            return false;
        }

        if (e.Key == VirtualKey.F2)
        {
            ViewModel.RenameFolderCommand.Execute(node);
        }
        else
        {
            ViewModel.DeleteFolderCommand.Execute(node);
        }

        return true;
    }

    private void FolderMenu_Opening(object sender, object e)
    {
        if (sender is not MenuFlyout flyout
            || (NodeOf(flyout.Target) ?? TreFolders.ItemFromContainer(flyout.Target) as FolderNode) is not { } node)
        {
            return;
        }

        foreach (var item in flyout.Items.OfType<MenuFlyoutItem>())
        {
            switch (Microsoft.UI.Xaml.Automation.AutomationProperties.GetAutomationId(item))
            {
                case "MnuNewSubfolder":
                    item.IsEnabled = ViewModel.CanAddFolderIn(node);
                    break;
                case "MnuRenameFolder":
                    item.IsEnabled = ViewModel.CanEditFolder(node);
                    break;
                case "MnuDeleteFolder":
                    item.IsEnabled = ViewModel.CanDeleteFolder(node);
                    break;
                case "MnuFolderInExplorer":
                    item.IsEnabled = !node.IsPending;
                    break;
            }
        }
    }

    private void FolderEditor_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox box)
        {
            if (NodeOf(box) is { } node)
            {
                _folderEditActive = node;
                _folderEditOpenedAtMs = Environment.TickCount64;
                _folderEditInitialText = node.EditName ?? string.Empty;
                _folderEditDirty = false;
                _folderEditSettleReclaimed = false;
            }

            FocusEditorSoon(box);
        }
    }

    private void FolderEditor_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is TextBox box && NodeOf(box) is { } node && ReferenceEquals(node, _folderEditActive))
        {
            _folderEditDirty = FolderTreeEditGate.IsInlineEditDirty(box.Text, _folderEditInitialText);
        }
    }

    private void ClearFolderEditSession()
    {
        _folderEditActive = null;
        _folderEditDirty = false;
        _folderEditInitialText = string.Empty;
        _folderEditOpenedAtMs = 0;
        _folderEditSettleReclaimed = false;
    }

    private bool IsWithinFolderEditSettleWindow(FolderNode node) =>
        ReferenceEquals(node, _folderEditActive)
        && Environment.TickCount64 - _folderEditOpenedAtMs < FolderEditSettleMs;

    /// <summary>After the TreeView finishes its own focus work for the new row.</summary>
    private void FocusEditorSoon(TextBox box) =>
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            if (box.XamlRoot is not null && NodeOf(box) is { IsEditing: true })
            {
                box.Focus(FocusState.Programmatic);
                box.SelectAll();
            }
        });

    private static bool IsAncestorOf(DependencyObject candidate, DependencyObject element)
    {
        for (var current = VisualTreeHelper.GetParent(element); current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (ReferenceEquals(current, candidate))
            {
                return true;
            }
        }

        return false;
    }

    private async void FolderEditor_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (sender is not TextBox box || NodeOf(box) is not { } node)
        {
            return;
        }

        if (e.Key == VirtualKey.Escape)
        {
            e.Handled = true;
            ClearFolderEditSession();
            ViewModel.CancelFolderEdit(node);
            TreFolders.Focus(FocusState.Programmatic);
        }
        else if (e.Key == VirtualKey.Enter)
        {
            e.Handled = true;
            var text = box.Text;
            await ErrorReporter.RunAsync("Folder name", ViewModel.Notify, async () =>
            {
                if (await ViewModel.CommitFolderEditAsync(node, text, keepOpenOnError: true))
                {
                    ClearFolderEditSession();
                    TreFolders.Focus(FocusState.Programmatic);
                }
            });
        }
    }

    private void TreFolders_Expanding(TreeView sender, TreeViewExpandingEventArgs args)
    {
        if (args.Item is FolderNode node)
        {
            ViewModel.NoteFolderExpanded(node, true);
        }
    }

    private bool _treeSyncHooked;
    private bool _treeSyncQueued;
    private int _treeSyncPasses;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _treeSyncLate;

    private void HookFolderTreeExpansion()
    {
        if (!_treeSyncHooked)
        {
            ViewModel.FolderTree.CollectionChanged += FolderTree_CollectionChanged;
            _treeSyncHooked = true;
        }

        StartTreeExpansionSync();
    }

    private void UnhookFolderTreeExpansion()
    {
        if (_treeSyncHooked)
        {
            ViewModel.FolderTree.CollectionChanged -= FolderTree_CollectionChanged;
            _treeSyncHooked = false;
        }

        _treeSyncLate?.Stop();
    }

    private void FolderTree_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => StartTreeExpansionSync();

    /// <summary>
    /// The TreeView (ItemsSource mode) keeps expansion on its own <see cref="TreeViewNode"/>. After a
    /// rebuild it recycles containers: one that was already expanded sees no change when x:Bind sets
    /// IsExpanded = true for the new item, so the new node stays collapsed (the tree came back closed
    /// after every scan, sort or new folder). Copy <see cref="FolderNode.IsExpanded"/> onto the
    /// TreeView's nodes, pass by pass as children get realized, plus one late pass.
    /// </summary>
    private void StartTreeExpansionSync()
    {
        _treeSyncPasses = 0;
        QueueTreeExpansionSync();
        _treeSyncLate ??= DispatcherQueue.CreateTimer();
        _treeSyncLate.Interval = TimeSpan.FromMilliseconds(400);
        _treeSyncLate.IsRepeating = false;
        _treeSyncLate.Tick -= TreeSyncLate_Tick;
        _treeSyncLate.Tick += TreeSyncLate_Tick;
        _treeSyncLate.Stop();
        _treeSyncLate.Start();
    }

    private void TreeSyncLate_Tick(Microsoft.UI.Dispatching.DispatcherQueueTimer sender, object args)
    {
        _treeSyncPasses = 0;
        QueueTreeExpansionSync();
    }

    private void QueueTreeExpansionSync()
    {
        if (_treeSyncQueued)
        {
            return;
        }

        _treeSyncQueued = true;
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            _treeSyncQueued = false;
            if (SyncTreeExpansion(ViewModel.FolderTree) && ++_treeSyncPasses < 24)
            {
                QueueTreeExpansionSync();
            }
        });
    }

    /// <summary>True when any TreeView node was changed (its children may show on the next pass).</summary>
    private bool SyncTreeExpansion(IEnumerable<FolderNode> nodes)
    {
        var changed = false;
        foreach (var node in nodes)
        {
            if (TreFolders.ContainerFromItem(node) is not TreeViewItem container
                || TreFolders.NodeFromContainer(container) is not { } treeNode)
            {
                continue;
            }

            if (treeNode.IsExpanded != node.IsExpanded)
            {
                treeNode.IsExpanded = node.IsExpanded;
                changed = true;
            }

            if (node.IsExpanded && SyncTreeExpansion(node.Children))
            {
                changed = true;
            }
        }

        return changed;
    }

    private void TreFolders_Collapsed(TreeView sender, TreeViewCollapsedEventArgs args)
    {
        if (args.Item is FolderNode node)
        {
            ViewModel.NoteFolderExpanded(node, false);
        }
    }

    private async void FolderEditor_LostFocus(object sender, RoutedEventArgs e)
    {
        // Focus left the window (another app, a screenshot tool): keep the editor open, like Explorer.
        // Only a focus move inside Palace commits the name.
        if (sender is TextBox box
            && box.XamlRoot is { } root
            && FocusManager.GetFocusedElement(root) is { } focused
            && !ReferenceEquals(focused, box)
            && NodeOf(box) is { IsEditing: true } node)
        {
            if (focused is DependencyObject d && IsAncestorOf(d, box))
            {
                // The row's own TreeViewItem took focus (selection / realization): keep editing.
                FocusEditorSoon(box);
                return;
            }

            // Context menu close / realization: one focus reclaim during settle — then click-away cancels.
            if (node.IsPending && !_folderEditDirty)
            {
                if (IsWithinFolderEditSettleWindow(node) && !_folderEditSettleReclaimed)
                {
                    _folderEditSettleReclaimed = true;
                    FocusEditorSoon(box);
                    return;
                }

                ClearFolderEditSession();
                ViewModel.CancelFolderEdit(node);
                return;
            }

            ClearFolderEditSession();
            var text = box.Text;
            await ErrorReporter.RunAsync("Folder name", ViewModel.Notify,
                () => ViewModel.CommitFolderEditAsync(node, text, keepOpenOnError: false));
        }
    }

    private void AssetItem_DragStarting(UIElement sender, DragStartingEventArgs args)
    {
        var item = FindAssetItem(sender);
        if (item is null
            || !AssetDrag.CanStart(_lastPressWasMouse, ViewModel.IsSelectMode, item.IsSelected, item.IsFolderHeader, ViewModel.IsGalleryOverlayOpen))
        {
            args.Cancel = true;
            return;
        }

        var ids = ViewModel.DragAssetIds(item);
        if (ids.Count == 0)
        {
            args.Cancel = true;
            return;
        }

        args.AllowedOperations = DataPackageOperation.Move;
        args.Data.RequestedOperation = DataPackageOperation.Move;
        args.Data.Properties[AssetDrag.DataKey] = AssetDrag.Serialize(ids);
        args.Data.Properties.Title = ids.Count == 1 ? item.FileName : $"{ids.Count} files";
        ApplyAssetDragGhost(item, args, ids.Count);
    }

    private static FolderNode? NodeOf(object? element) =>
        element is FrameworkElement fe ? fe.DataContext as FolderNode ?? fe.Tag as FolderNode : null;

    private static FolderNode? DropNode(object sender) => NodeOf(sender);

    private void FolderItem_DragOver(object sender, DragEventArgs e)
    {
        var node = DropNode(sender);
        if (node is null
            || !ViewModel.CanDropOn(node)
            || !e.DataView.Properties.TryGetValue(AssetDrag.DataKey, out var raw))
        {
            e.AcceptedOperation = DataPackageOperation.None;
            return;
        }

        var count = AssetDrag.Parse(raw).Count;
        e.AcceptedOperation = DataPackageOperation.Move;
        e.DragUIOverride.Caption = AssetDrag.Caption(count, node.Name);
        e.DragUIOverride.IsCaptionVisible = true;
        e.DragUIOverride.IsGlyphVisible = true;
        e.Handled = true;
    }

    private async void FolderItem_Drop(object sender, DragEventArgs e)
    {
        var node = DropNode(sender);
        if (node is null
            || !ViewModel.CanDropOn(node)
            || !e.DataView.Properties.TryGetValue(AssetDrag.DataKey, out var raw))
        {
            return;
        }

        e.Handled = true;
        var ids = AssetDrag.Parse(raw);
        if (ids.Count > 0)
        {
            await ViewModel.MoveAssetIdsToAsync(ids, node.Path);
        }
    }
}
