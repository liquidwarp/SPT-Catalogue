using System.Reflection;
using Comfort.Common;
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

    internal static bool Blocks(EItemInfoButton button) =>
        button == EItemInfoButton.Insure && Settings.DisableInsurance.Value;

    [PatchPostfix]
    private static void Postfix(EItemInfoButton button, ref bool __result)
    {
        if (Blocks(button))
            __result = false;
    }
}

internal sealed class InsuranceEligibilityPatch : ModulePatch
{
    // EFT inlines the Item overload into the context menu's interaction check.
    protected override MethodBase GetTargetMethod() =>
        AccessTools.DeclaredMethod(typeof(ItemContextInteractionsSwitcher), nameof(ItemContextInteractionsSwitcher.IsInteractive));

    [PatchPrefix]
    private static bool Prefix(EItemInfoButton button, ref IResult __result)
    {
        if (!InsuranceMenuPatch.Blocks(button)) return true;
        __result = new FailedResult("Insurance is disabled.");
        return false;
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
