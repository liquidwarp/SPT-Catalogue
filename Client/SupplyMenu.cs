using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using SPTushonka.GameClasses;
using SPTushonka.Reflection.Patching;
using UnityEngine;
using UnityEngine.EventSystems;
using Grid = EFT.InventoryLogic.Grid;
using MenuKey = EFT.UI.BaseEmptyContextInteractions.EEmptyEnum;
using Native = Il2CppSystem.Collections.Generic;

namespace Liquidwarp.Catalogue.Client;

internal static partial class SupplyMenu
{
    // Interop retains injected subclasses of EFT classes. Reuse the menus and clear their callbacks on close.
    private static SupplyCategories? _categories;
    private static SupplyInteractions? _interactions;

    private sealed class GridMenu : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(GridView), nameof(GridView.Show));

        [PatchPostfix]
        private static void Postfix(GridView __instance)
        {
            // The catalogue may still be loading when EFT constructs the stash grids.
            if (GearClient.OutOfRaid && __instance.SourceContext?.ViewType == EItemViewType.Inventory &&
                __instance._itemController is InventoryController &&
                !__instance.TryGetComponent(out SupplyClick _))
                __instance.gameObject.AddComponent<SupplyClick>();
        }
    }

    internal static bool Available(GridView view) => view != null && !view._nonInteractable &&
        (GearClient.Categories.Consumables || GearClient.Categories.Ammunition) &&
        view.SourceContext?.ViewType == EItemViewType.Inventory &&
        GearClient.ReadyFor(view._itemController as InventoryController) && view.Grid?.ParentItem is { } parent &&
        Supplies.Owned(parent) && (NativeIdentity.Same(parent, GearClient.Inventory!.Inventory.Stash) ||
            parent.IsChildOf(GearClient.Inventory.Inventory.Equipment) || parent.IsChildOf(GearClient.Inventory.Inventory.Stash));

    internal static void Open(GridView view, PointerEventData click)
    {
        var grid = view.Grid;
        var position = click.position;
        var rect = view.RectTransform;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, position, click.pressEventCamera, out var local))
            return;
        var bounds = rect.rect;
        if (Supplies.CellAt(grid, local.x - bounds.xMin, bounds.yMax - local.y) is not { } cell) return;
        var lifetime = view.UI.CancellationToken;
        bool Current() => !lifetime.IsCancellationRequested && view != null && view.isActiveAndEnabled &&
            Available(view) && NativeIdentity.Same(grid, view.Grid);
        if (!Current()) return;
        var nodes = ItemUiContext.Instance.Handbook?.AllNodes;
        string? ParentOf(string id) => nodes != null && nodes.TryGetValue(id, out var node) ? node?.Data?.ParentId : null;
        var groups = Categories(Supplies.Templates(), ParentOf);
        if (groups.Count == 0) { GearClient.Warn("No matching supplies unlocked."); return; }
        var popup = ItemUiContext.Instance.ContextMenu;
        var menu = _categories ??= new SupplyCategories(null);
        Present(popup, submenu: false, () =>
        {
            PopulateCategories(menu, groups, cell, position, Current);
            popup.Show<MenuKey>(position, menu, menu.Names);
        }, ClearMenus);
    }

    private static void PopulateCategories(SupplyCategories menu, SortedDictionary<Category, List<ItemTemplate>> groups,
        GridItemAddress cell, Vector2 position, Func<bool> current)
    {
        foreach (var category in groups.Keys)
        {
            var key = (MenuKey)category;
            menu.Keys.Add(key);
            var id = HandbookIds[category];
            var label = id.Localized();
            if (string.IsNullOrEmpty(label) || label == id)
                label = category == Category.InjuryTreatment ? "Injury treatment" : category.ToString();
            menu.Names.Add(key, "Spawn · " + label);
        }
        menu.Hover = (key, wrapper) =>
        {
            if (!current() || !groups.TryGetValue((Category)key, out var choices)) return;
            var rows = new List<Row>(choices.Count);
            foreach (var template in choices) rows.Add(Choice(template, cell, current));
            Show(position, rows, current, wrapper);
        };
    }

    internal static Row Choice(ItemTemplate template, GridItemAddress? cell, Func<bool> current)
    {
        var id = template.StringId;
        var count = ManualQuantity(template);
        var label = template.NameLocalizationKey.Localized();
        if (count > 1) label += $" ×{count}";
        return new(id, label, () => GearClient.Run(AfterClose()));

        async Task AfterClose()
        {
            await Task.Yield();
            await Supplies.Issue(id, count, cell, current);
        }
    }

    internal static void Show(Vector2 position, List<Row> rows, Func<bool> current, ISubInteractionsWrapper? parent = null)
    {
        if (!current()) return;
        if (rows.Count == 0) { GearClient.Warn("No matching supplies unlocked."); return; }
        var popup = ItemUiContext.Instance.ContextMenu;
        var menu = _interactions ??= new SupplyInteractions(null);
        Present(popup, parent != null, () =>
        {
            PopulateChoices(menu._dynamicInteractions, rows);
            var previous = _showing;
            _showing = (popup, parent != null, rows.Count);
            try
            {
                if (parent != null) parent.SetSubInteractions<MenuKey>(menu);
                else popup.Show<MenuKey>(position, menu);
            }
            finally { _showing = previous; }
        }, ClearMenus);
    }

    private static void ClearMenus()
    {
        _categories?.Clear();
        _interactions?._dynamicInteractions.Clear();
    }
}

// EFT uses SubInteractions to draw the arrow and calls CreateSubInteractions on hover.
// Use the game's empty enum as local keys with explicit captions, leaving the inventory actions untouched.
[GameClass]
public sealed partial class SupplyCategories : ContextInteractions<MenuKey>
{
    public partial SupplyCategories(ItemUiContext? uiContext);

    internal readonly Native.List<MenuKey> Keys = new();
    internal readonly Native.Dictionary<MenuKey, string> Names = new();
    internal Action<MenuKey, ISubInteractionsWrapper>? Hover;

    public override Native.IEnumerable<MenuKey> AllInteractions => Keys;
    public override Native.IEnumerable<MenuKey> SubInteractions => Keys;
    public override bool HasIcons => false;
    public override bool IsActive(MenuKey button) => Hover != null;
    public override IResult IsInteractive(MenuKey button) => SuccessfulResult.New;
    public override void ExecuteInteractionInternal(MenuKey interaction) { }
    public override void CreateSubInteractions(MenuKey parentInteraction, ISubInteractionsWrapper subInteractionsWrapper) =>
        Hover?.Invoke(parentInteraction, subInteractionsWrapper);

    internal void Clear()
    {
        Hover = null;
        Keys.Clear();
        Names.Clear();
    }
}

// EmptyContextInteractions always reports HasInteractions=false. This base checks the dynamic rows.
[GameClass]
public sealed partial class SupplyInteractions : BaseEmptyContextInteractions
{
    public partial SupplyInteractions(ItemUiContext? uiContext);
}

// Grid views are pooled. Resolve the current binding at click time and retain no inventory on the component.
public sealed class SupplyClick(IntPtr pointer) : MonoBehaviour(pointer), IPointerClickHandler
{
    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Right || eventData.dragging) return;
        var view = GetComponent<GridView>();
        if (SupplyMenu.Available(view)) SupplyMenu.Open(view, eventData);
    }
}
