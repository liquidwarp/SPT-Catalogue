using System;
using System.Reflection;
using System.Threading.Tasks;
using EFT;
using EFT.Communications;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.Utilities;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace Liquidwarp.Catalogue.Client;

internal sealed class SpareMagazines : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.Constructor(typeof(BaseInventoryItemContextInteractions),
            [typeof(ItemContext), typeof(ItemUiContext), typeof(Il2CppReferenceArray<CompoundItem>), typeof(Il2CppSystem.Action)]);

    [PatchPostfix]
    private static void Postfix(BaseInventoryItemContextInteractions __instance)
    {
        // EFT inlines the inventory menu's derived constructor. The matching menu also calls this base constructor.
        if (__instance.TryCast<InventoryItemContextInteractions>() == null ||
            __instance.Item?.TryCast<Weapon>() is not { } weapon || UnlockedMagazine(weapon) is not { } magazine) return;
        var template = magazine.StringTemplateId;
        __instance.AddDynamicInteraction(MyModInfo.MOD_GUID + ".spareMagazines", "Spawn spare magazines",
            (Action)(() => GearClient.Run(SpawnCopies(weapon, template))), ResourcesCache.Pop<Sprite>("Characteristics/Icons/UnloadAmmo"));
    }

    private static Magazine? UnlockedMagazine(Weapon weapon)
    {
        if (!GearClient.Ready || GearClient.Inventory == null || !NativeIdentity.Same(weapon.Owner, GearClient.Inventory) ||
            weapon.GetMagazineSlot() is not { Locked: false } slot || slot.ContainedItem?.TryCast<Magazine>() is not { } magazine)
            return null;

        if (magazine.ReloadMagType is not (Weapon.EReloadMode.ExternalMagazine or Weapon.EReloadMode.ExternalMagazineWithInternalReloadSupport))
            return null;
        return GearClient.IsUnlocked(magazine) ? magazine : null;
    }

    private static async Task SpawnCopies(Weapon weapon, string template)
    {
        var request = RequestedCopies(weapon, template);
        if (request == null)
        {
            GearClient.Warn("Spare magazines are unavailable. Reopen the weapon menu.");
            return;
        }

        var spares = await GearClient.Spawn(new[] { request });
        if (spares is { Count: > 0 })
        {
            var noun = spares.Count == 1 ? "magazine" : "magazines";
            NotificationManager.DisplayMessageNotification($"Spawned {spares.Count} spare {noun} in your stash.");
        }
    }

    private static SpawnLine? RequestedCopies(Weapon weapon, string template)
    {
        if (UnlockedMagazine(weapon) is not { } magazine || magazine.StringTemplateId != template) return null;
        var count = (magazine.Template.Width, magazine.Template.Height) switch
        {
            (1, 1) => 3,
            (1, 2 or 3) or (2 or 3, 1) => 2,
            _ => 1
        };
        return new SpawnLine { TemplateId = template, Quantity = count };
    }
}
