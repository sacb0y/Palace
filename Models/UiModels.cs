using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml.Media;
using Palace.Helpers;

namespace Palace.Models;

public sealed partial class FolderNode : ObservableObject, IFolderTreeEditRow
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AutomationName))]
    [NotifyPropertyChangedFor(nameof(IsRejectedFolder))]
    [NotifyPropertyChangedFor(nameof(ShowNeutralCount))]
    [NotifyPropertyChangedFor(nameof(ShowRejectedCount))]
    public partial string Name { get; set; } = "";

    public string Path { get; set; } = "";
    public string? SourceFolderId { get; set; }

    /// <summary>Watched source root: cannot be renamed or deleted.</summary>
    public bool IsRoot { get; set; }

    /// <summary>Assets in this folder and its sub-folders.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CountText))]
    [NotifyPropertyChangedFor(nameof(AutomationName))]
    public partial int AssetCount { get; set; }

    public DateTime Modified { get; set; }

    [ObservableProperty]
    public partial bool IsExpanded { get; set; } = true;

    /// <summary>True when this node is the Library folder selection (count pill).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowNeutralCount))]
    [NotifyPropertyChangedFor(nameof(ShowRejectedCount))]
    public partial bool IsSelected { get; set; }

    /// <summary>Inline name editor shown (new folder or rename).</summary>
    [ObservableProperty]
    public partial bool IsEditing { get; set; }

    [ObservableProperty]
    public partial string EditName { get; set; } = "";

    /// <summary>A "New folder" row that is not on disk until its name is committed.</summary>
    public bool IsPending { get; set; }

    /// <summary>Always shows a count, including <c>0</c> for empty folders.</summary>
    public string CountText => FolderTreeVm.CountText(AssetCount);

    /// <summary>Leaf name is <c>_rejected</c> — pink/red folder glyph + count.</summary>
    public bool IsRejectedFolder => FolderTreeVm.IsRejectedFolderName(Name);

    /// <summary>Unselected normal folder: tertiary ThemeResource count.</summary>
    public bool ShowNeutralCount => !IsSelected && !IsRejectedFolder;

    /// <summary>Unselected <c>_rejected</c> folder: pink/red count.</summary>
    public bool ShowRejectedCount => !IsSelected && IsRejectedFolder;

    /// <summary>UIA name: includes count or "empty" so Narrator is not name-only.</summary>
    public string AutomationName => FolderTreeVm.AutomationName(Name, AssetCount);

    public ObservableCollection<FolderNode> Children { get; } = [];

    /// <summary>Screen readers (UIA) name list / picker items by ToString(); never the type name.</summary>
    public override string ToString() => AutomationName;
}

/// <summary>One row in the Move dialog / "Move to recent" menu: a folder inside a watched source.</summary>
public sealed class MoveDestinationItem
{
    public string Name { get; init; } = "";
    public string Path { get; init; } = "";
    /// <summary>"Source / Sub / Sub" so two folders with one name read apart.</summary>
    public string Display { get; init; } = "";
    public bool IsRecent { get; init; }

    public static MoveDestinationItem For(string path, IReadOnlyList<string> roots, bool isRecent = true)
    {
        var root = roots.Where(r => FolderNames.IsSameOrUnder(path, r)).OrderByDescending(r => r.Length).FirstOrDefault();
        var name = System.IO.Path.GetFileName(path.TrimEnd('\\', '/'));
        if (string.IsNullOrEmpty(name))
        {
            name = path;
        }

        var display = name;
        if (root is not null)
        {
            var rootName = System.IO.Path.GetFileName(root.TrimEnd('\\', '/'));
            var rel = System.IO.Path.GetRelativePath(root, path);
            display = rel == "."
                ? rootName
                : rootName + " / " + string.Join(" / ", rel.Split(System.IO.Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries));
        }

        return new MoveDestinationItem { Name = name, Path = path, Display = display, IsRecent = isRecent };
    }

    /// <summary>Screen readers (UIA) name list / picker items by ToString(); never the type name.</summary>
    public override string ToString() => IsRecent ? $"Recent: {Display}" : Display;
}

public sealed class PathCrumb
{
    public string Name { get; set; } = "";
    public string Path { get; set; } = "";

    /// <summary>Screen readers (UIA) name list / picker items by ToString(); never the type name.</summary>
    public override string ToString() => Name;
}

public partial class AssetItem : ObservableObject
{
    public string Id { get; set; } = "";
    public string SourceFolderId { get; set; } = "";

    [ObservableProperty]
    public partial bool IsFolderHeader { get; set; }

    public string FolderGroupTitle { get; set; } = "";
    public string FolderGroupPath { get; set; } = "";

    /// <summary>Asset count in this folder section (headers only).</summary>
    private int _folderItemCount;

    public int FolderItemCount
    {
        get => _folderItemCount;
        set
        {
            if (_folderItemCount == value)
            {
                return;
            }

            _folderItemCount = value;
            OnPropertyChanged(nameof(FolderItemCount));
            OnPropertyChanged(nameof(FolderCountText));
            OnPropertyChanged(nameof(ShowFolderCount));
        }
    }

    /// <summary>Collapsed section — header only in the display mosaic (tiles stay in ordered list).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FolderCollapseAutomationName))]
    [NotifyPropertyChangedFor(nameof(ShowFolderCount))]
    [NotifyPropertyChangedFor(nameof(ShowFullFolderHeader))]
    [NotifyPropertyChangedFor(nameof(ShowMiniFolderHeader))]
    public partial bool IsFolderCollapsed { get; set; }

