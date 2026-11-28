using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Diz.LanguageExtensions;
using EFT.InventoryLogic;
using HarmonyLib;

namespace Liquidwarp.Lootprint.Client;

// EFT passes playerItems from the live Assemble call to its background planner. Carry the
// planned discards with that call so standalone simulations and overlapping builds stay independent.
[HarmonyPatch(typeof(WeaponAssembler), nameof(WeaponAssembler.Assemble))]
internal sealed class AssemblyDiscards(IEnumerable<Item> playerItems) : IEnumerable<Item>
{
    private readonly List<MoveResult> _stowed = new();
    private readonly bool _discard = Settings.DiscardParts.Value;
    public IEnumerator<Item> GetEnumerator() => playerItems.GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private static void Prefix(ref IEnumerable<Item> playerItems, out AssemblyDiscards __state)
    {
        __state = null;
        if (!GearClient.OutOfRaid) return;
        __state = new AssemblyDiscards(playerItems);
        playerItems = __state;
    }

    private static void Postfix(InventoryController inventoryController, AssemblyDiscards __state, ref Task<bool> __result)
    {
        if (__state != null) __result = __state.Finish(__result, inventoryController);
    }

    private async Task<bool> Finish(Task<bool> assembly, InventoryController controller)
    {
        if (!await assembly) return false;
        foreach (var move in _stowed)
            if (move.Item is not Magazine { Count: > 0 } && !ItemManipulator.HasLockedContent(move.Item, out _))
                await ReplaceModdingPartPatch.DiscardAt(controller, move.Item, move.To);
        return true;
    }

    [HarmonyPatch(typeof(WeaponAssembler), nameof(WeaponAssembler.AssembleAsync))]
    private static class Plan
    {
        // Mono omits the final period on a runtime-thrown null reference.
        private static readonly string NullReferenceMessage = new NullReferenceException().Message.TrimEnd('.');

        private static void Postfix(InventoryController inventoryController, IEnumerable<Item> playerItems,
            ref Option<IEnumerable<MoveResult>> __result)
        {
            if (playerItems is not AssemblyDiscards batch) return;
            if (__result.Failed)
            {
                // A full stash gives EFT a null destination. Its planner rolls back and returns only the exception text.
                if (__result.Error is StringError error && error.Error?.TrimEnd('.') == NullReferenceMessage)
                    __result = new StringError($"{error.Error}\nCheck that your stash has room for all removed parts.");
                return;
            }
            if (!batch._discard) return;

            var table = inventoryController.Inventory.SortingTable.Grid;
            var detached = new HashSet<Item>();
            foreach (var move in __result.Value)
            {
                // EFT has rolled back the simulation. A loaded cylinder still contains its original rounds here.
                var item = move.Item;
                if (item is Ammo or Magazine { Count: > 0 }) continue;
                if (move.From is SlotItemAddress && move.To.Container == table)
                    detached.Add(item);
                else if (move.From.Container == table && detached.Remove(item) && move.To is GridItemAddress to &&
                    Array.IndexOf(inventoryController.MainStorage, to.Grid) >= 0)
                    batch._stowed.Add(move);
            }
        }
    }
}
