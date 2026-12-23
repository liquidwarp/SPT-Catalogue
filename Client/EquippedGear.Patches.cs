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

internal static partial class EquippedGear
{
    private static bool CanEdit(Item item) =>
        Settings.ModifyEquippedGear.Value && !InGameStatus.InRaid && GearClient.OutOfRaid &&
        IsEditable(item, GearClient.Inventory?.Inventory?.Equipment);

    private static bool CanEditWeapon(Item item) => item.TryCast<Weapon>() != null && CanEdit(item);

    private sealed class Menu : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(ItemContextInteractionsSwitcher), nameof(ItemContextInteractionsSwitcher.IsInteractive));

        [PatchPostfix]
        private static void Postfix(ItemContextInteractionsSwitcher __instance, EItemInfoButton button, ref IResult __result)
        {
            if (button is not (EItemInfoButton.Modding or EItemInfoButton.EditBuild) || __result is not { Succeed: false })
                return;

            var item = __instance._item;
            if (Allows(item, button, __result.Error) && CanEdit(item))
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
            if (__result.Key != EModLockedState.RaidLock || slot.Locked || !CanEditWeapon(__instance._item))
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
            if (__instance._locked && !slot.Locked && moddingScreen.TryCast<WeaponModdingScreen>() != null && CanEditWeapon(item))
                __instance.SetLockedStatus(false);
        }
    }
}