    /// <summary>Packed side-by-side section: mini 22px label instead of full sticky header.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowFullFolderHeader))]
    [NotifyPropertyChangedFor(nameof(ShowMiniFolderHeader))]
    public partial bool IsPacked { get; set; }

    public bool ShowFullFolderHeader => IsFolderHeader && !IsPacked;

    public bool ShowMiniFolderHeader => IsFolderHeader && IsPacked;

    public string MosaicTag => FolderGroups.MosaicTag(IsFolderHeader, Id, FolderGroupPath);

    public string FolderGroupAutomationId =>
        "TxtFolderGroup_" + string.Concat((FolderGroupTitle ?? "").Where(char.IsLetterOrDigit));

    public string FolderCountAutomationId =>
        "TxtFolderCount_" + string.Concat((FolderGroupTitle ?? "").Where(char.IsLetterOrDigit));

    public string FolderCountText => FolderItemCount > 0 ? FolderItemCount.ToString() : "";

    public bool ShowFolderCount => IsFolderHeader && FolderItemCount > 0;

    public string FolderCollapseAutomationName =>
        IsFolderCollapsed ? "Expand section" : "Collapse section";

    public string MosaicItemName =>
        IsFolderHeader
            ? (string.IsNullOrEmpty(FolderGroupTitle) ? FileName : FolderGroupTitle)
            : FileName;

    [ObservableProperty]
    public partial string FileName { get; set; } = "";

    [ObservableProperty]
    public partial string Path { get; set; } = "";

    public string? ContentHash { get; set; }

    [ObservableProperty]
    public partial string? ThumbPath { get; set; }

    [ObservableProperty]
    public partial ImageSource? ThumbImage { get; set; }

    public bool ThumbLoadStarted { get; set; }

    [ObservableProperty]
    public partial AssetKind Kind { get; set; }

    [ObservableProperty]
    public partial bool IsOrphan { get; set; }

    [ObservableProperty]
    public partial string? Model { get; set; }

    [ObservableProperty]
    public partial string? Prompt { get; set; }

    [ObservableProperty]
    public partial string? OrganizeError { get; set; }

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    public int? Width { get; set; }

    public int? Height { get; set; }

    public long? FileSize { get; set; }

    /// <summary>Catalog flag: Palace could not decode the file at scan time (no resolution shown).</summary>
    public bool Undecodable { get; set; }

    [ObservableProperty]
    public partial bool IsOnlineOnly { get; set; }

    [ObservableProperty]
    public partial string? CloudItemId { get; set; }

    [ObservableProperty]
    public partial bool IsCloudBacked { get; set; }

    [ObservableProperty]
    public partial bool IsHdr { get; set; }

    public bool HasThumbnail => !string.IsNullOrEmpty(ThumbPath);

    public bool ShowCloudTile =>
        GalleryMedia.ShowPlaceholderTile(IsOnlineOnly, IsOrphan, ThumbImage is not null);

    public bool ShowCloudBadge =>
        GalleryMedia.ShowCloudBadge(
            IsFolderHeader,
            IsOrphan,
            IsOnlineOnly,
            !string.IsNullOrEmpty(CloudItemId),
            IsCloudBacked);

    public bool ShowVideoBadge =>
        GalleryMedia.ShowVideoBadge(IsFolderHeader, IsOrphan, Kind);

    public bool ShowGifBadge =>
        GalleryMedia.ShowGifBadge(IsFolderHeader, IsOrphan, Kind);

    public bool ShowModel3DBadge =>
        GalleryMedia.ShowModel3DBadge(IsFolderHeader, IsOrphan, Kind);

    public bool ShowHdrBadge =>
        GalleryMedia.ShowHdrBadge(IsFolderHeader, IsOrphan, Path, IsHdr);

    public string CloudBadgeAutomationId => GalleryMedia.CloudBadgeAutomationId(Id);

    public string VideoBadgeAutomationId => GalleryMedia.VideoBadgeAutomationId(Id);

    public string GifBadgeAutomationId => GalleryMedia.GifBadgeAutomationId(Id);

    public string Model3DBadgeAutomationId => GalleryMedia.Model3DBadgeAutomationId(Id);

    public string HdrBadgeAutomationId => GalleryMedia.HdrBadgeAutomationId(Id);

    private void NotifyMosaicBadges()
    {
        OnPropertyChanged(nameof(ShowCloudBadge));
        OnPropertyChanged(nameof(ShowVideoBadge));
        OnPropertyChanged(nameof(ShowGifBadge));
        OnPropertyChanged(nameof(ShowModel3DBadge));
        OnPropertyChanged(nameof(ShowHdrBadge));
    }

    partial void OnIsFolderHeaderChanged(bool value) => NotifyMosaicBadges();

    partial void OnKindChanged(AssetKind value)
    {
        OnPropertyChanged(nameof(ShowVideoBadge));
        OnPropertyChanged(nameof(ShowGifBadge));
        OnPropertyChanged(nameof(ShowModel3DBadge));
        OnPropertyChanged(nameof(AspectRatio));
        OnPropertyChanged(nameof(AspectHintWidth));
    }

    partial void OnPathChanged(string value) => OnPropertyChanged(nameof(ShowHdrBadge));

    partial void OnIsHdrChanged(bool value) => OnPropertyChanged(nameof(ShowHdrBadge));

    partial void OnIsOnlineOnlyChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowCloudTile));
        OnPropertyChanged(nameof(ShowCloudBadge));
    }

    partial void OnCloudItemIdChanged(string? value) => OnPropertyChanged(nameof(ShowCloudBadge));

    partial void OnIsCloudBackedChanged(bool value) => OnPropertyChanged(nameof(ShowCloudBadge));

    partial void OnIsOrphanChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowCloudTile));
        NotifyMosaicBadges();
    }

    partial void OnThumbImageChanged(ImageSource? value) => OnPropertyChanged(nameof(ShowCloudTile));

    partial void OnThumbPathChanged(string? value)
    {
        ThumbLoadStarted = false;
        OnPropertyChanged(nameof(HasThumbnail));
        OnPropertyChanged(nameof(ShowCloudTile));
    }

    public double AspectRatio
    {
        get
        {
            if (Width is > 0 && Height is > 0)
            {
                return (double)Width.Value / Height.Value;
            }

            return Helpers.AssetKindRegistry.DefaultAspect(Kind);
        }
    }

    public double AspectHintWidth => Math.Clamp(AspectRatio, 0.15, 6.0) * 100;

    /// <summary>Screen readers (UIA) name list / picker items by ToString(); never the type name.</summary>
    public override string ToString() => MosaicItemName;
}

public partial class AssignedTagItem : ObservableObject
{
    public string TagId { get; set; } = "";

    [ObservableProperty]
    public partial string TagName { get; set; } = "";

    [ObservableProperty]
    public partial string Display { get; set; } = "";

    /// <summary>Manual / Implied / Mixed / … — tooltip and automation only, not chip face text.</summary>
    [ObservableProperty]
    public partial string SourceLabel { get; set; } = "";

    [ObservableProperty]
    public partial TagSource Source { get; set; }

    [ObservableProperty]
    public partial string? EffectiveColor { get; set; }

    [ObservableProperty]
    public partial string CountLabel { get; set; } = "";

    [ObservableProperty]
    public partial bool IsPartial { get; set; }

    /// <summary>How many selected files carry this tag (k in k/n). Full apply = selection total.</summary>
    [ObservableProperty]
    public partial int AppliedCount { get; set; }

    [ObservableProperty]
    public partial int SelectionTotal { get; set; }

    /// <summary>
    /// Asset ids in the current selection that carry this tag — for Remove-from-all union count.
    /// </summary>
    public IReadOnlyList<string> AssetIds { get; set; } = [];

    /// <summary>T2: chip selected for Remove from all (accent fill).</summary>
    [ObservableProperty]
    public partial bool IsChipSelected { get; set; }

    /// <summary>T8: nearest applied tag that implies this (tooltip + it-01 menu header).</summary>
    [ObservableProperty]
    public partial string? NearestImpliedByName { get; set; }

    /// <summary>T8 / it-01: nearest source tag id for Edit implication rule…</summary>
    public string? NearestImpliedById { get; set; }

    /// <summary>T8: applied chip that is also reached by implication.</summary>
    [ObservableProperty]
    public partial bool IsAlsoImplied { get; set; }

    /// <summary>T8: alias names for tooltip ("also: scenery, vista").</summary>
    public IReadOnlyList<string> AliasNames { get; set; } = [];

    /// <summary>pt-01b green outline after Accept from prompt (fades on next preview).</summary>
    [ObservableProperty]
    public partial bool IsRecentlyCreated { get; set; }

    /// <summary>Dot color: group inherit, else slate for ungrouped.</summary>
    public string DotColor => Helpers.TagAddInput.DotColor(EffectiveColor, isNew: false);

    public bool ShowRemove => Source != TagSource.Implied;

    public bool IsImpliedOnly => Source == TagSource.Implied;

    /// <summary>Leading link glyph on implied-only chips.</summary>
    public bool ShowImpliedLink => IsImpliedOnly;

    /// <summary>Trailing link glyph when applied and also implied.</summary>
    public bool ShowAlsoImpliedLink => ShowRemove && IsAlsoImplied;

    /// <summary>Leading ✓ when the tag is on every selected file (multi-select).</summary>
    public bool ShowOnAllCheck =>
        ShowRemove && !IsPartial && SelectionTotal > 1;

    /// <summary>
    /// Preview assigned chips: Partial when k/n; Off when fully applied (Manual fill via
    /// ShowRemove — not filter On accent). Chip select uses <see cref="IsChipSelected"/>.
    /// </summary>
    public Helpers.TagChipApplyState ApplyState =>
        Helpers.TagChipVisual.Resolve(IsPartial, isOn: false);

    public string RemoveAutomationName => $"Remove {TagName}";

    public string RemoveAutomationId =>
        "BtnRemoveTag_" + string.Concat((TagName ?? "").Where(char.IsLetterOrDigit));

    public string ChipAutomationName
    {
        get
        {
            var parts = new List<string> { TagName };
            if (IsPartial && !string.IsNullOrWhiteSpace(CountLabel))
            {
                parts.Add($"on {CountLabel}");
            }

            if (IsImpliedOnly && !string.IsNullOrWhiteSpace(NearestImpliedByName))
            {
                parts.Add($"implied by {NearestImpliedByName}");
            }
            else if (IsAlsoImplied && !string.IsNullOrWhiteSpace(NearestImpliedByName))
            {
                parts.Add($"also implied by {NearestImpliedByName}");
            }
            else if (!string.IsNullOrWhiteSpace(SourceLabel))
            {
                parts.Add(SourceLabel.ToLowerInvariant());
            }

            return string.Join(", ", parts);
        }
    }

