using System.Reflection;
using Comfort.Common;
using EFT.InventoryLogic;
using EFT.Trading;
using EFT.UI;
using EFT.UI.Ragfair;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace Liquidwarp.Catalogue.Client;

internal static class GearSales
{
    private const string SaleWarning = "This sale contains gear you can spawn.";

    internal static bool ContainsGear(Item? item, bool unlockedOnly = false)
    {
        if (item == null) return false;
        bool Included(Item part) => unlockedOnly ? GearClient.IsUnlocked(part) : GearClient.CoversTemplate(part);
        if (Included(item)) return true;
        if (item is ContainerCollection collection)
            foreach (var child in collection.GetAllItemsFromCollection())
                if (Included(child)) return true;
        return false;
    }

    private static string? SaleError(Item item)
    {
        if (ContainsGear(item, unlockedOnly: true)) return SaleWarning;
        if ((!GearClient.Ready || !GearClient.CurrentRead.IsCompleted) && ContainsGear(item))
        {
            GearClient.Refresh();
            return "Waiting for the gear catalogue. Try again in a moment.";
        }
        return null;
    }

    private sealed class OpenOffer : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(AddOfferWindow), nameof(AddOfferWindow.Show));

        [PatchPrefix]
        private static void Prefix(InventoryController inventoryController) => GearClient.Enter(inventoryController);
    }

    private sealed class SellQuote : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(Trader), nameof(Trader.GetUserItemPrice));

        [PatchPrefix]
        private static bool Prefix(Trader __instance, Item item, ref Il2CppSystem.Nullable<Trader.ItemPrice> __result)
        {
            if (!Settings.PreventTraderSelling.Value || !NativeIdentity.Same(__instance, TraderPurchases.CurrentTrader) ||
                !ContainsGear(item, unlockedOnly: true)) return true;
            __result = new Il2CppSystem.Nullable<Trader.ItemPrice>();
            return false;
        }
    }

    private sealed class Sell : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(Assortment), nameof(Assortment.Sell));

        [PatchPrefix]
        private static bool Prefix(Assortment __instance)
        {
            if (!Settings.PreventTraderSelling.Value || !NativeIdentity.Same(TraderPurchases.CurrentTrader?.CurrentAssortment, __instance)) return true;
            // EFT stages clones. Inspect the originals so changes after staging count.
            foreach (var item in __instance._clones.Values)
                if (SaleError(item) is { } error)
                {
                    GearClient.Warn(error);
                    return false;
                }
            return true;
        }
    }

    private sealed class SelectOffer : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(RagFair), nameof(RagFair.CanBeSelectedAtRagfair));

        [PatchPrefix]
        private static bool Prefix(Item item, ref string error, ref bool __result)
        {
            if (!Settings.PreventFleaListing.Value || !ContainsGear(item, unlockedOnly: true)) return true;
            error = SaleWarning;
            __result = false;
            return false;
        }
    }

    private sealed class ConfirmOffer : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(AddOfferWindow), nameof(AddOfferWindow.CheckRestrictions));

        [PatchPrefix]
        private static bool Prefix(AddOfferWindow __instance, ref IResult __result)
        {
            if (!Settings.PreventFleaListing.Value) return true;
            foreach (var item in __instance._offerContext.SelectedItems)
                if (SaleError(item) is { } error)
                {
                    __result = new FailedResult(error);
                    return false;
                }
            return true;
        }
    }
}
