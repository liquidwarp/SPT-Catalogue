using System.Collections.Generic;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.Ragfair;
using EFT.UI.Screens;

namespace Liquidwarp.Catalogue.Client;

internal static class StandaloneBuild
{
    internal static SpawnLine Prepare(Weapon plan, out List<Item> locked)
    {
        var parts = new List<WeaponBuildPart> { new() { TemplateId = plan.StringTemplateId, ParentIndex = -1 } };
        var shortages = new List<Item>();
        void Visit(Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<Slot> slots, int parent)
        {
            foreach (var slot in slots)
            {
                if (slot.ContainedItem is not Mod mod) continue;
                int index = -1;
                if (!GearClient.IsUnlocked(mod)) shortages.Add(mod);
                else if (parent >= 0)
                {
                    index = parts.Count;
                    parts.Add(new() { TemplateId = mod.StringTemplateId, ParentIndex = parent, SlotId = slot.ID });
                }
                Visit(mod.Slots, index);
            }
        }
        Visit(plan.Slots, 0);
        Visit(plan.Chambers, 0);
        locked = shortages;
        return new SpawnLine { TemplateId = plan.StringTemplateId, Quantity = 1, BuildParts = parts.ToArray() };
    }

    internal static void FindParts(EditBuildScreen screen, Weapon plan, List<Item> locked)
    {
        if (EftScreenManager.Instance.CurrentScreenController.TryCast<EditBuildScreen.EditBuildScreenController>() is not { } editor ||
            editor.Closed || editor.Screen != screen) return;
        var counts = new Il2CppSystem.Collections.Generic.Dictionary<string, int>();
        foreach (var part in locked)
        {
            counts.TryGetValue(part.StringTemplateId, out var count);
            counts[part.StringTemplateId] = count + 1;
        }
        var session = editor.Session;
        session.EquipmentBuildsStorage.SearchBuildOnRagfair(new BuildItemSearchValue
        {
            BuildName = session.WeaponBuildsStorage.FindBuild(plan)?.HandbookName, BuildItems = counts, BuildCount = 1
        });
    }
}
