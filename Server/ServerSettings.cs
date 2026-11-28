using System.Text.Json;
using System.Text.Json.Serialization;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Helpers.Server;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace Liquidwarp.BottomlessRack.Server;

[Injectable(TypePriority = int.MaxValue)]
public sealed class ServerSettings(TradersTable traders, ModHelper mods, ISptLogger<ServerSettings> log) : IOnLoad
{
    private sealed record Options
    {
        [JsonPropertyName("disableTraderCurrencyRequirements")]
        public bool DisableTraderCurrencyRequirements { get; init; } = true;
    }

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
        }
        catch (FileNotFoundException)
        {
            settings = new();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            log.Warning($"Could not read {path}. Keeping the loaded trader requirements. {ex.Message}");
            return;
        }

        if (!settings.DisableTraderCurrencyRequirements) return;
        foreach (var trader in traders.Values)
        {
            if (trader?.Base?.LoyaltyLevels is not { } levels) continue;
            foreach (var level in levels)
                if (level != null) level.MinSalesSum = 0;
        }
    }
}
