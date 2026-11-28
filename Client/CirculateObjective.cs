using EFT;
using EFT.InventoryLogic;
using EFT.Quests;
using EFT.UI;
using HarmonyLib;

namespace Liquidwarp.BottomlessRack.Client;

[HarmonyPatch(typeof(QuestObjectiveView), nameof(QuestObjectiveView.Show))]
internal static class CirculateObjective
{
    internal static readonly MongoID ConditionId = GearProtocol.CirculateConditionId;

    private static void Postfix(Condition condition, ItemController itemController)
    {
        if (condition.id == ConditionId && itemController is InventoryController inventory)
            GearClient.Enter(inventory);
    }
}
