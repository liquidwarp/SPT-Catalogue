// The generated EFT wrappers require a running IL2CPP runtime. Supply only the data
// and lookups used by the linked client sources. Native binding is tested separately.
using EFT.InventoryLogic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;

namespace Il2CppInterop.Runtime.InteropTypes.Arrays
{
    internal sealed class Il2CppReferenceArray<T> : List<T>;
}

namespace EFT.InventoryLogic
{
    internal enum EItemInfoButton { Modding, EditBuild, Insure }
    internal enum EItemPinLockState { Free, Pinned, Locked }

    internal class Item(string template, int count = 1)
    {
        internal EItemPinLockState PinLockState { get; set; }
        internal string Id { get; } = Guid.NewGuid().ToString("N");
        internal string TemplateId => template;
        internal string StringTemplateId => template;
        internal int StackObjectsCount => count;
        internal int StackMaxSize { get; init; } = 1;
        internal ItemAddress? CurrentAddress { get; set; }
        internal bool IsChildOf(Item root) => CurrentAddress?.Container.ParentItem is { } parent &&
            (parent == root || parent.IsChildOf(root));
    }

    internal class ItemAddress(Container container)
    {
        internal Container Container => container;
    }
    internal sealed class GridItemAddress(Grid grid) : ItemAddress(grid);
    internal sealed class SlotItemAddress(Slot slot) : ItemAddress(slot)
    {
        internal Slot Slot => slot;
    }

    internal abstract class Container(Item parent, string id)
    {
        internal Item ParentItem => parent;
        internal string ID => id;
        internal abstract IEnumerable<Item> Items { get; }
    }

    internal sealed class Slot(Item parent, string id, Item? item) : Container(parent, id)
    {
        internal bool Locked { get; set; }
        internal Item? ContainedItem => item;
        internal override IEnumerable<Item> Items => item == null ? [] : [item];
        internal ItemFilter[]? Filters { get; init; }
        internal bool CanAccept(Item candidate) => Filters == null || Filters.Any(f => f.Filter.Contains(candidate.TemplateId));
    }
    internal record ItemFilter(string[] Filter);
    internal static class JsonTypes
    {
        internal static readonly Dictionary<string, Type> TypeTable = [];
    }

    internal readonly record struct Position(int X, int Y, bool Rotated);
    internal sealed class Grid(Item parent, string id) : Container(parent, id)
    {
        internal Dictionary<Item, Position> ItemCollection { get; } = [];
        internal override IEnumerable<Item> Items => ItemCollection.Keys;
        internal Item? GetItemAt(Position position) =>
            Items.FirstOrDefault(i => ItemCollection[i].X == position.X && ItemCollection[i].Y == position.Y);
        internal Position GetItemLocation(Item item) => ItemCollection[item];
        internal void Put(Item item, int x = 0, int y = 0, bool rotated = false)
        {
            ItemCollection.Add(item, new(x, y, rotated));
            item.CurrentAddress = new GridItemAddress(this);
        }
    }
    internal sealed class StackSlot(Item parent, Item[] rounds) : Container(parent, "cartridges")
    {
        internal override IEnumerable<Item> Items => rounds;
    }

    internal class ContainerCollection(string template) : Item(template)
    {
        internal List<Container> Containers { get; } = [];
        internal Container? GetContainer(string id) => Containers.Find(c => c.ID == id);
        internal Grid AddGrid(string id = "main")
        {
            var grid = new Grid(this, id);
            Containers.Add(grid);
            return grid;
        }
    }

    internal class CompoundItem(string template) : ContainerCollection(template)
    {
        internal Il2CppReferenceArray<Slot> Slots { get; } = [];
        internal Slot Fit(string id, Item? item)
        {
            var slot = new Slot(this, id, item);
            Slots.Add(slot);
            Containers.Add(slot);
            if (item != null) item.CurrentAddress = new SlotItemAddress(slot);
            return slot;
        }
    }
    internal sealed class InventoryEquipment() : CompoundItem("equipment")
    {
        internal bool TryFindItem(string id, out Item found)
        {
            found = Descendants(this).FirstOrDefault(i => i.Id == id)!;
            return found != null;
        }

        private static IEnumerable<Item> Descendants(ContainerCollection root)
        {
            foreach (var item in root.Containers.SelectMany(c => c.Items))
            {
                yield return item;
                if (item is ContainerCollection child)
                    foreach (var nested in Descendants(child)) yield return nested;
            }
        }
    }

    internal interface IWeapon { Il2CppReferenceArray<Slot> Chambers { get; } }
    internal sealed class Weapon(string template) : CompoundItem(template), IWeapon
    {
        public Il2CppReferenceArray<Slot> Chambers { get; } = [];
        internal List<Slot> MissingVitalParts { get; } = [];
    }
    internal class Mod(string template) : CompoundItem(template);
    internal sealed class Launcher() : Mod("launcher"), IWeapon
    {
        public Il2CppReferenceArray<Slot> Chambers { get; } = [];
    }
    internal sealed class Ammo(string template, int count = 1) : Item(template, count);
    internal sealed class Magazine() : Mod("magazine");
    internal sealed record Condition(float Durability, float MaxDurability);
    internal sealed class ArmorPlate(float current, float maximum) : Mod("plate")
    {
        internal Condition? Repairable { get; } = new(current, maximum);
    }
    internal sealed class Stash() : CompoundItem("stash");
    internal sealed class SortingTable() : CompoundItem("table");
    internal sealed class SimpleContainer() : CompoundItem("case");
    internal sealed class LootContainer() : CompoundItem("container");
    internal enum EPlayerItems { Stash }
    internal enum EEditBuildItemAvailability { InInventory, AvailableFromMerchants, NotAvailable }
}

namespace EFT.UI
{
    internal sealed class EditBuildScreen(Weapon? target, params Item[] items)
    {
        internal Weapon? _itemBody => target;
        internal EditBuildScreen InventoryController => this;
        internal EditBuildScreen Inventory => this;
        internal EditBuildScreen _useAllManipulation => this;
        internal IEnumerable<Item> GetPlayerItems(EPlayerItems source) => items;
        internal bool IsAcceptableItem(Mod item) => true;
        internal HashSet<string> TraderStock { get; } = [];
        internal EEditBuildItemAvailability GetItemAvailability(Mod item) => TraderStock.Contains(item.TemplateId)
            ? EEditBuildItemAvailability.AvailableFromMerchants : EEditBuildItemAvailability.NotAvailable;
    }
}

namespace Liquidwarp.Catalogue.Client
{
    internal static class NativeIdentity
    {
        internal static T? TryCast<T>(this object? value) where T : class => value as T;
        internal static bool Same(object? a, object? b) => ReferenceEquals(a, b);
    }

    internal static class GearClient
    {
        internal static readonly HashSet<string> Unlocked = [];
        internal static bool IsUnlocked(Item item) => Unlocked.Contains(item.TemplateId);
        internal static bool ReadyFor(EFT.UI.EditBuildScreen screen) => true;
    }

    internal static partial class PreviewRows
    {
        internal static readonly Dictionary<string, Item> Previews = [];
        private static Item? Get(string id) => Previews.GetValueOrDefault(id);
    }
}
