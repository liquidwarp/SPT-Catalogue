using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace Liquidwarp.Catalogue.Client;

internal static partial class Ammunition
{
    internal static async Task Open(Weapon weapon)
    {
        var position = ItemUiContext.Instance.ContextMenu.transform.position;
        // The originating dynamic button closes its menu after the callback returns.
        await Task.Yield();
        if (!Supplies.Owned(weapon)) return;
        var rows = new List<SupplyMenu.Row>();
        foreach (var template in Supplies.Templates())
            if (template is AmmoTemplate && PreviewRows.Get(template.StringId) is Ammo ammo && Compatible(weapon, ammo))
                rows.Add(SupplyMenu.Choice(template, null, () => Supplies.Owned(weapon) && Compatible(weapon, ammo)));
        SupplyMenu.Show(position, rows, () => Supplies.Owned(weapon));
    }

    private sealed class LoadMenu : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Constructor(typeof(LoadMagContextInteractions),
            [typeof(Magazine), typeof(ItemContext), typeof(ItemUiContext)]);

        [PatchPostfix]
        private static void Postfix(LoadMagContextInteractions __instance, Magazine magazine)
        {
            if (!GearClient.Categories.Ammunition || !CanLoad(magazine)) return;
            foreach (var template in Supplies.Templates())
            {
                if (template is not AmmoTemplate || PreviewRows.Get(template.StringId) is not Ammo ammo ||
                    !magazine.CheckCompatibility(ammo)) continue;
                var id = template.StringId;
                SupplyMenu.AddChoice(__instance._dynamicInteractions, MyModInfo.MOD_GUID + id,
                    "Spawn · " + ammo.LocalizedName(), () => GearClient.Run(Fill(magazine, ammo)));
                __instance._hasCompatibleAmmo = true;
            }
        }
    }
}
