using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;

namespace Liquidwarp.Catalogue.Server;

public sealed partial class GearDefinitions
{
    internal bool IsFull(Item item) => !RestoreCondition(item, simulate: true);

    private bool Issuable(Item item, HashSet<string> earned) =>
        EligibleTemplateId(item.Template) is { } tpl && earned.Contains(tpl) && CanIssue(item.Template);

    // A slotted panel is only a candidate. The rooted walk checks its parent and recipe.
    internal bool MayRestore(List<Item> items, HashSet<string> earned, HashSet<MongoId>? affected = null)
    {
        if (earned.Count == 0) return false;
        // A single ID goes directly to its ownership check without a preliminary inventory scan.
        if (affected is { Count: 1 }) return true;
        foreach (var item in items)
        {
            if (affected != null && !affected.Contains(item.Id)) continue;
            if (IsFull(item)) continue;
            if (Issuable(item, earned)) return true;
            if (settings.Categories.Gear && item.Location?.Value is not ItemLocation && item.SlotId is not (null or "hideout") &&
                MatchesFilter(item.Template, BaseClasses.BUILT_IN_INSERTS)) return true;
        }
        return false;
    }

    internal Dictionary<MongoId, Item>? RestoreUnlocked(BotBaseInventory inventory, HashSet<string> earned,
        HashSet<MongoId>? affected = null)
    {
        Dictionary<MongoId, Item>? restored = null;
        foreach (var (item, parent) in Discovery.ItemsWithParents(inventory, this, affected))
        {
            var unlocked = Issuable(item, earned) ||
                (settings.Categories.Gear && parent != null && IsIssuedIntegralInsert(parent, item) && Issuable(parent, earned));
            if (unlocked && RestoreCondition(item, simulate: false))
                (restored ??= []).Add(item.Id, item);
        }
        return restored;
    }

    private bool RestoreCondition(Item item, bool simulate)
    {
        if (item.Upd is not { } upd || !templates.Items.TryGetValue(item.Template, out var template) ||
            template.Properties is not { } props) return false;

        var changed = false;
        if (props.MaxDurability is > 0 and var durability &&
            (upd.Repairable?.Durability < durability || upd.Repairable?.MaxDurability < durability || upd.FaceShield?.Hits > 0))
        {
            if (simulate) return true;
            if (upd.Repairable is { } repair) repair.Durability = repair.MaxDurability = durability;
            if (upd.FaceShield is { Hits: > 0 } shield) shield.Hits = 0;
            changed = true;
        }
        if (upd.MedKit is { } med && props.MaxHpResource is > 0 and var health && med.HpResource < health)
        {
            if (simulate) return true;
            med.HpResource = health;
            changed = true;
        }

        // Fence can describe a partially used provision with Resource instead of FoodDrink.
        if (props.MaxResource is > 0 and var capacity &&
            (upd.FoodDrink?.HpPercent < capacity || upd.SideEffect?.Value < capacity ||
             upd.Resource?.Value < capacity || upd.Resource?.UnitsConsumed > 0))
        {
            if (simulate) return true;
            if (upd.FoodDrink is { } food) food.HpPercent = capacity;
            if (upd.SideEffect is { } effect) effect.Value = capacity;
            if (upd.Resource is { } resource)
            {
                resource.Value = capacity;
                resource.UnitsConsumed = 0;
            }
            changed = true;
        }
        return changed;
    }
}
