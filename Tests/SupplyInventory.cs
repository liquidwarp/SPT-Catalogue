// Boundary doubles for the linked client code. Tests decide when the stash grant arrives.
using EFT.InventoryLogic;

namespace Comfort.Common
{
    internal static class Singleton<T> where T : new()
    {
        internal static T Instance { get; } = new();
    }
}

namespace EFT
{
    internal sealed class ItemFactory
    {
        internal Dictionary<string, ItemTemplate> ItemTemplates { get; } = [];
    }
}

namespace EFT.Communications
{
    internal static class NotificationManager
    {
        internal static string? LastMessage;
        internal static void DisplayMessageNotification(string message) => LastMessage = message;
    }
}

namespace EFT.UI
{
    internal sealed partial class ItemUiContext
    {
        internal bool IsAvailable(Item ammo) => ammo.PinLockState != EItemPinLockState.Locked;
    }
}

namespace SPTushonka.Reflection.Il2Cpp
{
    internal static class ManagedResult
    {
        internal static Task<T> AsManaged<T>(this Task<T> task) => task;
    }
}

namespace EFT.InventoryLogic
{
    internal sealed record MoveRequest(Item Item, Grid Target);
    internal sealed record Result(bool Failed);

    internal static class ItemManipulator
    {
        internal static MoveRequest Move(Item item, GridItemAddress address, SupplyInventory inventory, bool simulate) =>
            simulate ? new(item, (Grid)address.Container) : throw new InvalidOperationException("Expected a simulated move.");
    }

    internal sealed class SupplyInventory
    {
        internal SupplyInventory Inventory => this;
        internal Stash Stash { get; } = new();
        internal List<(Ammo Stack, int Count)> Loads { get; } = [];
        internal List<MoveRequest> Moves { get; } = [];
        internal bool Reject { get; set; }
        internal Task<Result> LoadMagazine(Ammo ammo, Magazine magazine, int count)
        {
            Loads.Add((ammo, count));
            if (!Reject) magazine.Count += count;
            return Task.FromResult(new Result(Reject));
        }

        internal Task<Result> TryRunNetworkTransaction(MoveRequest request)
        {
            Moves.Add(request);
            if (!Reject) request.Target.Put(request.Item, request.Target.ItemCollection.Count);
            return Task.FromResult(new Result(Reject));
        }
    }
}

namespace Liquidwarp.Catalogue.Client
{
    internal static partial class GearClient
    {
        internal static SupplyInventory? Inventory;
        internal static Func<SpawnLine, Task<List<Item>?>> OnSpawn = null!;
        internal static string? Warning;
        internal static void Warn(string message) => Warning = message;
        internal static Task<List<Item>?> Spawn(IReadOnlyList<SpawnLine> request) => OnSpawn(request.Single());
    }
}
