using EFT;
using EFT.UI;
using HarmonyLib;

namespace Liquidwarp.BottomlessRack.Client;

[HarmonyPatch(typeof(BonusController), nameof(BonusController.HasBonus))]
internal static class WeaponModificationBonusPatch
{
    private static void Postfix(EBonusType type, ref bool __result)
    {
        if (type == EBonusType.UnlockWeaponModification && !__result && Settings.EarlyWorkbench.Value && GearClient.OutOfRaid)
            __result = true;
    }
}

[HarmonyPatch(typeof(MenuTaskBar), nameof(MenuTaskBar.BonusChangedHandler))]
internal static class EditBuildTaskBarPatch
{
    // The taskbar caches bonus events separately from the inventory context menu's HasBonus query.
    private static void Prefix(EBonusType bonusType, ref bool isActive)
    {
        if (bonusType == EBonusType.UnlockWeaponModification && Settings.EarlyWorkbench.Value && GearClient.OutOfRaid)
            isActive = true;
    }
}
