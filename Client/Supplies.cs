using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Comfort.Common;
using EFT;
using EFT.Communications;
using EFT.InventoryLogic;
using SPTushonka.Reflection.Il2Cpp;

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

    internal static async Task Issue(string id, int count, Grid? grid, Func<bool> current)
    {
        if (!current()) return;
        var inventory = GearClient.Inventory!;
        var stash = inventory.Inventory.Stash.Grid;
        if (grid != null && !NativeIdentity.Same(grid, stash) &&
            (PreviewRows.Get(id) is not { } model || grid.FindLocationForItem(model) == null))
        {
            GearClient.Warn("No suitable space in this container.");
            return;
        }
        var items = await GearClient.Spawn([new() { TemplateId = id, Quantity = count }]);
        if (items == null || !current()) return;
        if (grid == null || NativeIdentity.Same(grid, stash))
        {
            NotificationManager.DisplayMessageNotification($"Spawned {count} × {items[0].LocalizedShortName()} in your stash.");
            return;
        }
        foreach (var item in items)
        {
            if (!current() || !Owned(item) || grid.FindLocationForItem(item) is not { } address ||
                (await inventory.TryRunNetworkTransaction(ItemManipulator.Move(item, address, inventory, simulate: true)).AsManaged()).Failed)
            {
                GearClient.Warn("Remaining supplies are in your stash.");
                return;
            }
        }
    }
}
