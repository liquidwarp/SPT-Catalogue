using System;
using System.Collections.Generic;
using EFT;
using EFT.InventoryLogic;

namespace Liquidwarp.Catalogue.Client;

internal static partial class PreviewRows
{
    internal static IEnumerable<Item> Equipment(IEnumerable<Item> owned, Slot slot)
    {
        foreach (var item in owned) yield return item;
        foreach (var item in Missing(slot, null, equipment: true)) yield return item;
    }

    internal static IEnumerable<Item> MissingMods(IEnumerable<Item> offered, Slot slot, Stash stash, bool editBuild)
    {
        var shown = new HashSet<string>();
        if (editBuild && slot.ContainedItem is Item fitted) shown.Add(fitted.StringTemplateId);
        foreach (var item in offered)
        {
            if (editBuild) shown.Add(item.StringTemplateId);
            else if (item is not Magazine) RememberLooseStashCopy(shown, item, stash);
        }
        return Missing(slot, shown, equipment: false);
    }

    private static void RememberLooseStashCopy(HashSet<string> shown, Item item, Stash stash)
    {
        var id = item.StringTemplateId;
        // A part on a stashed weapon is also a stash descendant. Only a part in a grid is a spare.
        if (!shown.Contains(id) && GearClient.Unlocked.Contains(id) &&
            item.CurrentAddress?.TryCast<GridItemAddress>() != null && item.IsChildOf(stash) &&
            MatchesPreview(Get(id), item, equipment: false)) shown.Add(id);
    }

    private static bool MatchesPreview(Item? preview, Item? owned, bool equipment)
    {
        if (!equipment && preview is ArmorPlate plate && owned is ArmorPlate other &&
            (plate.Repairable?.Durability != other.Repairable?.Durability ||
             plate.Repairable?.MaxDurability != other.Repairable?.MaxDurability)) return false;
        return PresetItems.SameBuild(preview, owned);
    }

    private static IEnumerable<Item> Missing(Slot slot, HashSet<string>? shown, bool equipment)
    {
        foreach (var id in CandidateTemplates(slot))
        {
            if (shown != null && shown.Contains(id)) continue;
            var item = Get(id);
            if (item == null || !slot.CanAccept(item)) continue;
            if ((equipment || item is not Magazine) && MatchesPreview(item, slot.ContainedItem, equipment)) continue;
            if (equipment && item is Weapon weapon)
            {
                using var missing = weapon.MissingVitalParts.GetEnumerator();
                if (missing.MoveNext()) continue;
            }
            yield return item;
        }
    }

    private static IEnumerable<string> CandidateTemplates(Slot slot)
    {
        // Attachment slots often list only concrete template IDs. Avoid creating every unlocked preview
        // just to discard it. Base-class filters still go through EFT's normal CanAccept check below.
        foreach (var filter in slot.Filters ?? Array.Empty<ItemFilter>())
        {
            if (filter.Filter == null) continue;
            var concrete = true;
            foreach (var id in filter.Filter)
                if (JsonTypes.TypeTable.ContainsKey(id)) { concrete = false; break; }
            if (!concrete) continue;
            var seen = new HashSet<string>();
            foreach (var id in filter.Filter)
                if (GearClient.Unlocked.Contains(id) && seen.Add(id)) yield return id;
            yield break;
        }
        foreach (var id in GearClient.Unlocked) yield return id;
    }
}
