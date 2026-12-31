using System;
using System.Collections.Generic;
using EFT.InventoryLogic;

namespace Liquidwarp.Catalogue.Client;

internal static partial class SupplyMenu
{
    internal static int ManualQuantity(ItemTemplate template) =>
        template is AmmoTemplate ? checked(template.StackMaxSize * 3) : 1;

    internal enum Category { Medkits, InjuryTreatment, Pills, Injectors, Food, Drinks, Throwables }

    // EFT uses the handbook category ID itself as its localization key.
    internal static readonly Dictionary<Category, string> HandbookIds = new()
    {
        [Category.Medkits] = "5b47574386f77428ca22b338",
        [Category.InjuryTreatment] = "5b47574386f77428ca22b339",
        [Category.Pills] = "5b47574386f77428ca22b337",
        [Category.Injectors] = "5b47574386f77428ca22b33a",
        [Category.Food] = "5b47574386f77428ca22b336",
        [Category.Drinks] = "5b47574386f77428ca22b335",
        [Category.Throwables] = "5b5f7a2386f774093f2ed3c4"
    };

    internal static SortedDictionary<Category, List<ItemTemplate>> Categories(
        IEnumerable<ItemTemplate> templates, Func<string, string?> parentOf)
    {
        var groups = new SortedDictionary<Category, List<ItemTemplate>>();
        foreach (var template in templates)
        {
            if (CategoryFor(template, parentOf) is not { } category) continue;
            if (!groups.TryGetValue(category, out var choices)) groups.Add(category, choices = new());
            choices.Add(template);
        }
        return groups;
    }

    internal static Category? CategoryFor(ItemTemplate template, Func<string, string?> parentOf)
    {
        if (template is not (MedsTemplate or FoodDrinkTemplate or ThrowWeapTemplate)) return null;

        // Mods can nest categories under the vanilla ones. Bound the walk for malformed trees.
        var id = template.StringId;
        for (int depth = 0; depth < GearCategories.MaxDepth && parentOf(id) is { Length: > 0 } parent; depth++)
        {
            foreach (var (category, handbookId) in HandbookIds)
                if (parent == handbookId) return category;
            id = parent;
        }

        // Some vanilla supplies, including Sanitar's kits, have no handbook entry.
        return template switch
        {
            MedKitTemplate => Category.Medkits,
            DrugsTemplate => Category.Pills,
            StimulatorTemplate => Category.Injectors,
            MedsTemplate => Category.InjuryTreatment,
            DrinkTemplate => Category.Drinks,
            FoodDrinkTemplate => Category.Food,
            ThrowWeapTemplate => Category.Throwables,
            _ => null
        };
    }
}
