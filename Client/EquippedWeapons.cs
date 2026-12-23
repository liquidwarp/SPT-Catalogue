using System.Reflection;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using EFT.UI.WeaponModding;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using LockState = Il2CppSystem.Collections.Generic.KeyValuePair<EFT.UI.DragAndDrop.EModLockedState, EFT.UI.DragAndDrop.ModSlotView.TooltipData>;

namespace Liquidwarp.Catalogue.Client;

internal static class EquippedWeapons
{
    private static bool CanEdit(Item item)
    {
        if (!Settings.ModifyEquippedWeapons.Value || InGameStatus.InRaid || !GearClient.OutOfRaid)
            return false;

        if (item.TryCast<Weapon>() is not { } weapon || weapon.PinLockState == EItemPinLockState.Locked)
            return false;
        if (weapon.CurrentAddress.TryCast<SlotItemAddress>()?.Slot is not { Locked: false } slot)
            return false;

        return GearClient.Inventory?.Inventory?.Equipment is { } equipment &&
            NativeIdentity.Same(slot.ParentItem, equipment) &&
            NativeIdentity.Same(slot.ContainedItem, weapon);
    }

    private sealed class Menu : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(ItemContextInteractionsSwitcher), nameof(ItemContextInteractionsSwitcher.IsInteractive));

        // EFT checks Workbench access and inventory restrictions before the equipped-weapon denial.
        [PatchPostfix]
        private static void Postfix(ItemContextInteractionsSwitcher __instance, EItemInfoButton button, ref IResult __result)
        {
            if (button is EItemInfoButton.Modding or EItemInfoButton.EditBuild &&
                __result is { Succeed: false, Error: "You can't edit equipped weapon" } && CanEdit(__instance._item))
                __result = SuccessfulResult.New;
        }
    }

    private sealed class Inspect : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(ItemSpecificationPanel), nameof(ItemSpecificationPanel.GetModLockedState));

        [PatchPostfix]
        private static void Postfix(ItemSpecificationPanel __instance, Slot slot, ref LockState __result)
        {
            // Out of raid, EFT also uses RaidLock for an equipped weapon's vital parts.
            if (__result.Key != EModLockedState.RaidLock || slot.Locked || !CanEdit(__instance._item))
                return;

            var tooltip = __result.Value;
            tooltip.Error = string.Empty;
            __result = new LockState(EModLockedState.Unlocked, tooltip);
        }
    }

    private sealed class Modding : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(ModdingScreenSlotView), nameof(ModdingScreenSlotView.Show));

        [PatchPostfix]
        private static void Postfix(ModdingScreenSlotView __instance, IItemObserverScreen moddingScreen,
            CompoundItem item, Slot slot)
        {
            if (__instance._locked && !slot.Locked && moddingScreen.TryCast<WeaponModdingScreen>() != null && CanEdit(item))
                __instance.SetLockedStatus(false);
        }
    }
}
