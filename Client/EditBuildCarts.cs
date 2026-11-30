using System.Collections.Generic;
using System.Reflection;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using EFT.UI.WeaponModding;
using HarmonyLib;

namespace Liquidwarp.Catalogue.Client;

[HarmonyPatch(typeof(ModdingSelectableItemView), nameof(ModdingSelectableItemView.NewModdingSelectableItemView))]
internal static class EditBuildCarts
{
    private static readonly AccessTools.FieldRef<EditBuildScreen, EditBuildManipulation> AllParts =
        AccessTools.FieldRefAccess<EditBuildScreen, EditBuildManipulation>("_useAllManipulation");
    private static Batch _batch;

    // The stock list and the missing fitted occurrences are shared only while EFT is drawing these rows.
    [HarmonyPatch]
    private static class Draw
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(EditBuildScreen), "CreateModSlotViews");
            yield return AccessTools.Method(typeof(DropDownMenu), nameof(DropDownMenu.Show),
                new[] { typeof(ModdingSelectableItemContext), typeof(ModdingScreenSlotView), typeof(ItemController) });
        }

        private static void Prefix(object __instance, object __0, out Batch __state)
        {
            __state = _batch;
            var screen = __instance as EditBuildScreen;
            if (screen == null && __0 is ModdingSelectableItemContext context)
                screen = context.ModdingSelectionContext as EditBuildScreen;
            _batch = screen != null && GearClient.ReadyFor(screen.InventoryController) && BuildAssembly.Plan(screen) is Weapon plan
                ? new Batch(screen, plan) : null;
        }

        private static void Finalizer(Batch __state) => _batch = __state;
    }

    internal sealed class Batch
    {
        internal readonly EditBuildScreen Screen;
        private readonly Weapon _plan;
        private readonly BuildSupplies _supplies;
        private List<Mod> _missing;

        internal Batch(EditBuildScreen screen, Weapon plan)
        {
            Screen = screen;
            _plan = plan;
            if (!BuildAssembly.CanSupplyBody(screen, plan))
                _supplies = new BuildSupplies(screen, BuildAssembly.Target(screen) as Weapon);
        }

        internal EEditBuildItemAvailability Availability(Slot slot, Mod option)
        {
            if (GearClient.IsUnlocked(option) || !NeedsCopy(slot, option)) return EEditBuildItemAvailability.InInventory;
            // The owned-only selector omits trader data. Use Edit Build's full list for a short copy.
            return AllParts(Screen)?.GetItemAvailability(option) == EEditBuildItemAvailability.AvailableFromMerchants
                ? EEditBuildItemAvailability.AvailableFromMerchants : EEditBuildItemAvailability.NotAvailable;
        }

        private bool NeedsCopy(Slot slot, Mod option)
        {
            if (_supplies == null) return true;
            if (slot.ContainedItem is Mod fitted && fitted.TemplateId == option.TemplateId)
            {
                _missing ??= _supplies.Missing(_plan);
                return _missing.Contains(fitted);
            }
            // Reserve copies used elsewhere in the proposed build before offering this alternative as free.
            foreach (var missing in _supplies.Missing(_plan, slot, option))
                if (missing.TemplateId == option.TemplateId) return true;
            return false;
        }
    }

    private static void Postfix(ModdingSelectableItemView __instance, Item item, ModdingSelectableItemContext sourceContext)
    {
        if (sourceContext.ModdingSelectionContext is not EditBuildScreen screen || sourceContext.Slot == null ||
            item is not Mod mod || !GearClient.ReadyFor(screen.InventoryController) || BuildAssembly.Plan(screen) is not Weapon plan) return;
        var batch = _batch != null && ReferenceEquals(_batch.Screen, screen) ? _batch : new Batch(screen, plan);
        SetIcons(__instance, batch.Availability(sourceContext.Slot, mod));
    }

    internal static void RefreshVisible(EditBuildScreen screen, bool hideCoveredOnly)
    {
        if (BuildAssembly.Plan(screen) is not Weapon plan) return;
        var batch = new Batch(screen, plan);
        foreach (var view in screen.GetComponentsInChildren<ModdingSelectableItemView>())
        {
            if (view.Item is not Mod mod || view.ItemContext is not ModdingSelectableItemContext context ||
                !ReferenceEquals(context.ModdingSelectionContext, screen) || context.Slot == null) continue;
            var availability = batch.Availability(context.Slot, mod);
            // Choo² may already have replaced a shortage icon with a price on this binding.
            if (!hideCoveredOnly || availability == EEditBuildItemAvailability.InInventory) SetIcons(view, availability);
        }
    }

    private static void SetIcons(ModdingSelectableItemView view, EEditBuildItemAvailability availability)
    {
        view._availableFromMerchants.SetActive(availability == EEditBuildItemAvailability.AvailableFromMerchants);
        view._notAvailable.SetActive(availability == EEditBuildItemAvailability.NotAvailable);
    }
}
