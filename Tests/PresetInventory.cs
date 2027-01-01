// The generated EFT wrappers require a running IL2CPP runtime. Supply only the data
// and lookups used by the linked client sources. Native binding is tested separately.
using EFT.InventoryLogic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;

namespace Il2CppInterop.Runtime.InteropTypes.Arrays
{
    internal sealed class Il2CppReferenceArray<T> : List<T>
    {
        internal int Length => Count;
    }
}

namespace EFT
{
    internal record MongoID(string Id)
    {
        public static implicit operator MongoID(string id) => new(id);
    }

    internal sealed class Profile
    {
        private readonly HashSet<MongoID> _examined = [];
        internal bool Examined(MongoID id) => _examined.Contains(id);
        internal void LearnInEncyclopedia(MongoID id) => _examined.Add(id);
    }

    internal sealed class IEftSession
    {
        internal Profile Profile { get; } = new();
        internal Profile ProfileOfPet { get; } = new();
    }
}

namespace EFT.InventoryLogic
{
    internal enum EItemInfoButton { Modding, EditBuild, Insure }
    internal enum EItemPinLockState { Free, Pinned, Locked }
    internal enum NodeType { Item, Node }

    internal class ItemTemplate(string id)
    {
        internal int Reads { get; private set; }
        internal string StringId { get { Reads++; return new string(id.AsSpan()); } }
        internal ItemTemplate? Parent { get; init; }
        internal NodeType _type { get; init; }
        internal bool QuestItem { get; init; }
        internal int StackMaxSize { get; init; } = 1;
        internal int Width => 1;
        internal int Height => 1;
    }
    internal sealed class WeaponTemplate(string id, string family) : ItemTemplate(id)
    {
        internal string weapClass => family;
    }

    internal sealed class AmmoTemplate() : ItemTemplate("round");
    internal sealed class ThrowWeapTemplate() : ItemTemplate("grenade");
    internal class FoodDrinkTemplate(string id = "food") : ItemTemplate(id);
    internal sealed class FoodTemplate : FoodDrinkTemplate;
    internal sealed class DrinkTemplate() : FoodDrinkTemplate("drink");
    internal class MedsTemplate(string id = "medicine") : ItemTemplate(id);
    internal sealed class MedKitTemplate : MedsTemplate;
    internal sealed class DrugsTemplate(string id) : MedsTemplate(id);
    internal sealed class StimulatorTemplate : MedsTemplate;
    internal sealed class MedicalTemplate : MedsTemplate;

    internal class Item(string template, int count = 1)
    {
        internal object? Owner { get; set; }
        internal string LocalizedShortName() => StringTemplateId;
        internal virtual ItemTemplate Template { get; init; } = new(template);
        internal EItemPinLockState PinLockState { get; set; }
        internal string Id { get; } = Guid.NewGuid().ToString("N");
        internal string TemplateId => template;
        internal string StringTemplateId => template;
        internal int StackObjectsCount => count;
        internal int StackMaxSize { get; init; } = 1;
        internal ItemAddress? CurrentAddress { get; set; }
        internal IEnumerable<Item> GetAllItems()
        {
            yield return this;
            if (this is ContainerCollection collection)
                foreach (var child in collection.GetAllItemsFromCollection())
                    foreach (var item in child.GetAllItems()) yield return item;
        }
        internal bool IsChildOf(Item root) => CurrentAddress?.Container.ParentItem is { } parent &&
            (parent == root || parent.IsChildOf(root));
    }

    internal class ItemAddress(Container container)
    {
        internal Container Container => container;
    }
    internal sealed class GridItemAddress(Grid grid, LocationInGrid location) : ItemAddress(grid)
    {
        internal Grid Grid => (Grid)Container;
        internal LocationInGrid LocationInGrid => location;
    }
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

    internal class Slot(Item parent, string id, Item? item) : Container(parent, id)
    {
        internal bool Locked { get; set; }
        internal virtual Item? ContainedItem => item;
        internal override IEnumerable<Item> Items => item == null ? [] : [item];
        internal ItemFilter[]? Filters { get; init; }
        internal bool CanAccept(Item candidate) => Filters == null || Filters.Any(f => f.Filter.Contains(candidate.TemplateId));
    }
    internal record ItemFilter(string[] Filter);
    internal static class JsonTypes
    {
        internal static readonly Dictionary<string, Type> TypeTable = [];
    }

