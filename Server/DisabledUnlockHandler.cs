using System.Text.Json;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DisabledModdedContent;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Profile;

namespace Liquidwarp.Catalogue.Server;

[Injectable]
public sealed class DisabledUnlockHandler(DisabledModdedItemHelper items, ISptLogger<DisabledUnlockHandler> log)
    : AbstractDisabledModdedContentHandler
{
    private const string Category = "Catalogue unlocks";
    public override string HandlerName => MyModInfo.MOD_GUID;

    public override bool CanStore(SptProfile profile, DisabledModdedContentContext context) =>
        UnlockLedger.HasEntry(profile);

    public override void Store(SptProfile profile, DisabledModdedContentContext context)
    {
        if (ReadUnlocks(profile, context) is not (var ledger, var stored)) return;
        // A receiver without a usable build is still present in the database.
        var missing = ledger.Templates.Where(id => MongoId.IsValidMongoId(id) && items.IsItemMissing(id)).ToArray();
        if (missing.Length == 0) return;

        var active = new HashSet<string>(ledger.Templates);
        active.ExceptWith(missing);
        stored.UnionWith(missing);
        Write(profile, context, ledger.WithTemplates(active), stored);
        foreach (var id in missing) context.ReportStored(Category, id);
    }

    public override void Restore(SptProfile profile, DisabledModdedContentContext context)
    {
        if (ReadUnlocks(profile, context) is not (var ledger, var stored)) return;
        var returned = stored.Where(id => !items.IsItemMissing(id)).ToArray();
        if (returned.Length == 0) return;

        var active = new HashSet<string>(ledger.Templates);
        active.UnionWith(returned);
        stored.ExceptWith(returned);
        Write(profile, context, ledger.WithTemplates(active), stored);
        foreach (var id in returned) context.ReportRestored(Category, id);
    }

    public override void Purge(SptProfile profile, DisabledModdedContentContext context)
    {
        if (!context.HasSection(HandlerName) || ReadUnlocks(profile, context) is not (_, var stored)) return;
        // SPT restores returned content before requesting a purge.
        foreach (var id in stored) context.ReportRemoved(Category, id);
        context.RemoveSection(HandlerName);
    }

    private (UnlockLedger Ledger, HashSet<string> Stored)? ReadUnlocks(SptProfile profile, DisabledModdedContentContext context)
    {
        // SPT marks the entire profile invalid if a handler throws. Leave unfamiliar data intact.
        try
        {
            var ledger = UnlockLedger.Read(profile);
            if (ledger.Revision == int.MaxValue)
                throw new InvalidDataException("The catalogue revision cannot advance.");
            if (!context.HasSection(HandlerName)) return (ledger, []);

            var stored = context.GetSection<HashSet<string>>(HandlerName)
                ?? throw new InvalidDataException("The disabled unlock section is null.");
            if (!stored.All(MongoId.IsValidMongoId))
                throw new InvalidDataException("The disabled unlock section contains an invalid template ID.");
            return (ledger, stored);
        }
        catch (JsonException)
        {
            log.Warning("Skipping disabled unlock processing because the Catalogue JSON could not be read.");
        }
        catch (InvalidDataException ex)
        {
            log.Warning($"Skipping disabled unlock processing. {ex.Message}");
        }
        return null;
    }

    private void Write(SptProfile profile, DisabledModdedContentContext context, UnlockLedger ledger, HashSet<string> stored)
    {
        ledger.WriteForReload(profile);
        SaveOrRemoveSection(context, stored, stored.Count == 0);
    }
}
