using System.Reflection;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using EFT.UI.WeaponModding;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using PreviewLoad = EFT.UI.WeaponModding.WeaponPreview.__c__DisplayClass23_0;

namespace Liquidwarp.Catalogue.Client;

internal sealed partial class EditBuildCarts : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.DeclaredMethod(typeof(ModdingSelectableItemView), nameof(ModdingSelectableItemView.NewModdingSelectableItemView));

    private struct DrawState
    {
        public bool Active;
        public Batch? Batch;
    }

    [System.ThreadStatic] private static DrawState _draw;

    // The preview completion invokes CreateModSlotViews on the shared ItemObserveScreen base.
    // Start counting only when the first Edit Build row actually binds.
    private sealed class Draw : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(PreviewLoad), nameof(PreviewLoad.Method_Internal_Void_Token_IEasyBundle_0));

        [PatchPrefix]
        internal static void Prefix(out DrawState __state)
        {
            __state = _draw;
            _draw = new DrawState { Active = true };
        }

        [PatchFinalizer]
        private static void Finalizer(DrawState __state) => _draw = __state;
    }

    private sealed class DrawDropdown : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(DropDownMenu), nameof(DropDownMenu.Show),
                [typeof(ModdingSelectableItemContext), typeof(ModdingScreenSlotView), typeof(ItemController)]);

        [PatchPrefix]
        private static void Prefix(out DrawState __state) => Draw.Prefix(out __state);

        [PatchFinalizer]
        private static void Finalizer(DrawState __state) => _draw = __state;
    }

    [PatchPostfix]
    private static void Postfix(ModdingSelectableItemView __instance, Item item, ModdingSelectableItemContext sourceContext)
    {
        if (!GearClient.Categories.Gear || sourceContext.ModdingSelectionContext.TryCast<EditBuildScreen>() is not { } screen || sourceContext.Slot == null ||
            item is not Mod mod || !GearClient.ReadyFor(screen.InventoryController) || screen.Item is not Weapon plan) return;
        var batch = _draw.Batch;
        if (batch == null || !NativeIdentity.Same(batch.Screen, screen))
        {
            batch = new Batch(screen, plan);
            if (_draw.Active) _draw.Batch = batch;
        }
        SetIcons(__instance, batch.Availability(sourceContext.Slot, mod));
    }

    internal static void RefreshVisible(EditBuildScreen screen)
    {
        if (!GearClient.Categories.Gear || screen.Item is not Weapon plan) return;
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