    internal enum ItemRotation { Horizontal, Vertical }
    internal sealed record LocationInGrid(int x, int y, ItemRotation r);
    internal sealed partial class Grid(Item parent, string id) : Container(parent, id)
    {
        internal Dictionary<Item, LocationInGrid> ItemCollection { get; } = [];
        internal override IEnumerable<Item> Items => ItemCollection.Keys;
        internal Item? GetItemAt(LocationInGrid position) =>
            Items.FirstOrDefault(i => ItemCollection[i].x == position.x && ItemCollection[i].y == position.y);
        internal LocationInGrid GetItemLocation(Item item) => ItemCollection[item];
        internal GridItemAddress CreateItemAddress(LocationInGrid position) => new(this, position);
        internal void Put(Item item, int x = 0, int y = 0, bool rotated = false)
        {
            var position = new LocationInGrid(x, y, rotated ? ItemRotation.Vertical : ItemRotation.Horizontal);
            ItemCollection.Add(item, position);
            item.CurrentAddress = CreateItemAddress(position);
        }
    }
    internal sealed class StackSlot(Item parent, Item[] rounds) : Container(parent, "cartridges")
    {
        internal override IEnumerable<Item> Items => rounds;
    }

    internal class ContainerCollection(string template) : Item(template)
    {
        internal List<Container> Containers { get; } = [];
        internal IEnumerable<Item> GetAllItemsFromCollection() => Containers.SelectMany(c => c.Items);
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
        internal bool HasChambers => Chambers.Count != 0;
        internal string AmmoCaliber { get; init; } = "standard";
        internal Magazine? GetCurrentMagazine() => GetContainer("mag")?.Items.OfType<Magazine>().FirstOrDefault();
        public Il2CppReferenceArray<Slot> Chambers { get; } = [];
        internal List<Slot> MissingVitalParts { get; } = [];
    }
    internal class Mod(string template) : CompoundItem(template);
    internal sealed class Meds(string template) : Item(template);
    internal sealed class ThrowWeap(string template) : Item(template);
    internal sealed class FoodDrink(string template) : Item(template);
    internal sealed class Launcher() : Mod("launcher"), IWeapon
    {
        public Il2CppReferenceArray<Slot> Chambers { get; } = [];
    }
    internal sealed class Ammo(string template, int count = 1) : Item(template, count)
    {
        internal string Caliber { get; init; } = "standard";
    }
    internal sealed class Magazine() : Mod("magazine")
    {
        internal int Count { get; set; }
        internal int MaxCount { get; init; } = 30;
        internal string Caliber { get; init; } = "standard";
        internal bool CheckCompatibility(Ammo ammo) => ammo.Caliber == Caliber;
    }
    internal sealed record Condition(float Durability, float MaxDurability);
    internal sealed class ArmorPlate(float current, float maximum) : Mod("plate")
    {
        internal Condition? Repairable { get; } = new(current, maximum);
    }
    internal sealed class Stash() : CompoundItem("stash")
    {
        internal Grid Grid => Containers.OfType<Grid>().Single();
        internal ItemTemplate? StashTemplate { get; init; }
        internal override ItemTemplate Template => StashTemplate ?? base.Template;
    }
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

    internal static partial class GearClient
    {
        internal static readonly HashSet<string> Unlocked = [];
        internal static int _revision;
        internal static Dictionary<string, WeaponBuildPart[]> WeaponBuilds = [];
        private static readonly EFT.IEftSession _session = new();
        private static readonly SpawnSession _requests = new();
        internal static event Action? Updated;
        internal static Func<int, Task<CatalogueResponse>> OnFetch = null!;
        private static Task<CatalogueResponse> Fetch(string path, int revision = -1) => OnFetch(revision);
        internal static Task RefreshSnapshot() => ReadAndApply(_session);
        internal static bool OutOfRaid { get; set; } = true;
        internal static bool ReadyFor(EFT.UI.EditBuildScreen screen) => true;
    }

    internal static partial class PreviewRows
    {
        internal static readonly Dictionary<string, Item> Previews = [];
        internal static Item? Get(string id) => Previews.GetValueOrDefault(id);
    }
}