    /// <summary>T8 chip tooltip — nearest imply / also-implied / aliases / remove.</summary>
    public string ChipTooltip => Helpers.AssignedTagChrome.ChipTooltip(
        Source,
        IsAlsoImplied,
        NearestImpliedByName,
        AliasNames,
        IsPartial,
        CountLabel,
        TagName);

    public double ChromeOpacity => Helpers.AssignedTagChrome.Opacity(IsPartial, Source);

    partial void OnSourceLabelChanged(string value)
    {
        OnPropertyChanged(nameof(ChipAutomationName));
        OnPropertyChanged(nameof(ChipTooltip));
    }

    partial void OnTagNameChanged(string value)
    {
        OnPropertyChanged(nameof(ChipAutomationName));
        OnPropertyChanged(nameof(ChipTooltip));
    }

    partial void OnCountLabelChanged(string value) => OnPropertyChanged(nameof(ChipTooltip));

    partial void OnNearestImpliedByNameChanged(string? value)
    {
        OnPropertyChanged(nameof(ChipAutomationName));
        OnPropertyChanged(nameof(ChipTooltip));
    }

    partial void OnIsAlsoImpliedChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowAlsoImpliedLink));
        OnPropertyChanged(nameof(ChipAutomationName));
        OnPropertyChanged(nameof(ChipTooltip));
    }

    partial void OnSourceChanged(TagSource value)
    {
        OnPropertyChanged(nameof(ChromeOpacity));
        OnPropertyChanged(nameof(ShowRemove));
        OnPropertyChanged(nameof(IsImpliedOnly));
        OnPropertyChanged(nameof(ShowImpliedLink));
        OnPropertyChanged(nameof(ShowAlsoImpliedLink));
        OnPropertyChanged(nameof(ShowOnAllCheck));
        OnPropertyChanged(nameof(ApplyState));
        OnPropertyChanged(nameof(ChipTooltip));
        OnPropertyChanged(nameof(ChipAutomationName));
    }

    partial void OnIsPartialChanged(bool value)
    {
        OnPropertyChanged(nameof(ChromeOpacity));
        OnPropertyChanged(nameof(ShowOnAllCheck));
        OnPropertyChanged(nameof(ApplyState));
        OnPropertyChanged(nameof(ChipTooltip));
    }

    partial void OnSelectionTotalChanged(int value) => OnPropertyChanged(nameof(ShowOnAllCheck));

    partial void OnEffectiveColorChanged(string? value) => OnPropertyChanged(nameof(DotColor));

    /// <summary>Screen readers (UIA) name list / picker items by ToString(); never the type name.</summary>
    public override string ToString() => ChipAutomationName;
}

/// <summary>T2 pending chip inside the Add tags box (existing / + new / alias › ideal).</summary>
public partial class PendingTagChip : ObservableObject
{
    /// <summary>Name the user typed or pasted (alias name when resolving).</summary>
    public string TypedName { get; set; } = "";

    /// <summary>Canonical / created name shown on the chip face.</summary>
    [ObservableProperty]
    public partial string DisplayName { get; set; } = "";

    /// <summary>Ideal tag id when known; null when the tag will be created.</summary>
    public string? TagId { get; set; }

    [ObservableProperty]
    public partial string? AliasName { get; set; }

    [ObservableProperty]
    public partial string? EffectiveColor { get; set; }

    [ObservableProperty]
    public partial bool IsNew { get; set; }

    public bool IsAlias => !string.IsNullOrWhiteSpace(AliasName);

    public string FaceLabel =>
        IsAlias
            ? Helpers.TagAddInput.AliasFace(AliasName!, DisplayName)
            : DisplayName;

    public string DotColor => Helpers.TagAddInput.DotColor(EffectiveColor, IsNew);

    public string RemoveAutomationName => $"Remove pending {FaceLabel}";

    public string AutomationId =>
        "BtnPendingTag_" + string.Concat((TypedName ?? "").Where(char.IsLetterOrDigit));

    partial void OnDisplayNameChanged(string value) => OnPropertyChanged(nameof(FaceLabel));

    partial void OnAliasNameChanged(string? value)
    {
        OnPropertyChanged(nameof(IsAlias));
        OnPropertyChanged(nameof(FaceLabel));
    }

    partial void OnEffectiveColorChanged(string? value) => OnPropertyChanged(nameof(DotColor));

    partial void OnIsNewChanged(bool value) => OnPropertyChanged(nameof(DotColor));

    public override string ToString() => FaceLabel;
}

/// <summary>Row in the T2 Remove tags… dialog.</summary>
public partial class RemovableTagPick : ObservableObject
{
    public string TagId { get; set; } = "";

    [ObservableProperty]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    public partial string? EffectiveColor { get; set; }

    [ObservableProperty]
    public partial int AppliedCount { get; set; }

    [ObservableProperty]
    public partial int SelectionTotal { get; set; }

    [ObservableProperty]
    public partial bool IsChecked { get; set; }

    public string CountLabel =>
        SelectionTotal > 0 ? $"{AppliedCount} of {SelectionTotal}" : $"{AppliedCount}";

    public string DotColor => Helpers.TagAddInput.DotColor(EffectiveColor, isNew: false);

    public double Prevalence =>
        SelectionTotal <= 0 ? 0 : Math.Clamp((double)AppliedCount / SelectionTotal, 0, 1);

