using SPTushonka.Reflection.Il2Cpp;
using System;
using System.Collections.Generic;
using System.Reflection;
using Diz.LanguageExtensions;
using EFT.InventoryLogic;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace Liquidwarp.Catalogue.Client;

internal static partial class PresetItems
{
    // Both preset preview and equip search through here. Mannequins pass InventoryEquipment as the source.
    private sealed class Find : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(ItemManipulator), nameof(ItemManipulator.FindUserItems));

        [PatchPostfix]
        private static void Postfix(Item presetItem, CompoundItem stashItem, SortingTable sortingTable, ref Il2CppSystem.Collections.Generic.IEnumerable<Item> __result)
        {
            if (stashItem is Stash && GearClient.OutOfRaid)
                __result = Candidates(presetItem, __result, stashItem, sortingTable).ToIl2CppList();
        }
    }

    private sealed class Transfer : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(ItemManipulator), nameof(ItemManipulator.TransferItemsFromPreset));

        [PatchPrefix]
        private static bool Prefix(Item presetItem, Il2CppSystem.Collections.Generic.IEnumerable<Item> foundItems, ItemAddress toAddress,
            CompoundItem transferSource, InventoryController inventoryController, ref Option<Il2CppSystem.Collections.Generic.IEnumerable<IOperationResult>> __result)
        {
            if (!(transferSource is Stash) || !(presetItem is ContainerCollection) || presetItem.StackMaxSize != 1 ||
                !GearClient.OutOfRaid) return true;
            // EFT otherwise unpacks even matching items with a repairable or consumable component.
            foreach (var item in ItemManipulator.SortUserItems(presetItem, foundItems))
            {
                if (!SameBuild(presetItem, item)) continue;
                if (toAddress.Equals(item.CurrentAddress))
                    __result = new Option<Il2CppSystem.Collections.Generic.IEnumerable<IOperationResult>>(new Il2CppSystem.Collections.Generic.List<IOperationResult>());
                else
                {
                    var move = ItemManipulator.Move(item, toAddress, inventoryController);
                    if (move.Failed) __result = move.Error;
                    else __result = new Option<Il2CppSystem.Collections.Generic.IEnumerable<IOperationResult>>(new Il2CppSystem.Collections.Generic.List<IOperationResult> { move.Value });
                }
                return false;
            }
            // A simulated body or the new body assigned to this entry still needs its contents fitted.
            return true;
        }
    }
}
