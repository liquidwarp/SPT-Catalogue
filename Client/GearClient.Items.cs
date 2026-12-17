using EFT.InventoryLogic;

namespace Liquidwarp.Catalogue.Client;

internal static partial class GearClient
{
    internal static bool IsOfferUnlocked(Item? item) => Ready && IsUnlocked(item) && LockedAttachments(item, firstOnly: true) == 0;

    // The menu snapshot also belongs to this PMC during Scav raids. An empty snapshot is valid.
    internal static bool NeedsUnlock(Item? item) =>
        _revision >= 0 && item != null && CountLocked(item, firstOnly: true) != 0;

    private static int CountLocked(Item item, bool firstOnly)
    {
        int root = MissingFromCatalogue(item) ? 1 : 0;
        return firstOnly && root != 0 ? root : root + LockedAttachments(item, firstOnly);
    }

    internal static int LockedAttachments(Item? item, bool firstOnly = false)
    {
        if (!(item is CompoundItem compound) || compound.Slots == null) return 0;
        int count = 0;
        foreach (var slot in compound.Slots)
        {
            var part = slot.ContainedItem;
            if (part == null) continue;
            count += CountLocked(part, firstOnly);
            if (firstOnly && count != 0) return count;
        }
        return count;
    }

    private static bool MissingFromCatalogue(Item item) => !IsUnlocked(item) && GearSales.CoversTemplate(item.Template);

    internal static bool AcquisitionMayUnlock(Item? item)
    {
        if (item == null) return false;
        if (MissingFromCatalogue(item)) return true;
        // Discovery credits the contents of a delivered bag too, even though its tile ignores them.
        if (item is ContainerCollection collection)
            foreach (var child in collection.GetAllItemsFromCollection())
                if (MissingFromCatalogue(child)) return true;
        return false;
    }
}