    /// <summary>t2-04b usage bar fill width (DIP) for the Remove tags flyout.</summary>
    public double UsageBarWidth =>
        Helpers.TagRemoveFlyout.UsageBarFillWidth(Prevalence);

    partial void OnAppliedCountChanged(int value)
    {
        OnPropertyChanged(nameof(CountLabel));
        OnPropertyChanged(nameof(Prevalence));
        OnPropertyChanged(nameof(UsageBarWidth));
    }

    partial void OnSelectionTotalChanged(int value)
    {
        OnPropertyChanged(nameof(CountLabel));
        OnPropertyChanged(nameof(Prevalence));
        OnPropertyChanged(nameof(UsageBarWidth));
    }

    partial void OnEffectiveColorChanged(string? value) => OnPropertyChanged(nameof(DotColor));

    public override string ToString() => Name;
}

public partial class OrganizePreviewItem : ObservableObject
{
    public string AssetId { get; set; } = "";

    [ObservableProperty]
    public partial string FileName { get; set; } = "";

    [ObservableProperty]
    public partial string OldPath { get; set; } = "";

    [ObservableProperty]
    public partial string NewPath { get; set; } = "";

    [ObservableProperty]
    public partial string Status { get; set; } = "";

    [ObservableProperty]
    public partial string Note { get; set; } = "";

    /// <summary>Screen readers (UIA) name list / picker items by ToString(); never the type name.</summary>
    public override string ToString() => FileName;
}

public partial class SourceFolderItem : ObservableObject
{
    public string Id { get; set; } = "";

    [ObservableProperty]
    public partial string Path { get; set; } = "";

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    [ObservableProperty]
    public partial bool AutoOrganizeNewFiles { get; set; }

    [ObservableProperty]
    public partial string FolderTemplate { get; set; } = "{Character}/{tags:2}";

    [ObservableProperty]
    public partial string FileTemplate { get; set; } = "{Character}-{tags}.{ext}";

    [ObservableProperty]
    public partial string DestinationPolicy { get; set; } = nameof(Models.DestinationPolicy.InSource);

    /// <summary>Settings picker index for <see cref="DestinationPolicy"/> (friendly labels, stored name). -1 is ignored.</summary>
    public int DestinationPolicyIndex
    {
        get => DestinationPolicyChoice.IndexOf(DestinationPolicy);
        set
        {
            if (DestinationPolicyChoice.NameAt(value) is { } name)
            {
                DestinationPolicy = name;
            }
        }
    }

    partial void OnDestinationPolicyChanged(string value) => OnPropertyChanged(nameof(DestinationPolicyIndex));

    [ObservableProperty]
    public partial string? DestinationPath { get; set; }

    [ObservableProperty]
    public partial string Kind { get; set; } = nameof(Models.SourceKind.Local);

    public string? CloudAccountId { get; set; }

    public string? CloudRootItemId { get; set; }

    /// <summary>Stable AutomationId fragment from <see cref="Id"/> (no spaces).</summary>
    public string AutomationKey =>
        string.IsNullOrWhiteSpace(Id)
            ? "unknown"
            : Id.Replace('-', '_');

    public string CardAutomationId => "CardSource_" + AutomationKey;

    public string OpenAutomationId => "BtnOpenSource_" + AutomationKey;

    public string RemoveAutomationId => "BtnRemoveSource_" + AutomationKey;

    public string SelectAutomationId => "BtnSelectSource_" + AutomationKey;

    public string OpenAutomationName => "Open " + Path;

    public string RemoveAutomationName => "Remove " + Path;

    public string SelectAutomationName => "Select " + Path;

    public string KindCaption => Kind switch
    {
        nameof(Models.SourceKind.OneDrive) => "OneDrive",
        nameof(Models.SourceKind.Dropbox) => "Dropbox",
        _ => "Local"
    };

    /// <summary>Screen readers (UIA) name list / picker items by ToString(); never the type name.</summary>
    public override string ToString() => Path;
}

public partial class RoomSection : ObservableObject
{
    public string Title { get; set; } = "Pins";
    public ObservableCollection<AssetItem> Items { get; } = [];

    /// <summary>Screen readers (UIA) name list / picker items by ToString(); never the type name.</summary>
    public override string ToString() => Title;
}

public sealed class TagPickItem
{
    public string TagId { get; set; } = "";
    public string Name { get; set; } = "";
    public string Display { get; set; } = "";
    public string? EffectiveColor { get; set; }

    /// <summary>Group (parent) name shown on the right of a t2-02 suggestion row.</summary>
    public string GroupName { get; set; } = "";

    /// <summary>Catalog AssetTag use count for the suggestion row (ideal when alias).</summary>
    public int UseCount { get; set; }

    /// <summary>Text before the bold match span (t2-02).</summary>
    public string MatchBefore { get; set; } = "";

    /// <summary>Bold matched substring (t2-02).</summary>
    public string MatchText { get; set; } = "";

    /// <summary>Text after the bold match span (t2-02).</summary>
    public string MatchAfter { get; set; } = "";

    /// <summary>True when this hit is an alias of another tag.</summary>
    public bool IsAliasHit { get; set; }

    /// <summary>Canonical name after › when <see cref="IsAliasHit"/>.</summary>
    public string AliasCanonicalName { get; set; } = "";

    /// <summary>Last-row "+ Create tag …" suggestion (t2-02).</summary>
    public bool IsCreateRow { get; set; }

