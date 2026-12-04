using System.Collections.Generic;
using System.Reflection;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.Insurance;
using EFT.UI.Screens;
using HarmonyLib;
using InsuranceScreen = EFT.UI.Matchmaker.MatchmakerInsuranceScreen.InsuranceScreenController;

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

[HarmonyPatch]
internal static class SkipInsuranceScreenPatch
{
    private static MethodBase TargetMethod() =>
        AccessTools.Method(typeof(InsuranceScreen), nameof(InsuranceScreen.ShowScreen), [typeof(EScreenState)]);

    private static bool Prefix(object __instance)
    {
        // ShowScreen is inherited and can also run for other controllers.
        if (__instance is not InsuranceScreen controller || !Settings.DisableInsurance.Value)
            return true;

        controller.ShowNextScreen();
        return false;
    }
}
