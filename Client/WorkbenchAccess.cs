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

    internal static bool Grants(EBonusType type) =>
        type == EBonusType.UnlockWeaponModification && Settings.EarlyWorkbench.Value && GearClient.OutOfRaid;

    [PatchPostfix]
    private static void Postfix(EBonusType type, ref bool __result)
    {
        if (!__result && Grants(type))
            __result = true;
    }
}

internal sealed class EditBuildTaskBarPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.DeclaredMethod(typeof(MenuTaskBar), nameof(MenuTaskBar.InitBonusController));

    // Init calls the patched HasBonus. Later bonus events update the button separately.
    [PatchPostfix]
    private static void Postfix(MenuTaskBar __instance, BonusController bonusController)
    {
        Il2CppSystem.Action<bool, EBonusType> listener = (System.Action<bool, EBonusType>)OnChanged;
        bonusController.add_OnBonusChanged(listener);
        __instance._bonusDisposables.AddDisposable(destroy: () => bonusController.remove_OnBonusChanged(listener));

        void OnChanged(bool active, EBonusType type)
        {
            if (!active && WeaponModificationBonusPatch.Grants(type))
                __instance.BonusChangedHandler(true, type);
        }
    }
}
