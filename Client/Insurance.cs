using System.Reflection;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.Insurance;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace Liquidwarp.Catalogue.Client;

internal sealed class InsuranceMenuPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.DeclaredMethod(typeof(ItemContextInteractionsSwitcher), nameof(ItemContextInteractionsSwitcher.IsActive));

    [PatchPostfix]
    private static void Postfix(EItemInfoButton button, ref bool __result)
    {
        if (button == EItemInfoButton.Insure && Settings.DisableInsurance.Value)
            __result = false;
    }
}

internal sealed class InsuranceEligibilityPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.DeclaredMethod(typeof(InsuranceCompany), nameof(InsuranceCompany.ItemTypeAvailableForInsurance), [typeof(Item)]);

    [PatchPostfix]
    private static void Postfix(ref bool __result)
    {
        if (Settings.DisableInsurance.Value)
            __result = false;
    }
}

internal sealed class InsuredItemEligibilityPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.DeclaredMethod(typeof(InsuranceCompany), nameof(InsuranceCompany.ItemTypeAvailableForInsurance), [typeof(InsuredItem)]);

    [PatchPostfix]
    private static void Postfix(ref bool __result)
    {
        if (Settings.DisableInsurance.Value)
            __result = false;
    }
}

internal sealed class SkipInsuranceScreenPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.DeclaredMethod(typeof(MatchmakerOperation), nameof(MatchmakerOperation.CanShowInsuranceScreen));

    [PatchPostfix]
    private static void Postfix(ref bool __result)
    {
        if (Settings.DisableInsurance.Value)
            __result = false;
    }
}
