using System.Text.Json;
using System.Text.Json.Serialization;
using SPTarkov.Common.Extensions;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Profile;

namespace Liquidwarp.Catalogue.Server;

public sealed record UnlockLedger
{
    [JsonPropertyName("schemaVersion")] public int SchemaVersion { get; init; } = 1;
    [JsonPropertyName("unlockedTemplates")] public HashSet<string> Templates { get; init; } = [];
    [JsonPropertyName("lastSpawn")] public SpawnReceipt Receipt { get; init; } = new();
    [JsonPropertyName("lastDiscard")] public DiscardReceipt Discard { get; init; } = new();
    [JsonPropertyName("revision")] public int Revision { get; init; }

    internal UnlockLedger WithTemplates(HashSet<string> templates) =>
        this with { Templates = templates, Revision = checked(Revision + 1) };

    internal static bool HasEntry(SptProfile profile) =>
        profile.SptData?.GetExtensionData().ContainsKey(MyModInfo.MOD_GUID) == true;

    public static UnlockLedger Read(SptProfile profile) => Read(profile, out _);

    internal static UnlockLedger Read(SptProfile profile, out bool restored)
    {
        restored = false;
        var data = profile.SptData?.GetExtensionData();
        if (data == null || !data.TryGetValue(MyModInfo.MOD_GUID, out var entry)) return new();
        var ledger = entry switch
        {
            UnlockLedger current => current,
            JsonElement json => json.Deserialize<UnlockLedger>(),
            _ => throw new InvalidDataException("Unknown gear catalogue format.")
        };
        if (ledger is not { SchemaVersion: 1, Templates: not null, Receipt: not null })
            throw new InvalidDataException("Unsupported gear catalogue schema.");
        restored = entry is JsonElement;
        return ledger;
    }

    public void Write(SptProfile profile) => WriteEntry(profile, this);

    // Keep the load-time representation so the first read still reconciles standard weapon parts.
    internal void WriteForReload(SptProfile profile) => WriteEntry(profile, JsonSerializer.SerializeToElement(this));

    private static void WriteEntry(SptProfile profile, object entry)
    {
        profile.SptData ??= new();
        profile.SptData.GetExtensionData()[MyModInfo.MOD_GUID] = entry;
    }

    public UnlockLedger Discover(IEnumerable<MongoId> candidates, GearDefinitions definitions)
    {
        HashSet<string>? next = null;
        foreach (var tpl in candidates)
        {
            if (definitions.EligibleTemplateId(tpl) is not { } id) continue;
            if ((next ?? Templates).Contains(id)) continue;
            next ??= new(Templates);
            next.Add(id);
            foreach (var part in definitions.Recipe(tpl))
                if (definitions.EligibleTemplateId(part.Template) is { } partId) next.Add(partId);
        }
        return next == null ? this : WithTemplates(next);
    }

    public UnlockLedger ReconcileWeapons(GearDefinitions definitions)
    {
        HashSet<string>? next = null;
        foreach (var id in Templates)
        {
            if (!MongoId.IsValidMongoId(id) || !definitions.IsWeapon(id)) continue;
            foreach (var part in definitions.Recipe(id))
            {
                var tpl = part.Template.ToString();
                if ((next ?? Templates).Contains(tpl) || !definitions.Eligible(part.Template)) continue;
                (next ??= new(Templates)).Add(tpl);
            }
        }
        return next == null ? this : WithTemplates(next);
    }
}
