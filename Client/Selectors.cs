using SPTushonka.Reflection.Il2Cpp;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using Comfort.Common;
using Diz.LanguageExtensions;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using EFT.UI.Screens;
using EFT.UI.WeaponModding;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace Liquidwarp.Catalogue.Client;

internal sealed class StashPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.DeclaredMethod(typeof(InventoryScreen), nameof(InventoryScreen.Show),
            [typeof(InventoryScreen.InventoryScreenController)]);

    [PatchPostfix]
    private static void Postfix(InventoryScreen __instance, InventoryScreen.InventoryScreenController controller)
    {
        var inventory = controller.InventoryController;
        if (!controller.InRaid && !controller.IsInventoryBlocked && inventory != null)
        {
            GearClient.Enter(inventory);
            if (controller.LootItem is Stash stash && NativeIdentity.Same(stash, controller.Session?.Profile?.Inventory?.Stash))
                StashDiscardButton.Bind(__instance, controller, __instance.UI);
        }
    }
}

internal sealed class EquipRowsPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.DeclaredMethod(typeof(ItemManipulator), nameof(ItemManipulator.GetItemsForAddress));

    [ThreadStatic] private static EquipItemWindow? _drawing;
    private static readonly HashSet<IntPtr> OpenWindows = new();

    private sealed class DrawPicker : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(EquipItemWindow), nameof(EquipItemWindow.RefreshItemViews));

        [PatchPrefix]
        private static void Prefix(EquipItemWindow __instance, out EquipItemWindow? __state)
        {
            __state = _drawing;
            _drawing = __instance;
        }

        [PatchFinalizer]
        private static void Finalizer(EquipItemWindow? __state) => _drawing = __state;
    }

    [PatchPostfix]
    private static void Postfix(ItemAddress itemAddress, InventoryController inventoryController,
        ref Il2CppSystem.Collections.Generic.IEnumerable<Item> __result)
    {
        var window = _drawing;
        if (window == null || !NativeIdentity.Same(itemAddress, window._itemAddress) ||
            !NativeIdentity.Same(inventoryController, window._inventoryController) || !GearClient.OutOfRaid) return;
        if (window.WindowContext != null && OpenWindows.Add(window.Pointer))
        {
            SubscribeToCatalogue(window);
            GearClient.Enter(inventoryController);
        }
        if (GearClient.ReadyFor(inventoryController))
            __result = PreviewRows.Equipment(__result, window._slot).ToIl2CppList();
    }

    private static void SubscribeToCatalogue(EquipItemWindow window)
    {
        var id = window.Pointer;
        void RequestRefresh() => window._refreshRequired = true;
        GearClient.Updated += RequestRefresh;
        window.UI.AddDisposable(destroy: () =>
        {
            GearClient.Updated -= RequestRefresh;
            OpenWindows.Remove(id);
        });
    }
}

internal sealed class EquipPreviewTagPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.DeclaredMethod(typeof(EquipItemWindow), nameof(EquipItemWindow.RefreshItemViews));

    [PatchPostfix]
    private static void Postfix(EquipItemWindow __instance)
    {
        if (__instance._viewList == null) return;
        foreach (var (item, row) in __instance._viewList)
        {
            if (!PreviewRows.IsPreview(item) || !(row is GridItemView view) || view == null) continue;
            if (__instance._placeHolder != null && __instance._placeHolder.activeSelf) __instance._placeHolder.SetActive(false);
            var label = view.TagName;
            if (label == null) continue;
            // EFT's text-only prefab leaves the panel field empty. Binding it also lets EFT
            // clear the tag the next time it lends this view to an owned item.
            if (view._tagColor == null)
            {
                if (!label.transform.parent.TryGetComponent(out UnityEngine.UI.Image color)) continue;
                view._tagColor = color;
            }

            label.text = "Spawn";
            label.gameObject.SetActive(true);
            var rect = view._tagColor.rectTransform;
            PlacePreviewTag(view, rect, Mathf.Max(60f, label.preferredWidth + 12f));
            rect.gameObject.SetActive(true);
        }
    }

    private static void PlacePreviewTag(GridItemView view, RectTransform rect, float width)
    {
        var anchorMin = rect.anchorMin;
        var anchorMax = rect.anchorMax;
        var size = rect.sizeDelta;
        var position = rect.anchoredPosition;
        var height = rect.rect.height;

        // Keep the native tag panel behind the item caption.
        rect.SetInsetAndSizeFromParentEdge(RectTransform.Edge.Left, 1f, width);
        rect.SetInsetAndSizeFromParentEdge(RectTransform.Edge.Top, 1f, height);

        // EFT can lend this row and its native tag panel to an owned item next.
        var binding = view.ItemContext;
        void Restore()
        {
            binding.OnDisposed -= Restore;
            if (rect == null) return;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
        }
        binding.OnDisposed += Restore;
    }
}

