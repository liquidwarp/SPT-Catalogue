using System.Collections.Generic;
using EFT.InventoryLogic;
using EFT.UI;

namespace Liquidwarp.Catalogue.Client;

// One assembly click or one batch of Edit Build rows. Every projection starts with the same physical items.
internal sealed class BuildSupplies
{
    private readonly EditBuildScreen _screen;
    private readonly List<Mod> _installed;
    private Dictionary<string, List<Mod>>? _loose;

    internal BuildSupplies(EditBuildScreen screen, Weapon? target)
    {
        _screen = screen;
        _installed = target == null ? new List<Mod>() : Parts(target);
    }

    internal List<Mod> Missing(Weapon plan, Slot? changedSlot = null, Mod? candidate = null)
    {
        var required = Parts(plan, changedSlot, candidate);
        foreach (var installed in _installed) TakeFirst(required, installed, 0);
        if (required.Count == 0) return required;

        if (_loose == null)
        {
            _loose = new Dictionary<string, List<Mod>>();
            foreach (var item in _screen.InventoryController.Inventory.GetPlayerItems(EPlayerItems.Stash))
            {
                if (item is not Mod mod || mod.CurrentAddress?.TryCast<GridItemAddress>() == null || !_screen.IsAcceptableItem(mod)) continue;
                if (!_loose.TryGetValue(mod.StringTemplateId, out var copies))
                    _loose.Add(mod.StringTemplateId, copies = new List<Mod>());
                copies.Add(mod);
            }
        }

        // EFT takes loose copies in stash order. Only a selected copy can supply its fitted children.
        var used = new Dictionary<string, int>();
        for (int i = 0; i < required.Count;)
        {
            var id = required[i].StringTemplateId;
            used.TryGetValue(id, out var index);
            if (!_loose.TryGetValue(id, out var copies) || index == copies.Count)
            {
                i++;
                continue;
            }
            used[id] = index + 1;
            required.RemoveAt(i);
            UseChildren(copies[index], required, i);
        }
        return required;
    }

    internal static List<Mod> Parts(Weapon weapon, Slot? changedSlot = null, Mod? candidate = null)
    {
        var slots = new Stack<Slot>(weapon.Slots);
        foreach (var chamber in weapon.Chambers) slots.Push(chamber);

        // Follow the assembler's slot order with the dropdown candidate substituted in memory.
        var result = new List<Mod>();
        while (slots.Count > 0)
        {
            var slot = slots.Pop();
            var mod = slot.ContainedItem as Mod;
            if (changedSlot != null && NativeIdentity.Same(slot, changedSlot))
            {
                mod = candidate;
                changedSlot = null;
            }
            if (mod == null) continue;
            result.Add(mod);
            foreach (var child in mod.Slots) slots.Push(child);
        }
        return result;
    }

    private static void UseChildren(Mod parent, List<Mod> required, int start)
    {
        foreach (var slot in parent.Slots)
            if (slot.ContainedItem is Mod child && TakeFirst(required, child, start))
                UseChildren(child, required, start);
    }

    private static bool TakeFirst(List<Mod> required, Mod available, int start)
    {
        for (var i = start; i < required.Count; i++)
            if (required[i].TemplateId == available.TemplateId)
            {
                required.RemoveAt(i);
                return true;
            }
        return false;
    }
}

internal sealed partial class EditBuildCarts
{
    internal sealed class Batch
    {
        internal readonly EditBuildScreen Screen;
        private readonly Weapon _plan;
        private readonly BuildSupplies? _supplies;
        private List<Mod>? _missing;

        internal Batch(EditBuildScreen screen, Weapon plan)
        {
            Screen = screen;
            _plan = plan;
            if (!StandaloneBuild.CanSupplyBody(screen, plan))
                _supplies = new BuildSupplies(screen, screen._itemBody as Weapon);
        }

        internal EEditBuildItemAvailability Availability(Slot slot, Mod option)
        {
            if (GearClient.IsUnlocked(option) || !NeedsCopy(slot, option)) return EEditBuildItemAvailability.InInventory;
            // The owned-only selector omits trader data. Use Edit Build's full list for a short copy.
            return Screen._useAllManipulation?.GetItemAvailability(option) == EEditBuildItemAvailability.AvailableFromMerchants
                ? EEditBuildItemAvailability.AvailableFromMerchants : EEditBuildItemAvailability.NotAvailable;
        }

        private bool NeedsCopy(Slot slot, Mod option)
        {
            if (_supplies == null) return true;
            if (slot.ContainedItem is Mod fitted && fitted.TemplateId == option.TemplateId)
            {
                _missing ??= _supplies.Missing(_plan);
                return _missing.Contains(fitted);
            }
            // Reserve copies used elsewhere in the proposed build before offering this alternative as free.
            foreach (var missing in _supplies.Missing(_plan, slot, option))
                if (missing.TemplateId == option.TemplateId) return true;
            return false;
        }
    }
}
