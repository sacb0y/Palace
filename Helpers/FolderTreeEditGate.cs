namespace Palace.Helpers;

/// <summary>Inline New-folder / rename row — implemented by <c>FolderNode</c> and test doubles.</summary>
public interface IFolderTreeEditRow
{
    bool IsEditing { get; }
    bool IsPending { get; set; }
}

/// <summary>
/// WinUI-free gate for <c>ReplaceFolderTree</c>: pending placeholders and open rename editors block
/// background rebuilds until commit settles.
/// </summary>
public static class FolderTreeEditGate
{
    /// <summary>True when any row is editing or a diskless New-folder placeholder is still open.</summary>
    public static bool HasEditInProgress<T>(IEnumerable<T> roots, Func<T, IEnumerable<T>> children)
        where T : IFolderTreeEditRow
    {
        foreach (var node in roots)
        {
            if (node.IsEditing || node.IsPending)
            {
                return true;
            }

            if (HasEditInProgress(children(node), children))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Clear pending before disk create + tree rebuild; on failure call <see cref="RollbackPendingCreate"/>.</summary>
    public static void BeginPendingCreate(IFolderTreeEditRow node) => node.IsPending = false;

    /// <summary>Restore pending after a failed <see cref="Services.FileOpService.CreateFolderAsync"/>.</summary>
    public static void RollbackPendingCreate(IFolderTreeEditRow node) => node.IsPending = true;

    /// <summary>True when inline editor text differs from the baseline captured at Loaded (ignores TwoWay binding echo).</summary>
    public static bool IsInlineEditDirty(string? currentText, string initialText) =>
        !string.Equals(currentText ?? string.Empty, initialText, StringComparison.Ordinal);
}