internal sealed class EquipAvailabilityPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.DeclaredMethod(typeof(EquipItemWindow), "EFT.InventoryLogic.SelectableItemContext.ISelectionContext.IsActive");

    [PatchPrefix]
    private static bool Prefix(EquipItemWindow __instance, ItemContext context, ref string? tooltip, ref bool __result)
    {
        if (!PreviewRows.IsPreview(context.Item) || GearClient.ReadyFor(__instance._inventoryController)) return true;
        tooltip = null;
        __result = false;
        return false;
    }
}

internal sealed class EquipSelectionPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.DeclaredMethod(typeof(EquipItemWindow), nameof(EquipItemWindow.ItemSelectedHandler));

    [PatchPrefix]
    private static bool Prefix(EquipItemWindow __instance, Item item)
    {
        if (!PreviewRows.IsPreview(item)) return true;
        if (GearClient.ReadyFor(__instance._inventoryController) &&
            ItemManipulator.EquipItemInSlot(__instance._slot, item, __instance._inventoryController, simulate: true).Succeeded)
            GearClient.Run(Equip(__instance, __instance._slot, item.TemplateId));
        return false;
    }

    private static async Task Equip(EquipItemWindow window, Slot slot, string template)
    {
        var lifetime = window.UI.CancellationToken;
        var before = slot.ContainedItem;
        var outcome = await StashSelection.IssueAndUse(template, GearClient.One, item =>
        {
            if (lifetime.IsCancellationRequested || window == null || !window.isActiveAndEnabled ||
                !NativeIdentity.Same(window._slot, slot) || !NativeIdentity.Same(before, slot.ContainedItem)) return false;
            window.ItemSelectedHandler(item);
            return !window.isActiveAndEnabled;
        });
        if (outcome == StashUseResult.InStash) GearClient.Warn("The new item is in your stash.");
    }
}

internal sealed class EquippedModdingSlotPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.DeclaredMethod(typeof(ModdingScreenSlotView), nameof(ModdingScreenSlotView.Show));

    [PatchPostfix]
    private static void Postfix(ModdingScreenSlotView __instance, IItemObserverScreen moddingScreen,
        CompoundItem item, Slot slot)
    {
        // Show disables pointer input on every equipped vital slot, even when the
        // inventory context menu allowed this weapon to be opened for modding.
        if (__instance._locked && ((Il2CppObjectBase)moddingScreen).TryCast<WeaponModdingScreen>() != null && item is Weapon && !slot.Locked &&
            !(item.CurrentAddress is SlotItemAddress address && address.Slot.Locked) && GearClient.OutOfRaid)
            __instance.SetLockedStatus(false);
    }
}

