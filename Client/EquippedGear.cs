using EFT.InventoryLogic;

namespace Liquidwarp.Catalogue.Client;

internal static partial class EquippedGear
{
    // EFT uses the armor key for armor holders, including armored helmets, and the weapon key otherwise.
    internal static bool Allows(Item item, EItemInfoButton button, string? error) => error switch
    {
        "You can't edit equipped armor" => button == EItemInfoButton.Modding,
        "You can't edit equipped weapon" => button == EItemInfoButton.Modding ||
            (button == EItemInfoButton.EditBuild && item.TryCast<Weapon>() != null),
        _ => false
    };

    internal static bool IsEditable(Item item, InventoryEquipment? equipment)
    {
        if (equipment == null || item.PinLockState == EItemPinLockState.Locked ||
            item.CurrentAddress?.TryCast<SlotItemAddress>()?.Slot is not { Locked: false } slot)
            return false;

        return NativeIdentity.Same(slot.ParentItem, equipment) && NativeIdentity.Same(slot.ContainedItem, item);
    }
}
