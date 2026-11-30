using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.ItemEvent;
using SPTarkov.Server.Core.Models.Enums;

namespace Liquidwarp.Catalogue.Server;

public sealed class SpawnRejected(string message, BackendErrorCodes code = BackendErrorCodes.None) : Exception(message)
{
    public BackendErrorCodes Code { get; } = code;
}

public sealed record SpawnBatch(SpawnReceipt Receipt, List<Item> Additions)
{
    public static SpawnBatch Stage(long sequence, SpawnLine[]? lines, UnlockLedger ledger, GearDefinitions gear,
        InventoryHelper inventory, PmcData pmc, MongoId session, bool foundInRaid)
    {
        if (sequence < 1 || lines is not { Length: > 0 })
            throw new SpawnRejected("Invalid spawn request.");
        int total = 0;
        foreach (var line in lines)
        {
            if (line == null || !MongoId.IsValidMongoId(line.TemplateId) || line.Quantity <= 0 ||
                line.Quantity > int.MaxValue - total)
                throw new SpawnRejected("Invalid template or spawn quantity.");
            total += line.Quantity;
        }
        var previous = ledger.Receipt;
        if (sequence == previous.Sequence && GearProtocol.SameRequest(lines, previous.Lines))
            return new(previous, []);
        if (sequence - 1 != previous.Sequence)
            throw new SpawnRejected("Gear requests are out of sync. Check your stash before trying again.");
        if (lines.Any(l => !gear.CanIssue(l.TemplateId) || (l.BareWeapon && !gear.IsWeapon(l.TemplateId))))
            throw new SpawnRejected("This gear has no usable build for the request.");

        if (pmc.Inventory?.Items == null || !pmc.Inventory.Stash.HasValue)
            throw new SpawnRejected("This profile has no main stash.");
        var staged = pmc with { Inventory = pmc.Inventory with { Items = [.. pmc.Inventory.Items] } };
        var additions = new List<Item>();
        var scratch = new ItemEventRouterResponse
        {
            Warnings = [], ProfileChanges = new() { [session] = new() { Items = new() { NewItems = additions } } }
        };
        // Grow only for successful placements. The stash grid bounds the number of copies.
        var roots = new List<string>();
        foreach (var line in lines)
            for (int n = 0; n < line.Quantity; n++)
            {
                var tree = line.BuildParts == null ? gear.Create(line.TemplateId, line.BareWeapon) : gear.CreateEditorBuild(line, ledger.Templates);
                var expectedCount = additions.Count + tree.Count;
                inventory.AddItemToStash(session,
                    new() { ItemWithModsToAdd = tree, FoundInRaid = foundInRaid, UseSortingTable = false }, staged, scratch);
                if (scratch.Warnings is { Count: > 0 } || additions.Count != expectedCount)
                    throw new SpawnRejected("Not enough stash space.", BackendErrorCodes.NotEnoughSpace);
                roots.Add(tree[0].Id.ToString());
            }
        return new(new() { Sequence = sequence, Lines = lines, RootIds = roots.ToArray() }, additions);
    }
}
