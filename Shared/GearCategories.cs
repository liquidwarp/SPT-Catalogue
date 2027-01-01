using System.Collections.Generic;
using System.Text.Json.Serialization;
#if CATALOGUE_CLIENT
using TemplateId = System.String;
#else
using TemplateId = SPTarkov.Server.Core.Models.Common.MongoId;
#endif

namespace Liquidwarp.Catalogue;

public sealed record UnlockThresholds
{
    [JsonPropertyName("ammoStacks")] public int AmmoStacks { get; init; } = 5;
    [JsonPropertyName("consumableStacks")] public int ConsumableStacks { get; init; } = 5;

    internal long RequiredUnits(int stackSize, bool ammunition) => (long)stackSize * (ammunition ? AmmoStacks : ConsumableStacks);
}

public sealed record CategorySettings
{
    [JsonPropertyName("gear")] public bool Gear { get; init; } = true;
    [JsonPropertyName("ammunition")] public bool Ammunition { get; init; } = true;
    [JsonPropertyName("consumables")] public bool Consumables { get; init; } = true;
}

internal sealed class GearCategories
{
    internal const int MaxDepth = 64;
    internal const string SpecialWeaponClass = "specialWeapon";
    internal const string Ammo = "5485a8684bdc2da71d8b4567";
    internal const string AmmoBox = "543be5cb4bdc2deb348b4568";
    internal const string Grenade = "543be6564bdc2df4348b4568";
    internal const string Medicine = "543be5664bdc2dd4348b4569";
    internal const string Provisions = "543be6674bdc2df1348b4569";
    internal static readonly HashSet<TemplateId> Ammunition = [Ammo, AmmoBox, Grenade];
    private static readonly HashSet<TemplateId> Consumables = [Medicine, Provisions];
    internal static readonly HashSet<TemplateId> Supplies = [.. Ammunition, .. Consumables];

    private static readonly HashSet<TemplateId> Gear =
    [
        "5422acb9af1c889c16000029", // Weapon
        "5447e1d04bdc2dff2f8b4567", // Knife
        "5448fe124bdc2da5018b4567", // Mod
        "5448bc234bdc2d3c308b4569", // Magazine
        "5448e54d4bdc2dcc718b4568", // Armor
        "644120aa86ffbe10ee032b6f", // Armor plate
        "57bef4c42459772e8d35a53b", // Armored equipment
        "5448e5284bdc2dcb718b4567", // Vest
        "5448e53e4bdc2d60728b4567", // Backpack
        "5a341c4086f77401f2541505", // Headwear
        "5645bcb74bdc2ded0b8b4578", // Headphones
        "5a341c4686f77469e155819e", // Face cover
        "5448e5724bdc2ddf718b4568", // Visors
        "5b3f15d486f77432d0509248"  // Armband
    ];

    internal static readonly HashSet<TemplateId> Exclusions =
    [
        "65649eb40bf0ed77b8044453" // Built-in inserts
    ];

    internal readonly CategorySettings Settings;
    internal readonly HashSet<TemplateId> Enabled = [];

    internal GearCategories(CategorySettings settings)
    {
        Settings = settings;
        if (settings.Gear) Enabled.UnionWith(Gear);
        if (settings.Ammunition) Enabled.UnionWith(Ammunition);
        if (settings.Consumables) Enabled.UnionWith(Consumables);
    }
}