internal sealed class ReplaceModdingPartPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.DeclaredMethod(typeof(WeaponModdingManipulation), nameof(WeaponModdingManipulation.Select),
            [typeof(Item), typeof(Slot), typeof(bool), typeof(Error).MakeByRefType()]);

    // EFT inlines the dropdown helpers in both the hover and click handlers.
    [HarmonyPriority(Priority.First)]
    [PatchPrefix]
    private static bool Prefix(WeaponModdingManipulation __instance, Item? item, Slot slot, bool simulate,
        ref Error error, ref bool __result)
    {
        if (PreviewRows.IsPreview(item))
        {
            if (!GearClient.ReadyFor(__instance.InventoryController) || !GearClient.IsUnlocked(item))
            {
                error = new StringError("This unlocked part cannot be fitted here.");
                __result = false;
                return false;
            }
            if (!simulate)
            {
                __result = __instance.SelectCheck(item, slot, out error);
                if (__result) GearClient.Run(Install(__instance, slot, item.StringTemplateId));
                return false;
            }
        }
        return UseNativeSelection(__instance, item, slot, simulate, ref error, ref __result);
    }

    private static bool UseNativeSelection(WeaponModdingManipulation live, Item? item, Slot slot, bool simulate,
        ref Error error, ref bool result)
    {
        var previous = slot.ContainedItem;
        if (!GearClient.OutOfRaid) return true;
        // An open row can still reference an item removed by an inventory update.
        if ((item != null && item.CurrentAddress == null) || (previous != null && previous.CurrentAddress == null))
        {
            error = new StringError("This item is no longer available.");
            result = false;
            return false;
        }
        if (previous == null || NativeIdentity.Same(item, previous)) return true;

        var controller = live.InventoryController;
        var keep = !Settings.DiscardParts.Value || previous.TryCast<Magazine>() is { Count: > 0 };
        if (item == null)
        {
            if (keep) return true;
            var discard = ItemManipulator.Discard(previous, controller, simulate: true);
            error = discard.Error;
            result = discard.Succeeded;
            if (!simulate && result) GearClient.Run(SubmitDiscard(controller, discard));
            return false;
        }

        if (ItemManipulator.HasLockedContent(previous, out var locked))
        {
            error = locked;
            result = false;
            return false;
        }

        var inventory = controller.Inventory;
        var source = item.CurrentAddress.TryCast<GridItemAddress>();
        // A loaded magazine goes straight to the stash, including the cell freed by the incoming part.
        var destination = keep ? null : inventory.SortingTable?.Grid.FindLocationForItem(previous);
        destination ??= inventory.Stash?.Grid.FindLocationForItem(previous);
        if (destination == null && (!keep || NativeIdentity.Same(source?.Grid, inventory.Stash?.Grid))) destination = source;
        OperationResult swap = destination == null ? new NoFreeSpaceError(previous)
            : ItemManipulator.Swap(previous, destination, item, slot.CreateItemAddress(), controller, simulate: true);
        error = swap.Error;
        result = swap.Succeeded;
        if (!simulate && result && destination != null) GearClient.Run(ApplySwap(controller, swap, previous, destination, keep));
        return false;
    }

    private static async Task ApplySwap(InventoryController controller, OperationResult swap,
        Item previous, GridItemAddress destination, bool keep)
    {
        var result = await controller.TryRunNetworkTransaction(swap).AsManaged();
        if (result.Failed)
        {
            GearClient.Warn(result.Error);
            return;
        }
        if (!keep) await DiscardAt(controller, previous, destination);
    }

    private static async Task DiscardAt(InventoryController controller, Item part, ItemAddress expected)
    {
        // A delayed callback must never discard a part the player has since moved or reinstalled.
        if (!expected.Equals(part.CurrentAddress)) return;
        // The player may have loaded an empty magazine while the inventory queue was busy.
        if (part.TryCast<Magazine>() is { Count: > 0 })
        {
            var stash = controller.Inventory.Stash.Grid;
            if (NativeIdentity.Same(expected.Container, stash)) return;
            var cell = stash.FindLocationForItem(part);
            OperationResult move = cell == null ? new NoFreeSpaceError(part)
                : ItemManipulator.Move(part, cell, controller, simulate: true);
            var stored = await controller.TryRunNetworkTransaction(move).AsManaged();
            if (stored.Failed) GearClient.Warn($"Could not move the loaded magazine to your stash: {stored.Error}");
            return;
        }
        await SubmitDiscard(controller, ItemManipulator.Discard(part, controller, simulate: true));
    }

    internal static async Task SubmitDiscard(InventoryController controller, OperationResult discard)
    {
        var result = await controller.TryRunNetworkTransaction(discard).AsManaged();
        if (result.Failed) GearClient.Warn($"Could not discard the removed part: {result.Error}");
    }

    private static async Task Install(WeaponModdingManipulation selector, Slot slot, string template)
    {
        var screens = EftScreenManager.Instance;
        var controller = ((Il2CppObjectBase)screens.CurrentScreenController)?.TryCast<WeaponModdingScreen.WeaponModdingScreenController>();
        if (controller == null) return;
        var screen = controller.Screen;
        bool Current() => NativeIdentity.Same(screens.CurrentScreenController, controller) && !controller.Closed &&
            screen != null && screen.isActiveAndEnabled && NativeIdentity.Same(screen._manipulation, selector);
        if (!Current()) return;
        var lifetime = screen.UI.CancellationToken;
        var previous = slot.ContainedItem;
        var target = screen.Item;
        var outcome = await StashSelection.IssueAndUse(template, GearClient.One, item =>
        {
            if (lifetime.IsCancellationRequested || !Current() || !GearClient.ReadyFor(controller.InventoryController)) return false;
            var parent = slot.ParentItem;
            if (!NativeIdentity.Same(screen.Item, target) ||
                !NativeIdentity.Same(slot.ContainedItem, previous) || parent == null ||
                (!NativeIdentity.Same(parent, target) && !parent.IsChildOf(target)) ||
                !selector.Select(item, slot, simulate: false, out _)) return false;
            screen.WeaponUpdate();
            return true;
        }, discardParts: previous == null ? null : static () => Settings.DiscardParts.Value);
        if (outcome == StashUseResult.InStash) GearClient.Warn("The part could not be installed. It is in your stash.");
    }
}

internal sealed class ModdingDropdown : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.DeclaredMethod(typeof(DropDownMenu), nameof(DropDownMenu.Show),
            [typeof(ModdingSelectableItemContext), typeof(ModdingScreenSlotView), typeof(ItemController)]);

    [PatchPostfix]
    private static void Postfix(DropDownMenu __instance, ModdingSelectableItemContext itemContext, ModdingScreenSlotView slotView)
    {
        var inventory = slotView._inventoryController;
        if (!GearClient.ReadyFor(inventory)) return;
        var owner = (Il2CppObjectBase)itemContext.ModdingSelectionContext;
        var editBuild = owner.TryCast<EditBuildScreen>() != null;
        if (!editBuild && owner.TryCast<WeaponModdingScreen>() == null) return;

        // Show has collected all native choices, including an empty list for an unowned attachment.
        foreach (var preview in PreviewRows.MissingMods(__instance._itemsCollection, itemContext.Slot, inventory.Inventory.Stash, editBuild))
            __instance.CreateDropdownModdingItemView(itemContext, preview, inventory, __instance._itemsContainer);
    }
}