    /// <summary>
    /// Stable sort key for Create (`TagSuggest.CreateSuggestText`). Assign tags paints
    /// an owned ListView ordered by <see cref="Helpers.TagSuggest.WithCreateLast"/> —
    /// ASB popup ItemsSource is unused (reverses when the popup opens above).
    /// </summary>
    public string SuggestText { get; set; } = "";

    public string UseCountText => UseCount > 0 ? UseCount.ToString(System.Globalization.CultureInfo.InvariantCulture) : "";

    /// <summary>Screen readers (UIA) name list / picker items by ToString(); never the type name.</summary>
    public override string ToString() => string.IsNullOrEmpty(Display) ? Name : Display;
}

public partial class TagChipItem : ObservableObject
{
    public string TagId { get; set; } = "";

    [ObservableProperty]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    public partial string? EffectiveColor { get; set; }

    [ObservableProperty]
    public partial bool IsStarred { get; set; }

    [ObservableProperty]
    public partial bool IsAssigned { get; set; }

    [ObservableProperty]
    public partial bool IsPartial { get; set; }

    [ObservableProperty]
    public partial bool IsFilterSelected { get; set; }

    /// <summary>t2-03b green outline until the next Tags refresh.</summary>
    [ObservableProperty]
    public partial bool IsRecentlyCreated { get; set; }

    /// <summary>Board multi-select (Ctrl/Shift + drag payload). Accent outline on chip.</summary>
    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>dg-01a/b: dim source chips while their drag ghost is in flight.</summary>
    [ObservableProperty]
    public partial bool IsDragSource { get; set; }

    /// <summary>Optional trailing use count on board chips (t2-03b).</summary>
    [ObservableProperty]
    public partial string? CountBadge { get; set; }

    /// <summary>t8-01 group-row file count (implied-inclusive).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FileCountText))]
    public partial int FileCount { get; set; }

    /// <summary>Trailing count face for Library tag rows (empty when 0).</summary>
    public string FileCountText => Helpers.TagBrowseCounts.Face(FileCount);

    /// <summary>Multi-select assign flyout: how many of the selection already have this tag.</summary>
    [ObservableProperty]
    public partial int PartialCount { get; set; }

    [ObservableProperty]
    public partial int SelectionTotal { get; set; }

    public string? ParentGroupId { get; set; }

    public string? ImmediateParentId { get; set; }

    public string? BoardKey { get; set; }

    public bool CanRemoveFromGroup =>
        !string.IsNullOrEmpty(ImmediateParentId) || !string.IsNullOrEmpty(ParentGroupId);

    public string AutomationPrefix { get; set; } = "BtnTagChip_";

    public string AutomationId =>
        AutomationPrefix + string.Concat((Name ?? "").Where(char.IsLetterOrDigit));

    public bool HasColor => Helpers.TagColor.HasColor(EffectiveColor);

    /// <summary>Tri-state for assign flyout CheckBox: true / false / null (partial).</summary>
    public bool? CheckState =>
        IsPartial ? null : IsAssigned;

    public string PartialLabel =>
        IsPartial && SelectionTotal > 0 ? $"{PartialCount} of {SelectionTotal}" : "";

    public string AssignTooltip =>
        Helpers.TagChipVisual.AssignTooltip(
            Helpers.TagChipVisual.Resolve(IsPartial, IsAssigned),
            Name,
            PartialCount,
            SelectionTotal);

    /// <summary>Gooey TagChip apply state for assign / filter / board chips (never a face "On" word).</summary>
    public Helpers.TagChipApplyState ApplyState =>
        Helpers.TagChipVisual.Resolve(IsPartial, IsFilterSelected || IsAssigned);

    /// <summary>Screen readers (UIA) name list / picker items by ToString(); never the type name.</summary>
    public override string ToString() => Name;

    partial void OnIsAssignedChanged(bool value)
    {
        OnPropertyChanged(nameof(CheckState));
        OnPropertyChanged(nameof(AssignTooltip));
        OnPropertyChanged(nameof(ApplyState));
    }

    partial void OnIsPartialChanged(bool value)
    {
        OnPropertyChanged(nameof(CheckState));
        OnPropertyChanged(nameof(PartialLabel));
        OnPropertyChanged(nameof(AssignTooltip));
        OnPropertyChanged(nameof(ApplyState));
    }

    partial void OnPartialCountChanged(int value)
    {
        OnPropertyChanged(nameof(PartialLabel));
        OnPropertyChanged(nameof(AssignTooltip));
    }

    partial void OnSelectionTotalChanged(int value)
    {
        OnPropertyChanged(nameof(PartialLabel));
        OnPropertyChanged(nameof(AssignTooltip));
    }

    partial void OnIsFilterSelectedChanged(bool value) =>
        OnPropertyChanged(nameof(ApplyState));

    partial void OnEffectiveColorChanged(string? value) => OnPropertyChanged(nameof(HasColor));
}

public partial class TagBoardGroup : ObservableObject
{
    public string? GroupId { get; set; }

    [ObservableProperty]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    public partial string? Color { get; set; }

    public bool IsUngrouped { get; set; }

    public TagScope? ScopeKind { get; set; }

    public string? AutomationIdOverride { get; set; }

    [ObservableProperty]
    public partial bool IsExpanded { get; set; } = true;

    public string AutomationId =>
        AutomationIdOverride
        ?? (IsUngrouped
            ? "BtnTagGroup_Ungrouped"
            : "BtnTagGroup_" + string.Concat((Name ?? "").Where(char.IsLetterOrDigit)));

