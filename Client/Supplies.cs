using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Comfort.Common;
using EFT;
using EFT.Communications;
using EFT.InventoryLogic;

namespace Liquidwarp.Catalogue.Client;

internal static class Supplies
{
    internal static bool Owned(Item? item) => item != null && GearClient.Ready && GearClient.Inventory != null &&
        NativeIdentity.Same(item.Owner, GearClient.Inventory);

    internal static IEnumerable<ItemTemplate> Templates()
    {
        var templates = Singleton<ItemFactory>.Instance.ItemTemplates;
        foreach (var id in GearClient.Unlocked)
            if (templates.TryGetValue(id, out var template) &&
                template is AmmoTemplate or MedsTemplate or FoodDrinkTemplate or ThrowWeapTemplate)
                yield return template;
    }

    internal static GridItemAddress? CellAt(Grid grid, float fromLeft, float fromTop)
    {
        // GridView.SetItemViewPosition uses 63 local units per cell. The extra border isn't a cell.
        const float cellSize = 63f;
        if (fromLeft < 0 || fromTop < 0 || fromLeft >= grid.GridWidth * cellSize || fromTop >= grid.GridHeight * cellSize)
            return null;
        var location = new LocationInGrid((int)(fromLeft / cellSize), (int)(fromTop / cellSize), ItemRotation.Horizontal);
        return grid.GetItemAt(location) == null ? grid.CreateItemAddress(location) : null;
    }

    internal static async Task Issue(string id, int count, GridItemAddress? cell, Func<bool> current)
    {
        if (!GearClient.Ready || !current()) return;
        bool toStash = cell == null || NativeIdentity.Same(cell.Grid, GearClient.Inventory!.Inventory.Stash.Grid);
        var line = new SpawnLine { TemplateId = id, Quantity = count };
        if (cell != null)
        {
            var grid = cell.Grid;
            // Grid.AddInternal checks the active perk separately from the template filters,
            // including for containers nested inside the secure container.
            if (!toStash && (PreviewRows.Get(id) is not { } model || !grid.CheckCompatibility(model) ||
                grid.TryGetSecureContainerPerkRestriction(model, out _)))
            {
                GearClient.Warn("This container cannot accept the item.");
                return;
            }
            var location = cell.LocationInGrid;
            line.Target = new(grid.ParentItem.Id, grid.ID, location.x, location.y);
        }
        var items = await GearClient.Spawn([line]);
        if (toStash && items is { Count: > 0 } && current())
            NotificationManager.DisplayMessageNotification($"Spawned {count} × {items[0].LocalizedShortName()} in your stash.");
    }
}
