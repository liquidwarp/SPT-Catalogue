#nullable enable
using System;
using System.Collections.Generic;
#if NET10_0_OR_GREATER
using WireName = System.Text.Json.Serialization.JsonPropertyNameAttribute;
#else
using WireName = Newtonsoft.Json.JsonPropertyAttribute;
#endif

namespace Liquidwarp.Catalogue;

public static class GearProtocol
{
    public const string Catalogue = "/catalogue/catalogue";
    public const string Receipt = "/catalogue/receipt";
    public const string Action = "CatalogueSpawn";
    public const string Assemble = "CatalogueAssemble";
    public const string Discard = "CatalogueDiscard";
    public const string UnlockAll = "CatalogueUnlockAll";
    public const string ResetCatalogue = "CatalogueResetCatalogue";

    // Both sides use one line per template, sorted by template ID.
    public static bool SameRequest(IReadOnlyList<SpawnLine> requested, SpawnLine[] recorded)
    {
        if (requested.Count != recorded.Length) return false;
        for (var i = 0; i < recorded.Length; i++)
        {
            var line = requested[i];
            var previous = recorded[i];
            if (line.TemplateId != previous.TemplateId || line.Quantity != previous.Quantity ||
                line.BareWeapon != previous.BareWeapon || !SameBuild(line.BuildParts, previous.BuildParts)) return false;
        }
        return true;
    }

    private static bool SameBuild(WeaponBuildPart[]? left, WeaponBuildPart[]? right)
    {
        if (left == null || right == null) return left == right;
        if (left.Length != right.Length) return false;
        for (var i = 0; i < left.Length; i++)
            if (left[i] == null || right[i] == null || left[i].TemplateId != right[i].TemplateId || left[i].SlotId != right[i].SlotId ||
                left[i].ParentIndex != right[i].ParentIndex) return false;
        return true;
    }

    // EFT simulates missing items as empty bodies. Supply the same bodies and loose shortages
    // together so assembly never has to strip factory furniture from a new weapon.
    public static List<SpawnLine> PresetSupplies(IEnumerable<(string TemplateId, int Quantity, bool Weapon)> missing,
        ISet<string> unlocked)
    {
        var lines = new SortedDictionary<string, SpawnLine>(StringComparer.Ordinal);
        foreach (var (id, quantity, weapon) in missing)
        {
            if (!unlocked.Contains(id) || quantity <= 0) continue;
            if (!lines.TryGetValue(id, out var line))
                lines.Add(id, line = new SpawnLine { TemplateId = id, BareWeapon = weapon });
            line.Quantity = checked(line.Quantity + quantity);
        }
        return new List<SpawnLine>(lines.Values);
    }

    // Subtract physical instances one at a time. Build plans may use a template twice.
    public static List<SpawnLine> Missing(IEnumerable<string> required, IEnumerable<string> owned)
    {
        var available = new Dictionary<string, int>();
        foreach (var id in owned)
            available[id] = available.TryGetValue(id, out var count) ? count + 1 : 1;
        var missing = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var id in required)
        {
            if (available.TryGetValue(id, out var count) && count > 0)
                available[id] = count - 1;
            else
                missing[id] = missing.TryGetValue(id, out count) ? count + 1 : 1;
        }
        var result = new List<SpawnLine>(missing.Count);
        foreach (var pair in missing)
            result.Add(new SpawnLine { TemplateId = pair.Key, Quantity = pair.Value });
        return result;
    }
}

public sealed class SpawnLine
{
    [WireName("templateId")] public string TemplateId { get; set; } = "";
    [WireName("quantity")] public int Quantity { get; set; }
    [WireName("bareWeapon")] public bool BareWeapon { get; set; }
    [WireName("buildParts")] public WeaponBuildPart[]? BuildParts { get; set; }
}

public sealed class SpawnReceipt
{
    [WireName("sequence")] public long Sequence { get; set; }
    [WireName("lines")] public SpawnLine[] Lines { get; set; } = Array.Empty<SpawnLine>();
    [WireName("rootIds")] public string[] RootIds { get; set; } = Array.Empty<string>();
}

public sealed class DiscardReceipt
{
    [WireName("sequence")] public long Sequence { get; set; }
    [WireName("requestId")] public string RequestId { get; set; } = "";
    [WireName("rootIds")] public string[] RootIds { get; set; } = Array.Empty<string>();
    [WireName("skipped")] public int Skipped { get; set; }
}

public sealed class CatalogueResponse
{
    [WireName("revision")] public int Revision { get; set; }
    [WireName("templates")] public string[] Templates { get; set; } = Array.Empty<string>();
    [WireName("examined")] public string[] Examined { get; set; } = Array.Empty<string>();
    [WireName("weaponBuilds")] public Dictionary<string, WeaponBuildPart[]> WeaponBuilds { get; set; } = new();
    [WireName("receipt")] public SpawnReceipt Receipt { get; set; } = new SpawnReceipt();
    [WireName("discard")] public DiscardReceipt? Discard { get; set; }
}

// Parent precedes child. The root has index -1 and no slot. Item IDs belong to each new copy.
public sealed class WeaponBuildPart
{
    [WireName("templateId")] public string TemplateId { get; set; } = "";
    [WireName("parentIndex")] public int ParentIndex { get; set; }
    [WireName("slotId")] public string? SlotId { get; set; }
}
