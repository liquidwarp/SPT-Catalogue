using System;
using System.Threading.Tasks;
using EFT.InventoryLogic;
using EFT.UI;
using SPTushonka.Reflection.Il2Cpp;

namespace Liquidwarp.Catalogue.Client;

internal static partial class Ammunition
{
    internal static bool Compatible(Weapon weapon, Ammo ammo)
    {
        if (weapon.HasChambers)
        {
            foreach (var chamber in weapon.Chambers)
                if (chamber.CanAccept(ammo)) return true;
            return false;
        }
        return weapon.GetCurrentMagazine()?.CheckCompatibility(ammo) ?? weapon.AmmoCaliber == ammo.Caliber;
    }

    private static bool CanLoad(Magazine magazine) =>
        Supplies.Owned(magazine) && magazine.PinLockState != EItemPinLockState.Locked && magazine.Count < magazine.MaxCount;

    private static bool AvailableStack(Ammo ammo)
    {
        var context = ItemUiContext.Instance;
        return context != null && Supplies.Owned(ammo) &&
            ammo.CurrentAddress is GridItemAddress address &&
            NativeIdentity.Same(address.Container, GearClient.Inventory!.Inventory.Stash.Grid) &&
            context.IsAvailable(ammo);
    }

    internal static async Task Fill(Magazine magazine, Ammo model)
    {
        if (!CanLoad(magazine) || !magazine.CheckCompatibility(model)) return;
        var needed = magazine.MaxCount - magazine.Count;
        var stacks = await GearClient.Spawn([new() { TemplateId = model.StringTemplateId, Quantity = needed }]);
        if (stacks == null) return;
        foreach (var stack in stacks)
        {
            if (!CanLoad(magazine) || stack is not Ammo ammo || !AvailableStack(ammo) || !magazine.CheckCompatibility(ammo)) break;
            var count = Math.Min(ammo.StackObjectsCount, magazine.MaxCount - magazine.Count);
            if (count <= 0) break;
            var result = await GearClient.Inventory!.LoadMagazine(ammo, magazine, count).AsManaged();
            if (result.Failed) break;
        }
        if (Supplies.Owned(magazine) && magazine.Count < magazine.MaxCount)
            GearClient.Warn("Could not finish loading. Check the magazine and your stash.");
    }
}
