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

internal sealed class InventoryActions : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.Constructor(typeof(BaseInventoryItemContextInteractions),
            [typeof(ItemContext), typeof(ItemUiContext), typeof(Il2CppReferenceArray<CompoundItem>), typeof(Il2CppSystem.Action)]);

    [PatchPostfix]
    private static void Postfix(BaseInventoryItemContextInteractions __instance)
    {
        // EFT inlines the inventory menu's derived constructor. The matching menu also calls this base constructor.
        if (__instance.TryCast<InventoryItemContextInteractions>() == null ||
            __instance.Item is not Weapon weapon || !Supplies.Owned(weapon)) return;
        __instance.AddDynamicInteraction(MyModInfo.MOD_GUID + ".ammo", "Spawn ammunition",
            (Action)(() => GearClient.Run(Ammunition.Open(weapon))));
        SpareMagazines.AddActions(__instance, weapon);
    }
}

internal static class SpareMagazines
{
    internal static void AddActions(BaseInventoryItemContextInteractions menu, Weapon weapon)
    {
        if (UnlockedMagazine(weapon) is not { } magazine) return;
        var template = magazine.StringTemplateId;
        menu.AddDynamicInteraction(MyModInfo.MOD_GUID + ".spareMagazines", "Spawn spare magazines",
            (Action)(() => GearClient.Run(SpawnCopies(weapon, template, null))), ResourcesCache.Pop<Sprite>("Characteristics/Icons/UnloadAmmo"));
        if (magazine.Count == 0 || magazine is CylinderMagazine) return;
        foreach (var round in magazine.Cartridges.Items)
            if (!GearClient.IsUnlocked(round)) return;
        var source = magazine.Id;
        menu.AddDynamicInteraction(MyModInfo.MOD_GUID + ".loadedSpares", "Spawn loaded spare magazines",
            (Action)(() => GearClient.Run(SpawnCopies(weapon, template, source))));
    }

    private static Magazine? UnlockedMagazine(Weapon weapon)
    {
        if (!Supplies.Owned(weapon) ||
            weapon.GetMagazineSlot() is not { Locked: false } slot || slot.ContainedItem?.TryCast<Magazine>() is not { } magazine)
            return null;

        if (magazine.ReloadMagType is not (Weapon.EReloadMode.ExternalMagazine or Weapon.EReloadMode.ExternalMagazineWithInternalReloadSupport))
            return null;
        return GearClient.IsUnlocked(magazine) ? magazine : null;
    }

    private static async Task SpawnCopies(Weapon weapon, string template, string? source)
    {
        if (UnlockedMagazine(weapon) is not { } magazine || magazine.StringTemplateId != template ||
            (source != null && magazine.Id != source))
        {
            GearClient.Warn("Spare magazines are unavailable. Reopen the weapon menu.");
            return;
        }

        var request = new SpawnLine { TemplateId = template, Quantity = SpareCount(magazine), CopyLoadFrom = source };
        var spares = await GearClient.Spawn(new[] { request });
        if (spares is { Count: > 0 })
        {
            var noun = spares.Count == 1 ? "magazine" : "magazines";
            NotificationManager.DisplayMessageNotification($"Spawned {spares.Count} spare {noun} in your stash.");
        }
    }

    private static int SpareCount(Magazine magazine) => (magazine.Template.Width, magazine.Template.Height) switch
    {
        (1, 1) => 3,
        (1, 2 or 3) or (2 or 3, 1) => 2,
        _ => 1
    };
}
