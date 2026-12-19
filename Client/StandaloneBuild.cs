using System.Collections.Generic;
using EFT.InventoryLogic;
using EFT.UI;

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

    internal static bool CanSupplyBody(EditBuildScreen screen, Weapon plan) =>
        screen._itemBody == null && GearClient.ReadyFor(screen.InventoryController) && GearClient.IsUnlocked(plan);
}
