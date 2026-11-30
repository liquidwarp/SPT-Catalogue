using SPTarkov.Server.Core.Models.Eft.Common.Tables;

namespace Liquidwarp.Catalogue.Server;

internal static class StashCleanup
{
    internal static DiscardReceipt Plan(BotBaseInventory inventory, UnlockLedger ledger, GearDefinitions gear,
        long sequence, string requestId)
    {
        var items = inventory.Items!;
        var ids = new HashSet<string>();
        foreach (var item in items)
            if (item == null || item.Id.IsEmpty || !ids.Add(item.Id.ToString()))
                throw new SpawnRejected("Cannot verify the item IDs in this inventory.");
        var stash = items.Find(item => item.Id == inventory.Stash);
        if (stash == null || !string.IsNullOrEmpty(stash.ParentId)) throw new SpawnRejected("Cannot identify the main stash.");
        var children = items.ToLookup(item => item.ParentId);
        var roots = new List<string>();
        var skipped = 0;

        bool Issuable(Item item) => ledger.Templates.Contains(item.Template.ToString()) && gear.CanIssue(item.Template);
        var pending = new Stack<Item>();
        bool CanDiscard(Item root)
        {
            if (!Issuable(root)) return false;
            pending.Clear();
            pending.Push(root);
            while (pending.TryPop(out var item))
            {
                if (item.Upd?.PinLockState == PinLockState.Locked) return false;
                foreach (var child in children[item.Id.ToString()])
                {
                    if (!Issuable(child) && !gear.IsChamberedAmmo(item, child) && !gear.IsIssuedIntegralInsert(item, child))
                        return false;
                    pending.Push(child);
                }
            }
            return true;
        }

        var storage = new Stack<(Item Container, bool Locked)>();
        storage.Push((stash, stash.Upd?.PinLockState == PinLockState.Locked));
        while (storage.TryPop(out var entry))
            foreach (var item in children[entry.Container.Id.ToString()])
            {
                if (gear.IsGrid(entry.Container.Template, item.SlotId) && gear.Eligible(item.Template))
                {
                    if (!entry.Locked && CanDiscard(item))
                    {
                        roots.Add(item.Id.ToString());
                        continue;
                    }
                    skipped++;
                }
                // A retained item can still contain independent gear in its inventory grids.
                // Walking a fitted part can reach its grids without ever stripping the part itself.
                if (children.Contains(item.Id.ToString()))
                    storage.Push((item, entry.Locked || item.Upd?.PinLockState == PinLockState.Locked));
            }
        return new() { Sequence = sequence, RequestId = requestId, RootIds = roots.ToArray(), Skipped = skipped };
    }
}
