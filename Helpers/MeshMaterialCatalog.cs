namespace Palace.Helpers;

public enum MeshMaterialStatus
{
    Found,
    Missing,
    Embedded,
    Override
}

public enum MeshMaterialChannel
{
    BaseColor = 0,
    Normal = 1,
    Roughness = 2,
    Metallic = 3,
    Occlusion = 4,
    Emission = 5,
    Opacity = 6,
    Packed = 7
}

public enum MeshMaterialSource
{
    None = 0,
    File = 1,
    Embedded = 2
}

/// <summary>Native slot snapshot used by the Materials panel and tests.</summary>
public sealed class MeshMaterialSlotRecord
{
    public int MaterialIndex { get; init; }
    public MeshMaterialChannel Channel { get; init; }
    public MeshMaterialSource Source { get; init; }
    public int EmbeddedIndex { get; init; } = -1;
    public bool Resolved { get; init; }
    public int Width { get; init; }
    public int Height { get; init; }
    public bool DrawBound { get; init; }
    public float BaseR { get; init; }
    public float BaseG { get; init; }
    public float BaseB { get; init; }
    public string MaterialName { get; init; } = "";
    public string MeshNames { get; init; } = "";
    public string SlotKey { get; init; } = "";
    public string OriginalPath { get; init; } = "";
    public string ResolvedPath { get; init; } = "";
    public string Packing { get; init; } = "";
}

public sealed class MeshMaterialOverrideRecord
{
    public string SlotKey { get; init; } = "";
    public string Channel { get; init; } = "";
    public string Path { get; init; } = "";
    public string VariantSetId { get; init; } = "";
}

public enum MeshMaterialApplyKind
{
    Clear,
    Apply,
    Skip
}

public sealed class MeshMaterialApplyDecision
{
    public int MaterialIndex { get; init; }
    public MeshMaterialChannel Channel { get; init; }
    public MeshMaterialApplyKind Kind { get; init; }
    public string? Path { get; init; }
}

public sealed class MeshMaterialSlotView
{
    public required MeshMaterialSlotRecord Slot { get; init; }
    public MeshMaterialStatus Status { get; init; }
    public string FileName { get; init; } = "";
    public string Line3 { get; init; } = "";
    public string? OverridePath { get; init; }
    public bool HasOverride => Status == MeshMaterialStatus.Override;
    public bool CanShowInExplorer => Status is MeshMaterialStatus.Found or MeshMaterialStatus.Override;
    public string StatusLabel => Status switch
    {
        MeshMaterialStatus.Found => "Found",
        MeshMaterialStatus.Missing => "Missing",
        MeshMaterialStatus.Embedded => "Embedded",
        MeshMaterialStatus.Override => "Override",
        _ => Status.ToString()
    };
    public string StatusGlyph => Status switch
    {
        MeshMaterialStatus.Found => "✓",
        MeshMaterialStatus.Missing => "⚠",
        MeshMaterialStatus.Embedded => "🔒",
        MeshMaterialStatus.Override => "⇄",
        _ => ""
    };
    public string SlotTitle => MeshMaterialCatalog.SlotTitle(Slot.Channel, Slot.Packing);
    public string NarratorName =>
        $"{Slot.MaterialName}, {SlotTitle}, {StatusLabel}, {FileName}";
}

public sealed class MeshMaterialGroupView
{
    public string MaterialName { get; init; } = "";
    public string MeshNames { get; init; } = "";
    public float BaseR { get; init; }
    public float BaseG { get; init; }
    public float BaseB { get; init; }
    public IReadOnlyList<MeshMaterialSlotView> Slots { get; init; } = [];
}

/// <summary>
/// Resolves Materials-panel status from native slots plus Default-level
/// overrides. Guesses are never applied. Search stays in the model folder
/// unless a later PR asks the user.
/// </summary>
public static class MeshMaterialCatalog
{
    public static readonly string[] ImageExtensions =
        [".png", ".tga", ".jpg", ".jpeg", ".bmp", ".tif", ".tiff", ".dds", ".psd"];

