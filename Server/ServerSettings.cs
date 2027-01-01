using System.Text.Json;
using System.Text.Json.Serialization;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Helpers.Server;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace Liquidwarp.Catalogue.Server;

// GearDefinitions caches eligibility while building recipes at int.MaxValue.
[Injectable(InjectionType.Singleton, TypePriority = int.MaxValue - 1)]
public sealed class ServerSettings(TradersTable traders, ModHelper mods) : IOnLoad
{
    private sealed record Options
    {
        [JsonPropertyName("disableTraderCurrencyRequirements")]
        public bool DisableTraderCurrencyRequirements { get; init; } = true;

        [JsonPropertyName("restoreUnlockedItems")]
        public bool RestoreUnlockedItems { get; init; } = true;

        [JsonPropertyName("spawnedGearFoundInRaid")]
        public bool SpawnedGearFoundInRaid { get; init; } = false;

        [JsonPropertyName("categories")]
        public CategorySettings Categories { get; init; } = new();

        [JsonPropertyName("unlockThresholds")]
        public UnlockThresholds UnlockThresholds { get; init; } = new();
    }

    internal bool RestoreUnlockedItems { get; private set; } = true;
    internal bool SpawnedGearFoundInRaid { get; private set; }
    internal GearCategories Families { get; private set; } = new(new CategorySettings());
    internal CategorySettings Categories => Families.Settings;
    internal UnlockThresholds UnlockThresholds { get; private set; } = new();

    public Task OnLoadAsync(CancellationToken ct = default)
    {
        var folder = mods.GetAbsolutePathToModFolder(typeof(ServerSettings).Assembly);
        Apply(Path.Combine(folder, "settings.json"));
        return Task.CompletedTask;
    }

    internal void Apply(string path)
    {
        Options settings;
        try
        {
            using var file = File.OpenRead(path);
            settings = JsonSerializer.Deserialize<Options>(file) ?? throw new JsonException("Expected a settings object.");
            if (settings.Categories == null) throw new JsonException("Expected a categories object.");
            if (settings.UnlockThresholds == null) throw new JsonException("Expected an unlockThresholds object.");
            if (settings.UnlockThresholds.AmmoStacks < 1) throw new JsonException("unlockThresholds.ammoStacks must be positive.");
            if (settings.UnlockThresholds.ConsumableStacks < 1) throw new JsonException("unlockThresholds.consumableStacks must be positive.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Invalid Catalogue settings in '{path}'. {ex.Message}", ex);
        }

        Families = new(settings.Categories);
        UnlockThresholds = settings.UnlockThresholds;
        RestoreUnlockedItems = settings.RestoreUnlockedItems;
        SpawnedGearFoundInRaid = settings.SpawnedGearFoundInRaid;
        if (!settings.DisableTraderCurrencyRequirements) return;
        foreach (var trader in traders.Values)
        {
            if (trader?.Base?.LoyaltyLevels is not { } levels) continue;
            foreach (var level in levels)
                if (level != null) level.MinSalesSum = 0;
        }
    }
}
