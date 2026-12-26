using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;

namespace Liquidwarp.Catalogue.Server;

internal static class StashCleanup
{
    // RemoveItem edits both lists. Keep the live profile untouched until the whole batch is ready.
    private static PmcData Copy(PmcData pmc) => pmc with
    {
        Inventory = pmc.Inventory! with { Items = [.. pmc.Inventory.Items!] },
        InsuredItems = [.. pmc.InsuredItems ?? []]
    };

    internal static (PmcData, DiscardReceipt) Stage(PmcData pmc, UnlockLedger ledger, GearDefinitions gear,
        InventoryHelper inventory, MongoId session, DiscardRequest request)
    {
        var items = pmc.Inventory!.Items!;
        var ids = new HashSet<string>();
        foreach (var item in items)
            if (item == null || item.Id.IsEmpty || !ids.Add(item.Id.ToString()))
                throw new SpawnRejected("Cannot verify the item IDs in this inventory.");
        var stash = items.Find(item => item.Id == pmc.Inventory.Stash);
        if (stash == null || !string.IsNullOrEmpty(stash.ParentId)) throw new SpawnRejected("Cannot identify the main stash.");
        var children = items.ToLookup(item => item.ParentId);
        var staged = Copy(pmc);
        var roots = new List<string>();
        var ammoIds = new List<string>();
        var skipped = 0;

        bool Issuable(Item item) => ledger.Templates.Contains(item.Template.ToString()) && gear.CanIssue(item.Template);
        var pending = new Stack<Item>();
        bool CanDiscard(Item root, out List<Item>? ammo)
        {
            ammo = null;
            if (!Issuable(root)) return false;
            pending.Clear();
            pending.Push(root);
            while (pending.TryPop(out var item))
            {
                if (item.Upd?.PinLockState == PinLockState.Locked) return false;
                foreach (var child in children[item.Id.ToString()])
                {
                    if (gear.IsLoadedAmmo(item, child))
                    {
                        if (children.Contains(child.Id.ToString())) return false;
                        (ammo ??= []).Add(child);
                    }
                    else if (!Issuable(child) && !gear.IsIssuedIntegralInsert(item, child))
                        return false;
                    pending.Push(child);
                }
            }
            return true;
        }

        // Free the space from ordinary discards before trying to place any rounds.
        var loaded = new Queue<(Item Root, List<Item> Ammo)>();
        void ScanStorage(Item container)
        {
            var storage = new Stack<(Item Container, bool Locked)>();
            storage.Push((container, container.Upd?.PinLockState == PinLockState.Locked));
            while (storage.TryPop(out var entry))
                foreach (var item in children[entry.Container.Id.ToString()])
                {
                    var isCandidate = gear.IsGrid(entry.Container.Template, item.SlotId) && gear.Eligible(item.Template);
                    if (isCandidate && !entry.Locked && CanDiscard(item, out var ammo))
                    {
                        if (ammo != null) loaded.Enqueue((item, ammo));
                        else
                        {
                            inventory.RemoveItem(staged, item.Id, session);
                            roots.Add(item.Id.ToString());
                        }
                        continue;
                    }
                    if (isCandidate) skipped++;
                    // Walking a fitted part can reach its grids without stripping the part itself.
                    if (children.Contains(item.Id.ToString()))
                        storage.Push((item, entry.Locked || item.Upd?.PinLockState == PinLockState.Locked));
                }
        }

        ScanStorage(stash);
        while (loaded.TryDequeue(out var candidate))
        {
            var trial = Copy(staged);
            inventory.RemoveItem(trial, candidate.Root.Id, session);
            if (!TryUnload(trial, candidate.Ammo, gear, inventory, out var stacks))
            {
                // Keep the loaded item and check any independent gear packed inside it.
                skipped++;
                ScanStorage(candidate.Root);
                continue;
            }
            staged = trial;
            roots.Add(candidate.Root.Id.ToString());
            ammoIds.AddRange(stacks.Select(stack => stack.Id.ToString()));
        }
        return (staged, new DiscardReceipt { Sequence = request.Sequence, RequestId = request.RequestId!,
            RootIds = roots.ToArray(), AmmoIds = ammoIds.ToArray(), Skipped = skipped });
    }

    private static bool TryUnload(PmcData trial, List<Item> ammo, GearDefinitions gear, InventoryHelper inventory,
        out List<Item> stacks)
    {
        stacks = [];
        var map = inventory.GetStashSlotMap(trial);
        var stash = trial.Inventory!.Stash!.Value.ToString();
        // Alternating loads and cylinders can have many entries for the same ammo. Only
        // combine identical item state, including Found in Raid, and respect loose stack limits.
        var groups = ammo.GroupBy(i => (i.Template, i.Desc, State: (i.Upd ?? new Upd()) with { StackObjectsCount = null }));
        foreach (var group in groups)
        {
            var limit = gear.StackLimit(group.Key.Template);
            if (limit <= 0 || group.Any(i => i.Upd?.StackObjectsCount is <= 0)) return false;
            var remaining = group.Sum(i => i.Upd?.StackObjectsCount ?? 1);
            while (remaining > 0)
            {
                var count = Math.Min(remaining, limit);
                var stack = new Item { Id = new MongoId(), Template = group.Key.Template, Desc = group.Key.Desc,
                    Upd = group.Key.State with { StackObjectsCount = count } };
                if (inventory.PlaceItemInContainer(map, [stack], stash).Success != true || stack.ParentId != stash)
                    return false;
                stacks.Add(stack);
                remaining -= count;
            }
        }
        trial.Inventory.Items!.AddRange(stacks);
        return true;
    }
}
