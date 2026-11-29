using System;
using System.Collections.Generic;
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
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Liquidwarp.Lootprint.Client;

internal static class PreviewRows
{
    private static readonly Dictionary<string, Item> ByTemplate = new Dictionary<string, Item>();
    internal static void Reset() => ByTemplate.Clear();
    internal static bool IsPreview(Item item) =>
        item != null && ByTemplate.TryGetValue(item.StringTemplateId, out var preview) && ReferenceEquals(item, preview);

    private static Item Get(string id)
    {
        if (ByTemplate.TryGetValue(id, out var item)) return item;
        var factory = Singleton<ItemFactory>.Instance;
        if (factory.ItemTemplates.ContainsKey(id))
        {
            try
            {
                item = GearClient.WeaponBuilds.TryGetValue(id, out var parts)
                    ? BuildWeapon(factory, id, parts)
                    : factory.CreateAndFillItem(id);
                var owner = new ItemController(item, factory.NextId, "Unlocked gear", false, EOwnerType.HideoutProduction);
                item.CurrentAddress = owner.CreateItemAddress();
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"Could not preview gear {id}: {ex.Message}");
                item = null;
            }
        }
        ByTemplate.Add(id, item);
        return item;
    }

    private static Item BuildWeapon(ItemFactory factory, string template, WeaponBuildPart[] parts)
    {
        if (parts.Length == 0 || parts[0].TemplateId != template || parts[0].ParentIndex != -1)
            throw new InvalidOperationException("Missing standard weapon root.");
        var items = new Item[parts.Length];
        for (var i = 0; i < parts.Length; i++)
        {
            var part = parts[i];
            var item = items[i] = factory.CreateItem(factory.NextId, part.TemplateId, null);
            if (i == 0) continue;
            if (part.ParentIndex < 0 || part.ParentIndex >= i || !(items[part.ParentIndex] is CompoundItem parent))
                throw new InvalidOperationException("Invalid standard weapon parent.");
            var slot = Array.Find(parent.Slots, s => s.ID == part.SlotId);
            if (slot == null || slot.ContainedItem != null || !slot.CanAccept(item))
                throw new InvalidOperationException($"Cannot mount {part.TemplateId} in {part.SlotId}.");
            slot.Add(item);
        }
        return items[0];
    }

    internal static IEnumerable<Item> Equipment(IEnumerable<Item> owned, Slot slot, Stash stash)
    {
        var shown = new HashSet<string>();
        foreach (var item in owned)
        {
            RememberStashCopy(shown, item, stash);
            yield return item;
        }
        foreach (var item in Missing(slot, shown, equipment: true)) yield return item;
    }

    internal static IEnumerable<Item> MissingMods(IEnumerable<Item> offered, Slot slot, Stash stash, bool editBuild)
    {
        var shown = new HashSet<string>();
        foreach (var item in offered)
        {
            if (editBuild) shown.Add(item.StringTemplateId);
            else RememberStashCopy(shown, item, stash);
        }
        return Missing(slot, shown, equipment: false);
    }

    private static void RememberStashCopy(HashSet<string> shown, Item item, Stash stash)
    {
        var id = item.StringTemplateId;
        if (!shown.Contains(id) && GearClient.Unlocked.Contains(id) && item.IsChildOf(stash) &&
            PresetItems.SameBuild(Get(id), item)) shown.Add(id);
    }

    private static IEnumerable<Item> Missing(Slot slot, HashSet<string> shown, bool equipment)
    {
        foreach (var id in CandidateTemplates(slot))
        {
            if (shown.Contains(id)) continue;
            var item = Get(id);
            if (item == null || !slot.CanAccept(item)) continue;
            var equipped = slot.ContainedItem;
            if (equipped?.TemplateId == item.TemplateId && (!equipment || PresetItems.SameBuild(item, equipped))) continue;
            if (equipment && item is Weapon weapon)
            {
                using var missing = weapon.MissingVitalParts.GetEnumerator();
                if (missing.MoveNext()) continue;
            }
            yield return item;
        }
    }

    private static IEnumerable<string> CandidateTemplates(Slot slot)
    {
        // Attachment slots often list only concrete template IDs. Avoid creating every unlocked preview
        // just to discard it. Base-class filters still go through EFT's normal CanAccept check below.
        foreach (var filter in slot.Filters ?? Array.Empty<ItemFilter>())
        {
            if (filter.Filter == null) continue;
            var concrete = true;
            foreach (var id in filter.Filter)
                if (JsonTypes.TypeTable.ContainsKey(id)) { concrete = false; break; }
            if (!concrete) continue;
            var seen = new HashSet<string>();
            foreach (var id in filter.Filter)
                if (GearClient.Unlocked.Contains(id) && seen.Add(id)) yield return id;
            yield break;
        }
        foreach (var id in GearClient.Unlocked) yield return id;
    }
}

