using System.Collections.Generic;
using System.Reflection;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.Insurance;
using HarmonyLib;

namespace Liquidwarp.Catalogue.Client;

[HarmonyPatch(typeof(ItemContextInteractionsSwitcher), nameof(ItemContextInteractionsSwitcher.IsActive))]
internal static class InsuranceMenuPatch
{
    private static void Postfix(EItemInfoButton button, ref bool __result)
    {
        if (button == EItemInfoButton.Insure && Settings.DisableInsurance.Value)
            __result = false;
    }
}

[HarmonyPatch]
internal static class InsuranceEligibilityPatch
{
    private static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(InsuranceCompany), nameof(InsuranceCompany.ItemTypeAvailableForInsurance), [typeof(Item)]);
        yield return AccessTools.Method(typeof(InsuranceCompany), nameof(InsuranceCompany.ItemTypeAvailableForInsurance), [typeof(InsuredItem)]);
    }

    private static void Postfix(ref bool __result)
    {
        if (Settings.DisableInsurance.Value)
            __result = false;
    }
}

[HarmonyPatch(typeof(MatchmakerOperation), nameof(MatchmakerOperation.CanShowInsuranceScreen))]
internal static class SkipInsuranceScreenPatch
{
    private static void Postfix(ref bool __result)
    {
        if (Settings.DisableInsurance.Value)
            __result = false;
    }
}
