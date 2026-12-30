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

    internal static IEnumerable<Item> Items(BotBaseInventory inventory, GearDefinitions gear)
    {
        var roots = Roots(inventory);
        var children = inventory.Items!.ToLookup(i => i.ParentId);
        var pending = new Stack<string>(roots);
        while (pending.TryPop(out var parent))
            foreach (var item in children[parent])
            {
                var id = item.Id.ToString();
                if (!roots.Add(id)) continue;
                if (gear.IsAmmoBox(item.Template)) continue;
                yield return item;
                pending.Push(id);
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
        Dictionary<MongoId, double>? rounds = null;
        foreach (var item in items)
        {
            var tpl = item.Template;
            if (!gear.Eligible(tpl)) continue;
            if (gear.IsAmmo(tpl))
            {
                var count = item.Upd?.StackObjectsCount ?? 1;
                if (count <= 0) continue;
                rounds ??= new();
                rounds[tpl] = rounds.GetValueOrDefault(tpl) + count;
                if (rounds[tpl] < gear.StackLimit(tpl)) continue;
            }
            else if (gear.IsSupply(tpl) && !gear.IsFull(item)) continue;
            yield return tpl;
        }
    }
}
