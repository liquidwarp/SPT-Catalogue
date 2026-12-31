using SPTarkov.Server.Core.Extensions;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;

namespace Liquidwarp.Catalogue.Server;

internal static class SupplyPlacement
{
    internal static Item Place(SupplyTarget target, MongoId template, PmcData pmc, GearDefinitions gear, InventoryHelper inventory)
    {
        var map = GetMap(target, template, pmc, gear, inventory);
        if (map == null || gear.Create(template) is not [var item])
            throw new SpawnRejected("The selected grid is unavailable or cannot accept this item.");

        var (width, height) = inventory.GetItemSize(item.Template, item.Id, [item]);
        if (Find(map, width, height, target.X, target.Y) is not { } location)
            throw new SpawnRejected("Not enough space in the selected grid.", BackendErrorCodes.NotEnoughSpace);
        item.ParentId = target.ParentId;
        item.SlotId = target.SlotId;
        item.Location = new ItemLocationOrIndex(location);
        return item;
    }

    private static int[,]? GetMap(SupplyTarget target, MongoId template, PmcData pmc, GearDefinitions gear, InventoryHelper inventory)
    {
        var profile = pmc.Inventory!;
        var stash = profile.Stash!.Value.ToString();
        if (target.ParentId == stash)
            return target.SlotId == "hideout" ? inventory.GetStashSlotMap(pmc) : null;

        var items = profile.Items!;
        var parent = StorageContainer(items, target.ParentId, stash, profile.Equipment?.ToString());
        if (parent == null || gear.FindGrid(parent.Template, target.SlotId)?.Properties is not { CellsH: > 0, CellsV: > 0 } grid ||
            !Accepts(grid, template, gear)) return null;

        // SPT maps by parent ID. Exclude sibling pockets and fitted slots but keep descendants
        // so attachments still count toward the size of weapons in this grid.
        var contents = items.Where(i => i.ParentId != target.ParentId || i.SlotId == target.SlotId);
        if (grid.MaxCount > 0 && contents.Count(i => i.ParentId == target.ParentId) >= grid.MaxCount) return null;
        return inventory.GetContainerMap(grid.CellsH.Value, grid.CellsV.Value, contents, parent.Id);
    }

    private static bool Accepts(GridProperties grid, MongoId template, GearDefinitions gear)
    {
        if (grid.IsSortingTable == true) return false;
        foreach (var filter in grid.Filters ?? [])
        {
            if (filter.Locked == true) return false;
            if (filter.Filter is { Count: > 0 } allowed && !gear.MatchesFilter(template, allowed)) return false;
            if (filter.ExcludedFilter is { Count: > 0 } excluded && gear.MatchesFilter(template, excluded)) return false;
        }
        return true;
    }

    private static Item? StorageContainer(List<Item> items, string id, string stash, string? equipment)
    {
        Item? container = null;
        for (int depth = 0; depth < GearCategories.MaxDepth; depth++)
        {
            if (string.IsNullOrEmpty(id) || !MongoId.IsValidMongoId(id)) return null;
            var key = new MongoId(id);
            var item = items.Find(i => i.Id == key);
            if (item == null || item.Id.ToString() != id || item.Upd?.PinLockState == PinLockState.Locked ||
                string.IsNullOrEmpty(item.ParentId)) return null;
            container ??= item;
            if (item.ParentId == stash || item.ParentId == equipment) return container;
            id = item.ParentId;
        }
        return null;
    }

    internal static ItemLocation? Find(int[,] map, int width, int height, int clickX, int clickY)
    {
        int columns = map.GetLength(1), rows = map.GetLength(0);
        if ((uint)clickX >= columns || (uint)clickY >= rows || width <= 0 || height <= 0) return null;
        if (map.CanItemBePlacedInContainerAtPosition(clickY, clickX, width, height))
            return At(clickX, clickY, false);
        if (width != height && map.CanItemBePlacedInContainerAtPosition(clickY, clickX, height, width))
            return At(clickX, clickY, true);

        // Prefer a footprint containing the click. Otherwise minimize distance to its nearest
        // occupied cell, breaking ties by distance to the top-left corner.
        var best = (int.MaxValue, int.MaxValue);
        ItemLocation? result = null;
        Search(width, height, false);
        if (width != height) Search(height, width, true);
        return result;

        void Search(int w, int h, bool rotated)
        {
            for (int y = 0; y <= rows - h; y++)
            for (int x = 0; x <= columns - w; x++)
            {
                int dx = Math.Abs(clickX - Math.Clamp(clickX, x, x + w - 1));
                int dy = Math.Abs(clickY - Math.Clamp(clickY, y, y + h - 1));
                var score = (dx + dy, Math.Abs(clickX - x) + Math.Abs(clickY - y));
                if (score.CompareTo(best) >= 0 || !map.CanItemBePlacedInContainerAtPosition(y, x, w, h)) continue;
                best = score;
                result = At(x, y, rotated);
            }
        }

        static ItemLocation At(int x, int y, bool rotated) => new()
        {
            X = x, Y = y, Rotation = rotated, R = rotated ? ItemRotation.Vertical : ItemRotation.Horizontal
        };
    }
}
