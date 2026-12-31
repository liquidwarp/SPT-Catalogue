using SPTarkov.Server.Core.Extensions;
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
        foreach (var line in lines)
        {
            MongoId template = line.TemplateId;
            if (!gear.CanIssue(template) || (line.BareWeapon && !gear.IsWeapon(template)))
                throw new SpawnRejected("This gear has no usable build for the request.");
            bool supply = gear.IsSupply(template);
            if (supply && !gear.Unlocked(template, ledger.Templates))
                throw new SpawnRejected("These supplies are still locked.");
            if (line.Target != null && (total != 1 || !supply || gear.IsAmmo(template) || gear.IsAmmoBox(template) ||
                line.BuildParts != null || line.CopyLoadFrom != null))
                throw new SpawnRejected("Only a single consumable or throwable can target a grid.");
        }
        if (pmc.Inventory?.Items == null || !pmc.Inventory.Stash.HasValue)
            throw new SpawnRejected("This profile has no main stash.");
        if (lines[0].Target is { } target)
        {
            var item = SupplyPlacement.Place(target, lines[0].TemplateId, pmc, gear, inventory);
            item.Upd!.SpawnedInSession = foundInRaid;
            return new(new() { Sequence = sequence, Lines = lines, RootIds = [item.Id.ToString()] }, [item]);
        }

        var staged = pmc with { Inventory = pmc.Inventory with { Items = [.. pmc.Inventory.Items] } };
        var additions = new List<Item>();
        var scratch = new ItemEventRouterResponse
        {
            Warnings = [], ProfileChanges = new() { [session] = new() { Items = new() { NewItems = additions } } }
        };
        // Grow only for successful placements. The stash grid bounds the number of copies.
        var roots = new List<string>();
        foreach (var line in lines)
        {
            var load = line.CopyLoadFrom == null ? null : ReadLoad(line, pmc, ledger, gear);
            var limit = gear.IsAmmo(line.TemplateId) ? gear.StackLimit(line.TemplateId) : 1;
            if (limit <= 0) throw new SpawnRejected("Invalid ammunition stack limit.");
            for (int remaining = line.Quantity; remaining > 0;)
            {
                var tree = line.BuildParts == null ? gear.Create(line.TemplateId, line.BareWeapon) : gear.CreateEditorBuild(line, ledger.Templates);
                var root = tree[0];
                if (load != null)
                    foreach (var stack in load)
                        tree.Add(new Item { Id = new MongoId(), Template = stack.Template, ParentId = root.Id.ToString(),
                            SlotId = stack.SlotId, Location = stack.Location, Upd = new() { StackObjectsCount = stack.Upd?.StackObjectsCount ?? 1 } });
                var count = Math.Min(remaining, limit);
                root.Upd!.StackObjectsCount = count;
                remaining -= count;
                var expectedCount = additions.Count + tree.Count;
                inventory.AddItemToStash(session,
                    new() { ItemWithModsToAdd = tree, FoundInRaid = foundInRaid, UseSortingTable = false }, staged, scratch);
                if (scratch.Warnings is { Count: > 0 } || additions.Count != expectedCount)
                    throw new SpawnRejected("Not enough stash space.", BackendErrorCodes.NotEnoughSpace);
                roots.Add(root.Id.ToString());
            }
        }
        return new(new() { Sequence = sequence, Lines = lines, RootIds = roots.ToArray() }, additions);
    }

    // Use the server's stack positions so mixed loads survive even when inventory order differs.
    private static List<Item> ReadLoad(SpawnLine line, PmcData pmc, UnlockLedger ledger, GearDefinitions gear)
    {
        if (line.BuildParts != null || !gear.MatchesFilter(line.TemplateId, BaseClasses.MAGAZINE) ||
            !ledger.Templates.Contains(line.TemplateId) ||
            Discovery.Items(pmc.Inventory!, gear).FirstOrDefault(i => i.Id.ToString() == line.CopyLoadFrom) is not { } source ||
            source.Template != line.TemplateId)
            throw new SpawnRejected("The fitted magazine is unavailable.");
        var rounds = pmc.Inventory!.Items!.Where(i => i.ParentId == line.CopyLoadFrom && gear.IsLoadedAmmo(source, i) &&
            gear.Unlocked(i.Template, ledger.Templates) && gear.CanIssue(i.Template));
        // SPT's RenumberCartridges only handles "cartridges". Compact each declared stack slot
        // once for the batch, leaving the physical slots of a cylinder alone.
        var load = new List<Item>();
        foreach (var slot in rounds.GroupBy(i => i.SlotId))
        {
            if (!gear.IsCartridgeSlot(source.Template, slot.Key))
            {
                load.AddRange(slot);
                continue;
            }
            int index = 0;
            foreach (var stack in slot.OrderBy(i => i.GetCartridgePosition()))
                load.Add(stack with { Location = new ItemLocationOrIndex(index++) });
        }
        return load;
    }
}