    public bool IsGroupsHeader => ScopeKind == TagScope.GroupsHeader;

    /// <summary>Fixed nav row (All tags / Uncategorized / Starred / Recent / Aliases).</summary>
    public bool IsFixedView =>
        ScopeKind is TagScope.All or TagScope.Ungrouped or TagScope.Starred
            or TagScope.Recent or TagScope.Aliases;

    public bool IsAllScope => ScopeKind == TagScope.All;

    public bool IsUncategorizedScope => ScopeKind == TagScope.Ungrouped;

    public bool IsStarredScope => ScopeKind == TagScope.Starred;

    public bool IsRecentScope => ScopeKind == TagScope.Recent;

    public bool IsAliasesScope => ScopeKind == TagScope.Aliases;

    /// <summary>User group under GROUPS — round colour dot, not a fixed-view glyph.</summary>
    public bool IsUserGroupRow => !IsGroupsHeader && ScopeKind is null;

    /// <summary>dg-02 valid drop target chrome while dragging tags onto this group.</summary>
    [ObservableProperty]
    public partial bool IsDropTargetValid { get; set; }

    /// <summary>dg-03 muted refuse chrome (already / cycle).</summary>
    [ObservableProperty]
    public partial bool IsDropTargetRefuse { get; set; }

    /// <summary>
    /// Single bindable chrome token so multi-arg x:Bind helpers re-evaluate when
    /// drop flags flip mid-drag (dg-02 accent / dg-03 refuse).
    /// </summary>
    public int DropChromeRevision { get; private set; }

    /// <summary>Left accent bar: selected row or valid drop target (dg-02).</summary>
    public bool ShowAccentBar => IsExpanded || IsDropTargetValid;

    partial void OnIsDropTargetValidChanged(bool value) => NotifyDropChrome();

    partial void OnIsDropTargetRefuseChanged(bool value) => NotifyDropChrome();

    partial void OnIsExpandedChanged(bool value) => NotifyDropChrome();

    private void NotifyDropChrome()
    {
        DropChromeRevision++;
        OnPropertyChanged(nameof(DropChromeRevision));
        OnPropertyChanged(nameof(ShowAccentBar));
    }

    public bool ShowChipCount => !IsGroupsHeader;

    /// <summary>
    /// Full tag count for the group face (Library Tags may truncate <see cref="Chips"/>).
    /// Null = use <see cref="Chips"/>.Count (Tags board loads every chip).
    /// </summary>
    public int? TotalChipCount
    {
        get => _totalChipCount;
        set
        {
            if (_totalChipCount == value)
            {
                return;
            }

            _totalChipCount = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(EffectiveChipCount));
            OnPropertyChanged(nameof(CountLabel));
            OnPropertyChanged(nameof(ChipCountText));
            OnPropertyChanged(nameof(ShowMoreLabel));
            OnPropertyChanged(nameof(ShowShowMore));
            OnPropertyChanged(nameof(ShowMoreAutomationId));
        }
    }

    private int? _totalChipCount;

    public int EffectiveChipCount => TotalChipCount ?? Chips.Count;

    /// <summary>Children header / ToString — keeps count in parentheses; sidebar binds Name + ChipCountText.</summary>
    public string CountLabel =>
        IsGroupsHeader ? Name : $"{Name} ({EffectiveChipCount})";

    /// <summary>Right-aligned count for Tags / Library board rows (no parentheses).</summary>
    public string ChipCountText => EffectiveChipCount.ToString();

    /// <summary>Hidden chips under a truncated Library Tags group ("Show N more").</summary>
    public int HiddenChipCount => Math.Max(0, EffectiveChipCount - Chips.Count);

    public string ShowMoreLabel => TagBrowsePanel.ShowMoreLabel(HiddenChipCount);

    public bool ShowShowMore => HiddenChipCount > 0;

    public string ShowMoreAutomationId =>
        "BtnShowMoreBrowseTagGroup_"
        + (IsUngrouped
            ? "Ungrouped"
            : string.Concat((Name ?? "").Where(char.IsLetterOrDigit)));

    public ObservableCollection<TagChipItem> Chips { get; } = [];

    public ObservableCollection<TagLetterSection> Letters { get; } = [];

    /// <summary>Screen readers (UIA) name list / picker items by ToString(); never the type name.</summary>
    public override string ToString() => CountLabel;
}

public partial class TagLetterSection : ObservableObject
{
    public string Letter { get; set; } = "";

    [ObservableProperty]
    public partial bool IsExpanded { get; set; } = true;

    public ObservableCollection<TagChipItem> Chips { get; } = [];

    public string Header => $"{Letter} ({Chips.Count})";

    /// <summary>UIA name: "C, 7 tags, collapsed".</summary>
    public string AutomationName =>
        TagLetterFold.AutomationName(Letter, Chips.Count, IsExpanded);

    /// <summary>
    /// Chips for the repeater — empty when collapsed so items are not realized.
    /// </summary>
    public IEnumerable<TagChipItem> RealizedChips =>
        TagLetterFold.RealizedChips(IsExpanded, Chips);

    partial void OnIsExpandedChanged(bool value)
    {
        OnPropertyChanged(nameof(AutomationName));
        OnPropertyChanged(nameof(RealizedChips));
    }

    /// <summary>Screen readers (UIA) name list / picker items by ToString(); never the type name.</summary>
    public override string ToString() => Header;
}

