using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

/// <summary>
/// Pending New-folder / inline rename must block <c>ReplaceFolderTree</c> until commit settles.
/// </summary>
public sealed class FolderTreeEditGateTests
{
    private sealed class Row : IFolderTreeEditRow
    {
        public bool IsEditing { get; set; }
        public bool IsPending { get; set; }
        public List<Row> Children { get; } = [];
    }

    [Fact]
    public void Successful_pending_create_clears_gate_so_replace_is_allowed()
    {
        var pending = new Row { IsPending = true, IsEditing = false };
        var root = new Row { Children = { pending } };

        Assert.True(FolderTreeEditGate.HasEditInProgress([root], n => n.Children));

        FolderTreeEditGate.BeginPendingCreate(pending);

        Assert.False(pending.IsPending);
        Assert.False(FolderTreeEditGate.HasEditInProgress([root], n => n.Children));
    }

    [Fact]
    public void Active_inline_edit_still_blocks_background_refresh()
    {
        var editing = new Row { IsEditing = true, IsPending = false };
        var root = new Row { Children = { editing } };

        Assert.True(FolderTreeEditGate.HasEditInProgress([root], n => n.Children));
    }

    [Fact]
    public void Failed_pending_create_restores_pending_flag()
    {
        var pending = new Row { IsPending = true, IsEditing = false };
        var root = new Row { Children = { pending } };

        FolderTreeEditGate.BeginPendingCreate(pending);
        Assert.False(FolderTreeEditGate.HasEditInProgress([root], n => n.Children));

        FolderTreeEditGate.RollbackPendingCreate(pending);

        Assert.True(pending.IsPending);
        Assert.True(FolderTreeEditGate.HasEditInProgress([root], n => n.Children));
    }
}