    public static string ChannelKey(MeshMaterialChannel channel) => channel switch
    {
        MeshMaterialChannel.Normal => "normal",
        MeshMaterialChannel.Roughness => "roughness",
        MeshMaterialChannel.Metallic => "metallic",
        MeshMaterialChannel.Occlusion => "occlusion",
        MeshMaterialChannel.Emission => "emission",
        MeshMaterialChannel.Opacity => "opacity",
        MeshMaterialChannel.Packed => "packed",
        _ => "baseColor"
    };

    public static string SlotTitle(MeshMaterialChannel channel, string? packing)
    {
        if (channel == MeshMaterialChannel.Packed)
        {
            if (!string.IsNullOrWhiteSpace(packing) && packing.Contains("metallic", StringComparison.OrdinalIgnoreCase)
                && packing.Contains("roughness", StringComparison.OrdinalIgnoreCase))
            {
                return packing.Contains("R metallic", StringComparison.Ordinal) ? "Packed MRAO" : "Packed ORM";
            }

            return "Packed map";
        }

        return channel switch
        {
            MeshMaterialChannel.Normal => "Normal",
            MeshMaterialChannel.Roughness => "Roughness",
            MeshMaterialChannel.Metallic => "Metallic",
            MeshMaterialChannel.Occlusion => "Occlusion",
            MeshMaterialChannel.Emission => "Emission",
            MeshMaterialChannel.Opacity => "Opacity",
            MeshMaterialChannel.Packed => "Packed map",
            _ => "Base colour"
        };
    }

    public static string PackingFromFileName(string? path)
    {
        var leaf = Path.GetFileName(path ?? "");
        if (leaf.Contains("MRAO", StringComparison.OrdinalIgnoreCase))
        {
            return "R metallic · G roughness · B occlusion";
        }

        if (leaf.Contains("RMA", StringComparison.OrdinalIgnoreCase))
        {
            return "R roughness · G metallic · B occlusion";
        }

        if (leaf.Contains("ARM", StringComparison.OrdinalIgnoreCase)
            || leaf.Contains("ORM", StringComparison.OrdinalIgnoreCase))
        {
            return "R occlusion · G roughness · B metallic";
        }

        if (leaf.Contains("packed", StringComparison.OrdinalIgnoreCase))
        {
            return "Packed map · channel order unknown";
        }

        return "";
    }