[HarmonyPatch(typeof(InventoryScreen), nameof(InventoryScreen.Show), typeof(InventoryScreen.InventoryScreenController))]
internal static class StashPatch
{
    private static void Postfix(InventoryScreen __instance, InventoryScreen.InventoryScreenController controller, UIParent ___UI)
    {
        var inventory = controller.InventoryController;
        if (!controller.InRaid && !controller.IsInventoryBlocked && inventory != null)
        {
            GearClient.Enter(inventory);
            if (controller.LootItem is Stash stash && ReferenceEquals(stash, controller.Session?.Profile?.Inventory?.Stash))
                StashDiscardButton.Bind(__instance, controller, ___UI);
        }
    }
}

[HarmonyPatch(typeof(EquipItemWindow), nameof(EquipItemWindow.GetAvailableItems))]
internal static class EquipRowsPatch
{
    [HarmonyPriority(Priority.Last)]
    private static void Postfix(EquipItemWindow __instance, Slot ____slot, InventoryController ____inventoryController,
        UIParent ___UI, ref IEnumerable<Item> __result)
    {
        if (!GearClient.OutOfRaid) return;
        var watcher = __instance.GetComponent<SelectorRefresh>();
        if (__instance.WindowContext != null && (watcher == null || !watcher.enabled))
        {
            // The first row query belongs to this opening. Switching layout and redrawing reuse the binding.
            GearClient.Enter(____inventoryController);
            watcher = SelectorRefresh.Watch(__instance.gameObject, __instance.RefreshItemViews);
            ___UI.AddDisposable(watcher.StopWatching);
        }
        if (!GearClient.Ready) return;
        __result = PreviewRows.Equipment(__result, ____slot, ____inventoryController.Inventory.Stash);
    }
}

[HarmonyPatch(typeof(EquipItemWindow), nameof(EquipItemWindow.RefreshItemViews))]
internal static class EquipPreviewTagPatch
{
    // Equip From Weapon Rack writes its location tags in a postfix on the same refresh.
    [HarmonyPriority(Priority.Last)]
    private static void Postfix(ViewList<Item, ItemView> ____viewList, GameObject ____placeHolder)
    {
        if (____viewList == null) return;
        foreach (var (item, row) in ____viewList)
        {
            if (!PreviewRows.IsPreview(item) || !(row is GridItemView view) || view == null) continue;
            if (____placeHolder != null && ____placeHolder.activeSelf) ____placeHolder.SetActive(false);
            var label = view.TagName;
            if (label == null) continue;
            // EFT's text-only prefab leaves the panel field empty. Binding it also lets EFT
            // clear the tag the next time it lends this view to an owned item.
            if (view._tagColor == null && !label.transform.parent.TryGetComponent(out view._tagColor)) continue;

            label.text = GearClient.UnlockedLabel;
            label.gameObject.SetActive(true);
            var rect = view._tagColor.rectTransform;
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Max(60f, label.preferredWidth + 12f));
            rect.gameObject.SetActive(true);
        }
    }
}

[HarmonyPatch(typeof(EquipItemWindow), "EFT.InventoryLogic.SelectableItemContext.ISelectionContext.IsActive")]
internal static class EquipAvailabilityPatch
{
    private static bool Prefix(ItemContext context, ref string tooltip, ref bool __result)
    {
        if (!PreviewRows.IsPreview(context.Item)) return true;
        tooltip = "Spawn to stash and equip";
        __result = GearClient.Ready;
        return false;
    }
}

