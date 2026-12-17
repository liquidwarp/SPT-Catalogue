using System.Reflection;
using EFT;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace Liquidwarp.Catalogue.Client;

internal sealed class WeaponModificationBonusPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.DeclaredMethod(typeof(BonusController), nameof(BonusController.HasBonus));

    [PatchPostfix]
    private static void Postfix(EBonusType type, ref bool __result)
    {
        if (type == EBonusType.UnlockWeaponModification && !__result && Settings.EarlyWorkbench.Value && GearClient.OutOfRaid)
            __result = true;
    }
}

internal sealed class EditBuildTaskBarPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.DeclaredMethod(typeof(MenuTaskBar), nameof(MenuTaskBar.BonusChangedHandler));

    // The taskbar caches bonus events separately from the inventory context menu's HasBonus query.
    [PatchPrefix]
    private static void Prefix(EBonusType bonusType, ref bool isActive)
    {
        if (bonusType == EBonusType.UnlockWeaponModification && Settings.EarlyWorkbench.Value && GearClient.OutOfRaid)
            isActive = true;
    }
}
