using System.Collections.Generic;
using System.Reflection;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using EFT.UI.WeaponModding;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;
using SPTushonka.Reflection.Patching;

namespace Liquidwarp.Catalogue.Client;

internal sealed class EditBuildCarts : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.DeclaredMethod(typeof(ModdingSelectableItemView), nameof(ModdingSelectableItemView.NewModdingSelectableItemView));

    [System.ThreadStatic] private static Batch? _batch;

    // The stock list and the missing fitted occurrences are shared only while EFT is drawing these rows.
    private sealed class Draw : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.Method(typeof(EditBuildScreen), "CreateModSlotViews");

        [PatchPrefix]
        internal static void Prefix(Il2CppObjectBase __instance, object __0, out Batch? __state)
        {
            __state = _batch;
            // CreateModSlotViews can receive the shared ItemObserveScreen wrapper for either editor.
            var owner = __0 is ModdingSelectableItemContext context
                ? (Il2CppObjectBase)context.ModdingSelectionContext
                : __instance;
            var screen = owner?.TryCast<EditBuildScreen>();
            _batch = screen != null && GearClient.ReadyFor(screen.InventoryController) && screen.Item is Weapon plan
                ? new Batch(screen, plan) : null;
        }

        [PatchFinalizer]
        private static void Finalizer(Batch? __state) => _batch = __state;
    }

    private sealed class DrawDropdown : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(DropDownMenu), nameof(DropDownMenu.Show),
                [typeof(ModdingSelectableItemContext), typeof(ModdingScreenSlotView), typeof(ItemController)]);

        [PatchPrefix]
        private static void Prefix(Il2CppObjectBase __instance, object __0, out Batch? __state) =>
            Draw.Prefix(__instance, __0, out __state);

        [PatchFinalizer]
        private static void Finalizer(Batch? __state) => _batch = __state;
    }

    internal sealed class Batch
    {
        internal readonly EditBuildScreen Screen;
        private readonly Weapon _plan;
        private readonly BuildSupplies? _supplies;
        private List<Mod>? _missing;

        internal Batch(EditBuildScreen screen, Weapon plan)
        {
            Screen = screen;
            _plan = plan;
            if (!BuildAssembly.CanSupplyBody(screen, plan))
                _supplies = new BuildSupplies(screen, screen._itemBody as Weapon);
        }

        internal EEditBuildItemAvailability Availability(Slot slot, Mod option)
        {
            if (GearClient.IsUnlocked(option) || !NeedsCopy(slot, option)) return EEditBuildItemAvailability.InInventory;
            // The owned-only selector omits trader data. Use Edit Build's full list for a short copy.
            return Screen._useAllManipulation?.GetItemAvailability(option) == EEditBuildItemAvailability.AvailableFromMerchants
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

    [PatchPostfix]
    private static void Postfix(ModdingSelectableItemView __instance, Item item, ModdingSelectableItemContext sourceContext)
    {
        if (sourceContext.ModdingSelectionContext.TryCast<EditBuildScreen>() is not { } screen || sourceContext.Slot == null ||
            item is not Mod mod || !GearClient.ReadyFor(screen.InventoryController) || screen.Item is not Weapon plan) return;
        var batch = _batch != null && NativeIdentity.Same(_batch.Screen, screen) ? _batch : new Batch(screen, plan);
        SetIcons(__instance, batch.Availability(sourceContext.Slot, mod));
    }

    internal static void RefreshVisible(EditBuildScreen screen)
    {
        if (screen.Item is not Weapon plan) return;
        var batch = new Batch(screen, plan);
        foreach (var view in screen.GetComponentsInChildren<ModdingSelectableItemView>())
        {
            if (view.Item is not Mod mod || view.ItemContext is not ModdingSelectableItemContext context ||
                !NativeIdentity.Same(context.ModdingSelectionContext, screen) || context.Slot == null) continue;
            SetIcons(view, batch.Availability(context.Slot, mod));
        }
    }

    private static void SetIcons(ModdingSelectableItemView view, EEditBuildItemAvailability availability)
    {
        view._availableFromMerchants.SetActive(availability == EEditBuildItemAvailability.AvailableFromMerchants);
        view._notAvailable.SetActive(availability == EEditBuildItemAvailability.NotAvailable);
    }
}