public partial class TagMosaicSection : ObservableObject
{
    public string Header { get; set; } = "";

    public ObservableCollection<AssetItem> Assets { get; } = [];

    public string AutomationId =>
        "TxtTagMosaicGroup_" + string.Concat((Header ?? "").Where(char.IsLetterOrDigit));

    public string CountLabel => $"{Header} ({Assets.Count})";

    public void NotifyCount() => OnPropertyChanged(nameof(CountLabel));

    /// <summary>Screen readers (UIA) name list / picker items by ToString(); never the type name.</summary>
    public override string ToString() => CountLabel;
}

public partial class TagTreeNode : ObservableObject
{
    public string? TagId { get; set; }
    public bool IsUngroupedBucket { get; set; }

    [ObservableProperty]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    public partial string? EffectiveColor { get; set; }

    [ObservableProperty]
    public partial string ColorSourceLabel { get; set; } = "";

    [ObservableProperty]
    public partial bool ColorIsCustom { get; set; }

    [ObservableProperty]
    public partial bool IsFilterSelected { get; set; }

    [ObservableProperty]
    public partial bool IsStarred { get; set; }

    public ObservableCollection<TagTreeNode> Children { get; } = [];

    /// <summary>Screen readers (UIA) name list / picker items by ToString(); never the type name.</summary>
    public override string ToString() => Name;
}

public sealed class TagGroupPick
{
    public string TagId { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>Optional group colour for details chips / menus (dg-05).</summary>
    public string? Color { get; set; }

    /// <summary>Screen readers (UIA) name list / picker items by ToString(); never the type name.</summary>
    public override string ToString() => Name;
}

/// <summary>Preset swatch on the Tags color flyout (t2-03b / review F3).</summary>
public sealed class TagColorPreset
{
    public string Hex { get; set; } = "";

    public override string ToString() => Hex;
}

public sealed class TagChipGroupMove
{
    public TagChipItem Chip { get; set; } = new();
    public string GroupId { get; set; } = "";
    public string GroupName { get; set; } = "";

    /// <summary>Screen readers (UIA) name list / picker items by ToString(); never the type name.</summary>
    public override string ToString() => GroupName;
}

/// <summary>Settings → Background preset / Recent / +Custom tile (stable identity).</summary>
public sealed partial class ShellPresetItem : ObservableObject
{
    public ShellPresetKind Id { get; init; }

    [ObservableProperty]
    public partial string Name { get; set; } = "";

    /// <summary>
    /// Single-select key across picker groups. Presets use <see cref="ShellPresetSelection.KeyFor"/>;
    /// Recent tiles use <see cref="ShellPresetSelection.KeyForRecent"/>.
    /// </summary>
    public string SelectionKey { get; init; } = "";

    /// <summary>Theme-aware preview (dark/light thumb or gradient); refresh on ActualThemeChanged.</summary>
    [ObservableProperty]
    public partial Brush? Swatch { get; set; }

    /// <summary>Shared selection chrome — not GridView SelectedItem (per-group).</summary>
    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>Recent group: trailing +Custom tile (opens the file picker).</summary>
    public bool IsAddCustom { get; init; }

    /// <summary>Recent group: MRU entry id (null for packaged presets and Add).</summary>
    public string? RecentId { get; init; }

    public string? RecentFileName { get; set; }
    public string? RecentImagePath { get; set; }
    public string? RecentSourcePath { get; set; }
    public string? RecentContentHash { get; set; }
    public DateTimeOffset RecentAddedUtc { get; set; }
    public DateTimeOffset RecentLastUsedUtc { get; set; }
    public double RecentDarkness { get; set; } = ShellBackground.DefaultDarkness;
    public double RecentBlur { get; set; } = ShellBackground.DefaultBlur;

    /// <summary>Cache and source both missing — broken thumb + Locate.</summary>
    [ObservableProperty]
    public partial bool IsBroken { get; set; }

    public bool IsRecentCustom => !string.IsNullOrWhiteSpace(RecentId);
    public bool IsCustom => Id == ShellPresetKind.Custom;
    public bool ShowRemoveChrome => IsRecentCustom;
    public bool ShowLocateChrome => IsRecentCustom && IsBroken;
    public bool CanSelect => IsAddCustom || !IsBroken;

    partial void OnIsBrokenChanged(bool value) =>
        OnPropertyChanged(nameof(ShowLocateChrome));

    public string AutomationId => IsRecentCustom
        ? "BtnShellRecentCustom_" + RecentId
        : IsAddCustom
            ? "BtnShellPreset_AddCustom"
            : "BtnShellPreset_" + Id;

    public string AutomationName => IsBroken
        ? Name + ", unavailable"
        : IsAddCustom
            ? "Add custom background image"
            : IsRecentCustom
                ? Name + ", custom background"
                : Name;

    public string AutomationHelpText => IsRecentCustom && !IsBroken
        ? "Press Delete to remove"
        : IsBroken
            ? "Locate the missing image"
            : "";

    public string RemoveAutomationId => "BtnShellRecentCustomRemove_" + (RecentId ?? "");
    public string RemoveAutomationName => "Remove " + Name;
    public string LocateAutomationId => "BtnShellRecentCustomLocate_" + (RecentId ?? "");
    public string LocateAutomationName => "Locate " + Name;

    [ObservableProperty]
    public partial string ToolTipText { get; set; } = "";

    /// <summary>Screen readers (UIA) name list / picker items by ToString(); never the type name.</summary>
    public override string ToString() => AutomationName;
}
