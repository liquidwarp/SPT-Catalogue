using System.Runtime.CompilerServices;
using Comfort.Common;
using EFT.InventoryLogic;
using EFT.Trading;
using EFT.UI;
using EFT.UI.Ragfair;
using HarmonyLib;

namespace Liquidwarp.Catalogue.Client;

internal static class GearSales
{
    private const string SaleWarning = "This sale contains gear you can spawn.";
    private static readonly ConditionalWeakTable<ItemTemplate, StrongBox<bool>> Covered = new();

    internal static bool CoversTemplate(ItemTemplate template) => Covered.GetValue(template, Classify).Value;

    private static StrongBox<bool> Classify(ItemTemplate template)
    {
        if (template is WeaponTemplate { weapClass: GearCategories.SpecialWeaponClass }) return new(false);
        var included = false;
        if (template._type == NodeType.Item && !template.QuestItem && template.Width > 0 && template.Height > 0)
        {
            var parent = template;
            for (var depth = 0; parent != null && depth < GearCategories.MaxDepth; depth++, parent = parent.Parent)
            {
                var id = parent.StringId;
                if (GearCategories.Exclusions.Contains(id)) return new(false);
                included |= GearCategories.Families.Contains(id);
            }
        }
        return new(included);
    }

    internal static bool ContainsGear(Item item, bool unlockedOnly = false)
    {
        if (item == null) return false;
        bool Included(Item part) => unlockedOnly ? GearClient.IsUnlocked(part) : CoversTemplate(part.Template);
        if (Included(item)) return true;
        if (item is ContainerCollection collection)
            foreach (var child in collection.GetAllItemsFromCollection())
                if (Included(child)) return true;
        return false;
    }

    private static string SaleError(Item item)
    {
        if (ContainsGear(item, unlockedOnly: true)) return SaleWarning;
        if ((!GearClient.Ready || !GearClient.CurrentRead.IsCompleted) && ContainsGear(item))
        {
            GearClient.Refresh();
            return "Waiting for the gear catalogue. Try again in a moment.";
        }
        return null;
    }

    [HarmonyPatch(typeof(AddOfferWindow), nameof(AddOfferWindow.Show))]
    private static class OpenOffer
    {
        private static void Prefix(InventoryController inventoryController) => GearClient.Enter(inventoryController);
    }

    [HarmonyPatch(typeof(Trader), nameof(Trader.GetUserItemPrice))]
    private static class SellQuote
    {
        private static bool Prefix(Trader __instance, Item item, ref Il2CppSystem.Nullable<Trader.ItemPrice> __result)
        {
            if (!Settings.PreventTraderSelling.Value || !NativeIdentity.Same(__instance, TraderPurchases.CurrentTrader) ||
                !ContainsGear(item, unlockedOnly: true)) return true;
            __result = new Il2CppSystem.Nullable<Trader.ItemPrice>();
            return false;
        }
    }

    [HarmonyPatch(typeof(Assortment), nameof(Assortment.Sell))]
    private static class Sell
    {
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

    [HarmonyPatch(typeof(RagFair), nameof(RagFair.CanBeSelectedAtRagfair))]
    private static class SelectOffer
    {
        private static bool Prefix(Item item, ref string error, ref bool __result)
        {
            if (!Settings.PreventFleaListing.Value || !ContainsGear(item, unlockedOnly: true)) return true;
            error = SaleWarning;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(AddOfferWindow), nameof(AddOfferWindow.CheckRestrictions))]
    private static class ConfirmOffer
    {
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