[HarmonyPatch(typeof(EquipItemWindow), nameof(EquipItemWindow.ItemSelectedHandler))]
internal static class EquipSelectionPatch
{
    private static readonly AccessTools.FieldRef<EquipItemWindow, Slot> CurrentSlot =
        AccessTools.FieldRefAccess<EquipItemWindow, Slot>("_slot");

    private static bool Prefix(EquipItemWindow __instance, Item item)
    {
        if (!PreviewRows.IsPreview(item)) return true;
        GearClient.Run(Equip(__instance, CurrentSlot(__instance), item.TemplateId));
        return false;
    }

    private static async Task Equip(EquipItemWindow window, Slot slot, string template)
    {
        var before = slot.ContainedItem;
        var outcome = await StashSelection.IssueAndUse(template, GearClient.One, item =>
        {
            if (window == null || !window.isActiveAndEnabled || CurrentSlot(window) != slot || before != slot.ContainedItem) return false;
            window.ItemSelectedHandler(item);
            return !window.isActiveAndEnabled;
        });
        if (outcome == StashUseResult.InStash) GearClient.Warn("The new item is in your stash.");
    }
}

[HarmonyPatch(typeof(ModdingScreenSlotView), nameof(ModdingScreenSlotView.Show))]
internal static class EquippedModdingSlotPatch
{
    private static void Postfix(ModdingScreenSlotView __instance, ModdingSelectableItemContext itemContext,
        IItemObserverScreen moddingScreen, CompoundItem item, Slot slot, bool ____locked)
    {
        // Show disables pointer input on every equipped vital slot, even when the
        // inventory context menu allowed this weapon to be opened for modding.
        if (____locked && moddingScreen is WeaponModdingScreen && item is Weapon && !slot.Locked &&
            !(item.CurrentAddress is SlotItemAddress address && address.Slot.Locked) && GearClient.OutOfRaid)
            __instance.SetLockedStatus(false);

        // EFT and Trader Modding have finished binding the fitted view by the end of Show.
        var container = __instance._moddingItemContainer;
        if (slot.ContainedItem is { } fitted && container.childCount > 0 &&
            container.GetChild(container.childCount - 1).TryGetComponent(out ModdingSelectableItemView view) &&
            ReferenceEquals(view.Item, fitted))
            ModdingDropdown.Mark(itemContext, view);
    }
}

[HarmonyPatch(typeof(DropdownManipulation), nameof(DropdownManipulation.SelectCheck))]
internal static class ReplaceModdingPartPatch
{
    private static bool Prefix(DropdownManipulation __instance, Item item, Slot slot, ref Error error, ref bool __result) =>
        __instance is not WeaponModdingManipulation live || UseNativeSelection(live, item, slot, true, ref error, ref __result);

    // Handle our replacements before EFT calls the four-argument Select that UI Fixes also patches.
    internal static bool UseNativeSelection(WeaponModdingManipulation live, Item item, Slot slot, bool simulate,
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
        if (previous == null || item == null || item == previous) return true;

        var controller = live.InventoryController;
        if (ItemManipulator.HasLockedContent(previous, out var locked))
        {
            error = locked;
            result = false;
            return false;
        }

        var inventory = controller.Inventory;
        var keep = !Settings.DiscardParts.Value || previous is Magazine { Count: > 0 };
        var source = item.CurrentAddress as GridItemAddress;
        // A loaded magazine goes straight to the stash, including the cell freed by the incoming part.
        var destination = keep ? null : inventory.SortingTable?.Grid.FindLocationForItem(previous);
        destination ??= inventory.Stash?.Grid.FindLocationForItem(previous);
        if (destination == null && (!keep || source?.Grid == inventory.Stash?.Grid)) destination = source;
        OperationResult swap = destination == null ? new NoFreeSpaceError(previous)
            : ItemManipulator.Swap(previous, destination, item, slot.CreateItemAddress(), controller, simulate: true);
        error = swap.Error;
        result = swap.Succeeded;
        if (!simulate && result) GearClient.Run(ApplySwap(controller, swap, previous, destination, keep));
        return false;
    }

