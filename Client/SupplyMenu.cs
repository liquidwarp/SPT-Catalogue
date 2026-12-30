using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;
using UnityEngine.EventSystems;
using Grid = EFT.InventoryLogic.Grid;

namespace Liquidwarp.Catalogue.Client;

internal static partial class SupplyMenu
{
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
        view.SourceContext?.ViewType == EItemViewType.Inventory &&
        GearClient.ReadyFor(view._itemController as InventoryController) && view.Grid?.ParentItem is { } parent &&
        Supplies.Owned(parent) && (NativeIdentity.Same(parent, GearClient.Inventory!.Inventory.Stash) ||
            parent.IsChildOf(GearClient.Inventory.Inventory.Equipment) || parent.IsChildOf(GearClient.Inventory.Inventory.Stash));

    internal static void Open(GridView view, Vector2 position)
    {
        var grid = view.Grid;
        var lifetime = view.UI.CancellationToken;
        bool Current() => !lifetime.IsCancellationRequested && view != null && view.isActiveAndEnabled &&
            Available(view) && NativeIdentity.Same(grid, view.Grid);
        Show(position, [new("Spawn supplies", () => ShowCategories(position, grid, Current))], Current);
    }

    private static void ShowCategories(Vector2 position, Grid grid, Func<bool> current)
    {
        if (!current()) return;
        var groups = new Dictionary<string, List<Row>>();
        var calibers = new Dictionary<string, List<Row>>();
        foreach (var template in Supplies.Templates())
        {
            if (template is AmmoTemplate ammo)
                Add(calibers, ammo.Caliber.Localized(), Choice(template, grid, current));
            else if (CategoryFor(template) is { } category)
                Add(groups, category, Choice(template, grid, current));
        }
        if (calibers.Count > 0) groups["Ammunition"] = Submenus(position, calibers, current);
        Show(position, Submenus(position, groups, current), current);
    }

    private static void Add(Dictionary<string, List<Row>> groups, string category, Row row)
    {
        if (!groups.TryGetValue(category, out var choices)) groups.Add(category, choices = new());
        choices.Add(row);
    }

    private static List<Row> Submenus(Vector2 position, Dictionary<string, List<Row>> groups, Func<bool> current)
    {
        var rows = new List<Row>();
        foreach (var (name, choices) in groups)
            rows.Add(new(name, () => Show(position, choices, current)));
        return rows;
    }

    internal sealed record Row(string Label, Action Select);

    internal static Row Choice(ItemTemplate template, Grid? grid, Func<bool> current)
    {
        var id = template.StringId;
        var count = ManualQuantity(template);
        var label = template.NameLocalizationKey.Localized();
        if (count > 1) label += $" ×{count}";
        return new(label, () => GearClient.Run(Supplies.Issue(id, count, grid, current)));
    }

    internal static void Show(Vector2 position, List<Row> rows, Func<bool> current, int start = 0)
    {
        if (!current()) return;
        if (rows.Count == 0) { GearClient.Warn("No matching supplies unlocked."); return; }
        const int pageSize = 12;
        if (start == 0) rows.Sort(static (a, b) => string.Compare(a.Label, b.Label, StringComparison.CurrentCultureIgnoreCase));
        var menu = new EmptyContextInteractions();
        void Add(string key, Row row) => menu.AddDynamicInteraction(MyModInfo.MOD_GUID + key, row.Label,
            (Action)(() => GearClient.Run(AfterClose(row.Select))));
        if (start > 0) Add("previous", new("‹ Previous", () => Show(position, rows, current, start - pageSize)));
        for (int i = start; i < Math.Min(rows.Count, start + pageSize); i++) Add(i.ToString(), rows[i]);
        if (start + pageSize < rows.Count) Add("next", new("Next ›", () => Show(position, rows, current, start + pageSize)));
        ItemUiContext.Instance.ContextMenu.Show<EItemInfoButton>(position, menu);
    }

    private static async Task AfterClose(Action select)
    {
        await Task.Yield();
        if (GearClient.Ready) select();
    }
}

// Grid views are pooled. Resolve the current binding at click time and retain no inventory on the component.
public sealed class SupplyClick(IntPtr pointer) : MonoBehaviour(pointer), IPointerClickHandler
{
    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Right || eventData.dragging) return;
        var view = GetComponent<GridView>();
        if (SupplyMenu.Available(view)) SupplyMenu.Open(view, eventData.position);
    }
}
