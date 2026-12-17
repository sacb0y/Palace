namespace Palace.Helpers;

/// <summary>
/// Library card load into an already open gallery window.
/// Same-list models retarget the live view model; a missing id rebuilds the list.
/// A window is reused only while it is showing a 3D model.
/// </summary>
public static class GalleryWindowShow
{
    public readonly record struct Item(string Id, string FileName);

    public enum Plan
    {
        Retarget,
        Rebuild
    }

    public sealed class Chrome
    {
        public required IReadOnlyList<Item> Items { get; set; }
        public string? CurrentId { get; set; }
        public string Title { get; set; } = "";
        public string PositionLabel { get; set; } = "";
        public bool BindingsUpdated { get; set; }
        public bool PreviousViewModelReleased { get; set; }
    }

    public static bool CanReuseWindow(bool windowShowsMesh) => windowShowsMesh;

    public static int IndexOfReusableMeshWindow(IReadOnlyList<bool> windowShowsMesh)
    {
        for (var i = 0; i < windowShowsMesh.Count; i++)
        {
            if (CanReuseWindow(windowShowsMesh[i]))
            {
                return i;
            }
        }

        return -1;
    }

    public static Plan PlanLoad(IReadOnlyList<Item> windowItems, string targetId) =>
        IndexOf(windowItems, targetId) >= 0 ? Plan.Retarget : Plan.Rebuild;

    public static bool ShouldRetarget(bool windowContainsTarget) => windowContainsTarget;

    /// <summary>
    /// Chrome after the card loads <paramref name="targetId"/> into a window that
    /// was showing another model. Retarget keeps the window list. Rebuild takes
    /// the library snapshot and marks the previous view model released.
    /// </summary>
    public static Chrome LoadFromLibrary(Chrome window, IReadOnlyList<Item> librarySnapshot, string targetId)
    {
        var retarget = PlanLoad(window.Items, targetId) == Plan.Retarget;
        var items = retarget ? window.Items : librarySnapshot;
        var next = new Chrome
        {
            Items = items,
            CurrentId = targetId,
            BindingsUpdated = !retarget,
            PreviousViewModelReleased = !retarget
        };
        Apply(next);
        return next;
    }

    public static void Apply(Chrome chrome)
    {
        var index = IndexOf(chrome.Items, chrome.CurrentId);
        if (index < 0)
        {
            chrome.Title = "";
            chrome.PositionLabel = "0 / 0";
            chrome.CurrentId = null;
            return;
        }

        chrome.Title = chrome.Items[index].FileName;
        chrome.PositionLabel = $"{index + 1} / {chrome.Items.Count}";
    }

    private static int IndexOf(IReadOnlyList<Item> items, string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return -1;
        }

        for (var i = 0; i < items.Count; i++)
        {
            if (string.Equals(items[i].Id, id, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }
}