    private static async Task ApplySwap(InventoryController controller, OperationResult swap,
        Item previous, GridItemAddress destination, bool keep)
    {
        var result = await controller.TryRunNetworkTransaction(swap);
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
        if (part is Magazine { Count: > 0 })
        {
            var stash = controller.Inventory.Stash.Grid;
            if (expected.Container == stash) return;
            var cell = stash.FindLocationForItem(part);
            OperationResult move = cell == null ? new NoFreeSpaceError(part)
                : ItemManipulator.Move(part, cell, controller, simulate: true);
            var stored = await controller.TryRunNetworkTransaction(move);
            if (stored.Failed) GearClient.Warn($"Could not move the loaded magazine to your stash: {stored.Error}");
            return;
        }
        var discard = ItemManipulator.Discard(part, controller, simulate: true);
        var result = await controller.TryRunNetworkTransaction(discard);
        if (result.Failed) GearClient.Warn($"Could not discard the removed part: {result.Error}");
    }
}

[HarmonyPatch(typeof(DropdownManipulation), nameof(DropdownManipulation.Select),
    new[] { typeof(Item), typeof(Slot), typeof(Error) }, new[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Out })]
internal static class InstallPatch
{
    private static readonly AccessTools.FieldRef<WeaponModdingScreen, Item> ShownItem =
        AccessTools.FieldRefAccess<WeaponModdingScreen, Item>("Item");
    private static readonly AccessTools.FieldRef<WeaponModdingScreen, DropdownManipulation> Manipulation =
        AccessTools.FieldRefAccess<WeaponModdingScreen, DropdownManipulation>("_manipulation");

    private static bool Prefix(DropdownManipulation __instance, Item item, Slot slot, ref Error error, ref bool __result)
    {
        if (__instance is not WeaponModdingManipulation live) return true;
        if (!PreviewRows.IsPreview(item))
        {
            if (ReplaceModdingPartPatch.UseNativeSelection(live, item, slot, false, ref error, ref __result)) return true;
            if (__result) DropdownManipulation.PlayInstallationSound(item);
            return false;
        }
        if (!GearClient.Ready)
        {
            error = new StringError("This unlocked part cannot be fitted here.");
            __result = false;
            return false;
        }
        __result = __instance.SelectCheck(item, slot, out error);
        if (__result) GearClient.Run(Install(__instance, slot, item.StringTemplateId));
        return false;
    }

    private static async Task Install(DropdownManipulation selector, Slot slot, string template)
    {
        var screens = EftScreenManager.Instance;
        if (screens.CurrentScreenController is not WeaponModdingScreen.WeaponModdingScreenController controller) return;
        var screen = controller.Screen;
        bool Current() => ReferenceEquals(screens.CurrentScreenController, controller) && !controller.Closed &&
            screen != null && screen.isActiveAndEnabled && ReferenceEquals(Manipulation(screen), selector);
        if (!Current()) return;
        var previous = slot.ContainedItem;
        var target = ShownItem(screen);
        var outcome = await StashSelection.IssueAndUse(template, GearClient.One, item =>
        {
            var parent = slot.ParentItem;
            if (!GearClient.Ready || !Current() || ShownItem(screen) != target ||
                slot.ContainedItem != previous || parent == null || (parent != target && !parent.IsChildOf(target)) ||
                !selector.Select(item, slot, out _)) return false;
            screen.WeaponUpdate();
            return true;
        });
        if (outcome == StashUseResult.InStash) GearClient.Warn("The part could not be installed. It is in your stash.");
    }
}

internal static class ModdingDropdown
{
    private const string BadgeName = "Unlocked gear badge";
    private static readonly AccessTools.FieldRef<ModdingScreenSlotView, DropDownMenu> SlotMenu =
        AccessTools.FieldRefAccess<ModdingScreenSlotView, DropDownMenu>("_menu");
    private static readonly AccessTools.FieldRef<ModdingScreenSlotView, InventoryController> SlotInventory =
        AccessTools.FieldRefAccess<ModdingScreenSlotView, InventoryController>("_inventoryController");

    internal static void Bind(DropDownMenu menu)
    {
        menu.OnMenuOpen -= Opened;
        menu.OnMenuOpen += Opened;
    }