    public static bool IsImagePath(string? path)
    {
        var ext = Path.GetExtension(path ?? "");
        return ImageExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase);
    }

    public static string? DropRejectReason(IReadOnlyList<string> paths)
    {
        if (paths.Count == 0)
        {
            return "Only image files can be used as textures";
        }

        if (paths.Count > 1)
        {
            return "Drop one image";
        }

        return IsImagePath(paths[0]) ? null : "Only image files can be used as textures";
    }

    public static MeshMaterialOverrideRecord? DefaultOverride(
        MeshMaterialSlotRecord slot,
        IReadOnlyList<MeshMaterialOverrideRecord> overrides) =>
        overrides.LastOrDefault(item =>
            string.Equals(item.SlotKey, slot.SlotKey, StringComparison.Ordinal)
            && string.IsNullOrEmpty(item.VariantSetId));

    /// <summary>
    /// Decide how a stored Default-level override should hit a native slot.
    /// Named-set rows are ignored. Online-only files are skipped so Palace
    /// does not hydrate them.
    /// </summary>
    public static MeshMaterialApplyDecision DecideApply(
        MeshMaterialSlotRecord slot,
        IReadOnlyList<MeshMaterialOverrideRecord> overrides,
        Func<string, bool> isOnlineOnly)
    {
        var overlay = DefaultOverride(slot, overrides);
        if (overlay is null || string.IsNullOrWhiteSpace(overlay.Path))
        {
            return new MeshMaterialApplyDecision
            {
                MaterialIndex = slot.MaterialIndex,
                Channel = slot.Channel,
                Kind = MeshMaterialApplyKind.Clear
            };
        }

        if (isOnlineOnly(overlay.Path))
        {
            return new MeshMaterialApplyDecision
            {
                MaterialIndex = slot.MaterialIndex,
                Channel = slot.Channel,
                Kind = MeshMaterialApplyKind.Skip,
                Path = overlay.Path
            };
        }

        return new MeshMaterialApplyDecision
        {
            MaterialIndex = slot.MaterialIndex,
            Channel = slot.Channel,
            Kind = MeshMaterialApplyKind.Apply,
            Path = overlay.Path
        };
    }

    public static IReadOnlyList<MeshMaterialApplyDecision> PlanDefaultApplies(
        IReadOnlyList<MeshMaterialSlotRecord> slots,
        IReadOnlyList<MeshMaterialOverrideRecord> overrides,
        Func<string, bool> isOnlineOnly) =>
        slots.Select(slot => DecideApply(slot, overrides, isOnlineOnly)).ToList();

    /// <summary>
    /// True when a pending override apply still belongs to the mesh that
    /// started it. A later page, asset change, or torn-down host must not
    /// write textures onto the newly attached model.
    /// </summary>
    public static bool ApplyStillCurrent(
        int capturedEpoch,
        int currentEpoch,
        string? capturedAssetId,
        string? currentAssetId,
        bool nativeHostAlive,
        int attachedEpoch) =>
        SlotsReady(currentEpoch, attachedEpoch, nativeHostAlive)
        && capturedEpoch == currentEpoch
        && !string.IsNullOrWhiteSpace(capturedAssetId)
        && string.Equals(capturedAssetId, currentAssetId, StringComparison.Ordinal);

    /// <summary>
    /// True only after AttachMesh succeeded for this load. Listing or
    /// syncing slots before that would read the previous model's mesh.
    /// </summary>
    public static bool SlotsReady(int loadEpoch, int attachedEpoch, bool nativeHostAlive) =>
        nativeHostAlive && attachedEpoch != 0 && attachedEpoch == loadEpoch;

    public static MeshMaterialStatus StatusOf(MeshMaterialSlotRecord slot, MeshMaterialOverrideRecord? overlay)
    {
        if (overlay is not null && !string.IsNullOrWhiteSpace(overlay.Path))
        {
            return MeshMaterialStatus.Override;
        }

        if (slot.Source == MeshMaterialSource.Embedded)
        {
            return slot.Resolved ? MeshMaterialStatus.Embedded : MeshMaterialStatus.Missing;
        }

        if (slot.Source == MeshMaterialSource.File)
        {
            return slot.Resolved ? MeshMaterialStatus.Found : MeshMaterialStatus.Missing;
        }

        return MeshMaterialStatus.Found;
    }

    public static MeshMaterialSlotView ViewOf(
        MeshMaterialSlotRecord slot,
        MeshMaterialOverrideRecord? overlay,
        string modelFolder)
    {
        var status = StatusOf(slot, overlay);
        var packing = string.IsNullOrWhiteSpace(slot.Packing)
            ? PackingFromFileName(overlay?.Path ?? slot.OriginalPath)
            : slot.Packing;
        string fileName;
        string line3;
        if (status == MeshMaterialStatus.Override)
        {
            fileName = Path.GetFileName(overlay!.Path);
            line3 = LocationLine(overlay.Path, modelFolder, slot.Width, slot.Height, packing);
        }
        else if (status == MeshMaterialStatus.Embedded)
        {
            fileName = string.IsNullOrWhiteSpace(slot.OriginalPath)
                ? $"embedded:{slot.EmbeddedIndex}"
                : slot.OriginalPath;
            line3 = "Read-only · override to replace";
        }
        else if (status == MeshMaterialStatus.Missing)
        {
            var original = Path.GetFileName(slot.OriginalPath);
            fileName = string.IsNullOrWhiteSpace(original)
                ? "not found"
                : original + " · not found";
            line3 = "Looked in model folder, Textures\\, .fbm\\";
        }
        else if (slot.Source == MeshMaterialSource.None)
        {
            fileName = "material colour";
            line3 = "No texture on this slot";
        }
        else
        {
            fileName = Path.GetFileName(string.IsNullOrWhiteSpace(slot.ResolvedPath) ? slot.OriginalPath : slot.ResolvedPath);
            line3 = LocationLine(slot.ResolvedPath, modelFolder, slot.Width, slot.Height, packing);
        }

        if (!slot.DrawBound && slot.Channel != MeshMaterialChannel.BaseColor)
        {
            line3 = string.IsNullOrWhiteSpace(line3) ? "not shown yet" : line3 + " · not shown yet";
        }

        return new MeshMaterialSlotView
        {
            Slot = slot,
            Status = status,
            FileName = fileName,
            Line3 = line3,
            OverridePath = overlay?.Path
        };
    }

    public static IReadOnlyList<MeshMaterialGroupView> Group(
        IReadOnlyList<MeshMaterialSlotRecord> slots,
        IReadOnlyList<MeshMaterialOverrideRecord> overrides,
        string modelFolder)
    {
        var byKey = overrides
            .Where(item => string.IsNullOrEmpty(item.VariantSetId))
            .GroupBy(item => item.SlotKey, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Last(), StringComparer.Ordinal);

        return slots
            .GroupBy(slot => slot.MaterialName, StringComparer.Ordinal)
            .Select(group =>
            {
                var first = group.First();
                return new MeshMaterialGroupView
                {
                    MaterialName = first.MaterialName,
                    MeshNames = first.MeshNames,
                    BaseR = first.BaseR,
                    BaseG = first.BaseG,
                    BaseB = first.BaseB,
                    Slots = group.Select(slot =>
                    {
                        byKey.TryGetValue(slot.SlotKey, out var overlay);
                        return ViewOf(slot, overlay, modelFolder);
                    }).ToList()
                };
            })
            .ToList();
    }

    public static string SummaryLine(IReadOnlyList<MeshMaterialSlotView> slots)
    {
        var found = slots.Count(slot => slot.Status == MeshMaterialStatus.Found);
        var embedded = slots.Count(slot => slot.Status == MeshMaterialStatus.Embedded);
        var overridden = slots.Count(slot => slot.Status == MeshMaterialStatus.Override);
        var missing = slots.Count(slot => slot.Status == MeshMaterialStatus.Missing);
        var parts = new List<string>();
        if (found > 0) parts.Add($"✓ {found} Found");
        if (embedded > 0) parts.Add($"🔒 {embedded} Embedded");
        if (overridden > 0) parts.Add($"⇄ {overridden} Override");
        if (missing > 0) parts.Add($"⚠ {missing} Missing");
        return string.Join("   ", parts);
    }

    public static string LocationLine(string? path, string modelFolder, int width, int height, string packing)
    {
        var size = width > 0 && height > 0 ? $"{width} × {height}" : "";
        var folder = FolderLabel(path, modelFolder);
        var bits = new List<string>();
        if (!string.IsNullOrWhiteSpace(folder)) bits.Add(folder);
        if (!string.IsNullOrWhiteSpace(size)) bits.Add(size);
        if (!string.IsNullOrWhiteSpace(packing)) bits.Add(packing);
        return string.Join(" · ", bits);
    }

    public static string FolderLabel(string? path, string modelFolder)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return "";
        }

        var dir = Path.GetDirectoryName(path) ?? "";
        if (string.IsNullOrWhiteSpace(modelFolder))
        {
            return dir;
        }

        var model = Path.GetFullPath(modelFolder)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string full;
        try
        {
            full = Path.GetFullPath(dir)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch (Exception)
        {
            return dir;
        }

        if (string.Equals(full, model, StringComparison.OrdinalIgnoreCase))
        {
            return "Model folder";
        }

        var textures = Path.Combine(model, "Textures");
        if (string.Equals(full, textures, StringComparison.OrdinalIgnoreCase))
        {
            return "Textures\\";
        }

        return Path.GetFileName(full);
    }

    public static MeshMaterialSlotRecord FromNative(MeshPresenterNative.MaterialSlot slot) => new()
    {
        MaterialIndex = slot.MaterialIndex,
        Channel = (MeshMaterialChannel)slot.Channel,
        Source = (MeshMaterialSource)slot.Source,
        EmbeddedIndex = slot.EmbeddedIndex,
        Resolved = slot.Resolved != 0,
        Width = slot.Width,
        Height = slot.Height,
        DrawBound = slot.DrawBound != 0,
        BaseR = slot.BaseR,
        BaseG = slot.BaseG,
        BaseB = slot.BaseB,
        MaterialName = slot.MaterialName,
        MeshNames = slot.MeshNames,
        SlotKey = slot.SlotKey,
        OriginalPath = slot.OriginalPath,
        ResolvedPath = slot.ResolvedPath,
        Packing = slot.Packing
    };
}
