using SPTarkov.Server.Core.Extensions;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums.Hideout;

namespace Liquidwarp.Catalogue.Server;

public static class Discovery
{
    private static HashSet<string> Roots(BotBaseInventory inventory)
    {
        var roots = new HashSet<string>();
        if (inventory.Equipment is { } equipment) roots.Add(equipment.ToString());
        if (inventory.Stash is { } stash) roots.Add(stash.ToString());
        if (inventory.SortingTable is { } sorting) roots.Add(sorting.ToString());
        foreach (var (area, root) in inventory.HideoutAreaStashes ?? [])
            if (int.TryParse(area, out var number) && (HideoutAreas)number is
                HideoutAreas.WeaponStand or HideoutAreas.WeaponStandSecondary or HideoutAreas.EquipmentPresetsStand or HideoutAreas.PlaceOfFame)
                roots.Add(root.ToString());
        return roots;
    }

    internal static IEnumerable<Item> Items(BotBaseInventory inventory, GearDefinitions gear) =>
        ItemsWithParents(inventory, gear).Select(entry => entry.Item);

    // A partial use usually affects one item. Follow its parents without indexing the entire stash.
    private static (Item Item, Item? Parent)? FindOwned(BotBaseInventory inventory, GearDefinitions gear, MongoId id)
    {
        var items = inventory.Items!;
        var item = items.Find(i => i.Id == id);
        if (item == null || gear.IsAmmoBox(item.Template)) return null;
        var roots = Roots(inventory);
        if (roots.Contains(id.ToString())) return null;
        var seen = new HashSet<MongoId> { id };
        Item? parent = null;
        var current = item;
        while (current.ParentId is { } owner)
        {
            if (roots.Contains(owner)) return (item, parent);
            if (!owner.TryParseMongoId(out var parentId) || !seen.Add(parentId)) return null;
            current = items.Find(i => i.Id == parentId);
            if (current == null || gear.IsAmmoBox(current.Template)) return null;
            parent ??= current;
        }
        return null;
    }

    internal static IEnumerable<(Item Item, Item? Parent)> ItemsWithParents(BotBaseInventory inventory, GearDefinitions gear,
        HashSet<MongoId>? affected = null)
    {
        if (affected is { Count: 1 })
        {
            if (FindOwned(inventory, gear, affected.First()) is { } entry) yield return entry;
            yield break;
        }
        var roots = Roots(inventory);
        var children = inventory.Items!.ToLookup(i => i.ParentId);
        var pending = new Stack<(string Id, Item? Item)>();
        foreach (var root in roots) pending.Push((root, null));
        while (pending.TryPop(out var parent))
            foreach (var item in children[parent.Id])
            {
                var id = item.Id.ToString();
                if (!roots.Add(id)) continue;
                if (gear.IsAmmoBox(item.Template)) continue;
                if (affected == null || affected.Contains(item.Id)) yield return (item, parent.Item);
                pending.Push((id, item));
            }
    }

    // The preliminary scan can overestimate ownership. Only the rooted traversal awards unlocks.
    internal static bool MayUnlock(BotBaseInventory inventory, GearDefinitions gear, HashSet<string> unlocked) =>
        QualifyingTemplates(Unclaimed(inventory.Items!, gear, unlocked), gear).Any();

    private static IEnumerable<Item> Unclaimed(List<Item> items, GearDefinitions gear, HashSet<string> unlocked)
    {
        HashSet<string>? boxes = null;
        foreach (var item in items)
        {
            if (gear.EligibleTemplateId(item.Template) is not { } id || unlocked.Contains(id) || gear.IsAmmoBox(item.Template))
                continue;
            // Avoid a full ownership walk on every action while sealed rounds sit in storage.
            if (gear.IsAmmo(item.Template) && item.Location?.Value is not ItemLocation)
            {
                boxes ??= items.Where(i => gear.IsAmmoBox(i.Template)).Select(i => i.Id.ToString()).ToHashSet();
                if (boxes.Contains(item.ParentId!)) continue;
            }
            yield return item;
        }
    }

    public static IEnumerable<MongoId> Owned(BotBaseInventory inventory, GearDefinitions gear) =>
        QualifyingTemplates(Items(inventory, gear), gear);

    private static IEnumerable<MongoId> QualifyingTemplates(IEnumerable<Item> items, GearDefinitions gear)
    {
        Dictionary<MongoId, double>? counts = null;
        foreach (var item in items)
        {
            var tpl = item.Template;
            if (!gear.Eligible(tpl)) continue;
            if (gear.IsSupply(tpl))
            {
                if (!gear.IsAmmo(tpl) && !gear.IsFull(item)) continue;
                var count = item.Upd?.StackObjectsCount ?? 1;
                if (count <= 0) continue;
                counts ??= new();
                counts[tpl] = counts.GetValueOrDefault(tpl) + count;
                if (counts[tpl] < gear.RequiredUnits(tpl)) continue;
            }
            yield return tpl;
        }
    }
}
