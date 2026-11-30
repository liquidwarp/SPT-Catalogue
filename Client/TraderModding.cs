using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using EFT.UI.Screens;
using EFT.UI.WeaponModding;
using HarmonyLib;
using UnityEngine;

namespace Liquidwarp.Catalogue.Client;

internal static class TraderModding
{
    internal const string PluginId = "com.choochoo.tradermodding";
    private static FieldInfo _shoppingList;
    private static FieldInfo _detachList;
    private static Action _clearLists;
    private static EditBuildScreen _deferred;

    internal static void Install(Assembly assembly)
    {
        var utils = assembly.GetType("TraderModding.TraderModdingUtils");
        var tag = utils?.GetMethod("AddItemPriceTag", new[] { typeof(ModdingSelectableItemView), typeof(Item), typeof(bool) });
        var byRefBool = typeof(bool).MakeByRefType();
        var classify = utils?.GetMethod("GetColorForItem", new[] { typeof(Item), typeof(Color).MakeByRefType(), byRefBool, byRefBool });
        var buy = assembly.GetType("TraderModding.TraderModdingScript")?.GetMethod("TryToBuyItems", Type.EmptyTypes);
        var clear = utils?.GetMethod("ClearBuyAndDetachItems", Type.EmptyTypes);
        var globals = assembly.GetType("TraderModding.Globals");
        var shopping = globals?.GetField("itemsToBuy");
        var detach = globals?.GetField("itemsToDetach");
        if (tag?.IsStatic != true || tag.ReturnType != typeof(void) || classify?.IsStatic != true ||
            classify.ReturnType != typeof(bool) || buy?.IsStatic != false || buy.ReturnType != typeof(void) ||
            clear?.IsStatic != true || clear.ReturnType != typeof(void) ||
            !IsItemList(shopping) || !IsItemList(detach))
        {
            Plugin.Log.LogWarning("Trader Modding's Edit Build API has changed. Catalogue pricing integration is unavailable.");
            return;
        }

        var harmony = new Harmony(MyModInfo.MOD_GUID + ".tradermodding");
        try
        {
            _shoppingList = shopping;
            _detachList = detach;
            harmony.Patch(tag, prefix: new HarmonyMethod(typeof(TraderModding), nameof(ShowPrice)));
            harmony.Patch(classify, postfix: new HarmonyMethod(typeof(TraderModding), nameof(ExcludeUnlocked)));
            harmony.Patch(buy, prefix: new HarmonyMethod(typeof(TraderModding), nameof(AllowQuickBuy)));
            _clearLists = (Action)clear.CreateDelegate(typeof(Action));
        }
        catch (Exception ex)
        {
            harmony.UnpatchSelf();
            Plugin.Log.LogWarning($"Could not enable Trader Modding pricing integration: {ex.Message}");
        }
    }

    private static bool IsItemList(FieldInfo field) =>
        field is { IsStatic: true, IsInitOnly: false } && field.FieldType == typeof(List<MongoID>);

    private static EditBuildScreen.EditBuildScreenController Editor =>
        EftScreenManager.Instance.CurrentScreenController as EditBuildScreen.EditBuildScreenController;

    private static bool Free(Item item)
    {
        if (!GearClient.IsUnlocked(item)) return false;
        if (Editor is { Closed: false } editor) return GearClient.ReadyFor(editor.InventoryController);
        // Back can bind the visible build before EFT publishes its current screen controller.
        return EftScreenManager.Instance.TryGetScreen(EEftScreenType.EditBuild, out var view) &&
            view is EditBuildScreen build && build.isActiveAndEnabled && GearClient.ReadyFor(build.InventoryController);
    }

    private static bool ShowPrice([HarmonyArgument(1)] Item item) => !Free(item);

    private static void ExcludeUnlocked([HarmonyArgument(0)] Item item, [HarmonyArgument(2)] ref bool needsBuying)
    {
        if (needsBuying && Free(item)) needsBuying = false;
    }

    private static bool AllowQuickBuy()
    {
        if (Editor is not { Closed: false } editor) return false;
        if (!GearClient.ReadyFor(editor.InventoryController) || !GearClient.CurrentRead.IsCompleted)
        {
            GearClient.Warn("Catalogue prices are unavailable. Try Quick Buy again after the catalogue loads.");
            return false;
        }
        if (_deferred != null)
        {
            GearClient.Warn("Close the part list to refresh build prices.");
            return false;
        }
        var shopping = (List<MongoID>)_shoppingList.GetValue(null);
        if (!shopping.Exists(id => GearClient.Unlocked.Contains(id))) return true;
        RefreshEditor();
        GearClient.Warn("Build prices changed. Review the total and try Quick Buy again.");
        return false;
    }

    internal static void RefreshEditor()
    {
        if (_deferred != null) _deferred._menu.OnMenuClosed -= MenuClosed;
        _deferred = null;
        if (Editor is not { Closed: false } editor || !GearClient.ReadyFor(editor.InventoryController)) return;
        var screen = editor.Screen;
        if (screen == null || !screen.isActiveAndEnabled) return;
        if (_clearLists == null)
        {
            EditBuildCarts.RefreshVisible(screen, hideCoveredOnly: false);
            return;
        }
        // RefreshWeapon closes the dropdown. Let the player finish editing their search first.
        if (screen._menu.Open)
        {
            EditBuildCarts.RefreshVisible(screen, hideCoveredOnly: true);
            _deferred = screen;
            screen._menu.OnMenuClosed += MenuClosed;
            return;
        }

        // Choo² can still be enumerating either list across a transaction acknowledgement.
        _shoppingList.SetValue(null, new List<MongoID>());
        _detachList.SetValue(null, new List<MongoID>());
        _clearLists();
        screen.RefreshWeapon();
    }

    private static void MenuClosed(ModdingScreenSlotView slot)
    {
        var screen = _deferred;
        screen._menu.OnMenuClosed -= MenuClosed;
        GearClient.Run(RefreshAfterClose(screen));
    }

    private static async Task RefreshAfterClose(EditBuildScreen screen)
    {
        // Closing can also be part of selecting a part or leaving the editor.
        await Task.Yield();
        if (ReferenceEquals(_deferred, screen)) RefreshEditor();
    }
}