    private static void Opened(ModdingScreenSlotView slotView)
    {
        if (!GearClient.Ready) return;
        var menu = SlotMenu(slotView);
        var context = menu.ItemContext;
        var inventory = SlotInventory(slotView);
        var editBuild = context.ModdingSelectionContext is EditBuildScreen;
        if (!editBuild && context.ModdingSelectionContext is not WeaponModdingScreen) return;

        var container = menu._itemsContainer;
        // EFT has bound the offered rows. Read their actual items before appending any previews.
        IEnumerable<Item> Offered()
        {
            for (int i = 0; i < container.childCount; i++)
            {
                if (!container.GetChild(i).TryGetComponent(out ItemView row) || row.Item == null) continue;
                if (row is ModdingSelectableItemView moddingRow) Mark(context, moddingRow);
                yield return row.Item;
            }
        }
        foreach (var preview in PreviewRows.MissingMods(Offered(), context.Slot, inventory.Inventory.Stash, editBuild))
        {
            menu.CreateDropdownModdingItemView(context, preview, inventory, container);
            if (container.childCount > 0 && container.GetChild(container.childCount - 1).TryGetComponent(out ModdingSelectableItemView row) &&
                ReferenceEquals(row.Item, preview)) Mark(context, row);
        }
    }

    internal static void Mark(SelectableItemContext context, ModdingSelectableItemView view)
    {
        var item = view.Item;
        if ((!IsUnlockedBuildPart(context, item) && !PreviewRows.IsPreview(item)) || view.Caption == null) return;

        // Choo² owns these objects and their cleanup. Same-frame pool reuse can leave
        // both the previous price (pending destruction) and the current one under this icon.
        var stats = view.ItemViewStats;
        if (stats != null && stats._modTypeIcon != null)
        {
            var icon = stats._modTypeIcon.transform;
            for (var i = 0; i < icon.childCount; i++)
            {
                var child = icon.GetChild(i).gameObject;
                var name = child.name;
                if (name == "ItemPriceTag" || name == "ItemPriceTagBG2") child.SetActive(false);
            }
        }

        var label = GetBadge(view.transform);
        var badge = (RectTransform)label.rectTransform.parent;
        var caption = view.Caption;
        badge.offsetMax = new Vector2(-1, 1 + Mathf.Ceil(caption.fontSize * 1.3f));
        label.font = caption.font;
        label.fontSizeMax = caption.fontSize;
        label.fontSizeMin = Mathf.Min(6f, label.fontSizeMax);
        badge.SetAsLastSibling();
        badge.gameObject.SetActive(true);

        // The row and its badge return to EFT's pool when the item binding is disposed.
        var binding = view.ItemContext;
        void Hide()
        {
            binding.OnDisposed -= Hide;
            if (badge != null) badge.gameObject.SetActive(false);
        }
        binding.OnDisposed += Hide;
    }

    private static TextMeshProUGUI GetBadge(Transform row)
    {
        var cached = row.Find(BadgeName);
        if (cached != null) return cached.GetChild(0).GetComponent<TextMeshProUGUI>();

        var box = new GameObject(BadgeName, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        box.transform.SetParent(row, false);
        var rect = box.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.right;
        rect.offsetMin = new Vector2(1, 1);
        box.color = new Color(0, 0, 0, 0.85f);
        box.raycastTarget = false;

        var label = new GameObject("Caption", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.transform.SetParent(rect, false);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = new Vector2(1, 0);
        label.rectTransform.offsetMax = new Vector2(-1, 0);
        label.text = GearClient.UnlockedLabel;
        label.enableAutoSizing = true;
        label.enableWordWrapping = false;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;

        return label;
    }

    internal static bool IsUnlockedBuildPart(SelectableItemContext context, Item item) =>
        context is ModdingSelectableItemContext { ModdingSelectionContext: EditBuildScreen } &&
        GearClient.Ready && GearClient.IsUnlocked(item);
}

public sealed class SelectorRefresh : MonoBehaviour
{
    private Action _refresh;
    internal static SelectorRefresh Watch(GameObject owner, Action refresh)
    {
        var watcher = owner.GetComponent<SelectorRefresh>();
        if (watcher == null) watcher = owner.AddComponent<SelectorRefresh>();
        watcher._refresh = refresh;
        watcher.enabled = true;
        return watcher;
    }
    internal void StopWatching()
    {
        enabled = false;
        _refresh = null;
    }
    private void OnEnable() => GearClient.Updated += OnChanged;
    private void OnDisable() => GearClient.Updated -= OnChanged;
    private void OnChanged() => _refresh?.Invoke();
}
