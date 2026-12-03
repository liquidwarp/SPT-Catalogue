using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Routers.SaveLoad;
using SPTarkov.Server.Core.Servers;
using SPTarkov.Server.Core.Services.Profile;
using SPTarkov.Server.Core.Utils;
using SPTarkov.Server.Core.Utils.Json;
using Path = System.IO.Path;

namespace Liquidwarp.Catalogue.Tests;

internal static class StockProfileSave
{
    // The NUnit host runs the modded phases. This entry point runs in the fixture's temporary SPT directory.
    private static async Task Main(string[] args)
    {
        if (args is not ["--stock-save", var profileId, var stackId])
            throw new ArgumentException("Run the persistence test with build.ps1 -Test.");

        var data = Path.Combine(Environment.GetEnvironmentVariable("CATALOGUE_TEST_SPT_PATH")!, "SPT_Runtime", "SPT_Data");
        var json = new JsonUtil([new SptJsonConverterRegistrator()]);
        var config = json.DeserializeFromFile<CoreConfig>(Path.Combine(data, "configs/core.json"))!;
        var validator = new ProfileValidatorHelper(LoadTemplates(json, data), new(), config, TestLog.For<ProfileValidatorHelper>(), null!);
        var migrations = new ProfileMigrationService([], validator, new(), TestLog.For<ProfileMigrationService>());
        var saves = new SaveServer(new(), [new ProfileSaveLoadRouter(), new HealthSaveLoadRouter(),
            new InraidSaveLoadRouter(), new InsuranceSaveLoadRouter()], json, new(null!), migrations, null!, TestLog.For<SaveServer>(), config);
        var session = new MongoId(profileId);
        await saves.LoadProfileAsync(session);
        if (saves.IsProfileInvalidOrUnloadable(session)) throw new InvalidDataException("Stock SPT rejected the saved profile.");

        var items = saves.GetProfile(session).CharacterData!.PmcData!.Inventory!.Items!;
        var ammoId = new MongoId(stackId);
        items.Single(item => item.Id == ammoId).Upd!.StackObjectsCount -= 1;
        await saves.SaveProfileAsync(session);
        if (AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name == "Liquidwarp-Catalogue.Server"))
            throw new InvalidOperationException("The stock save process loaded the Catalogue server assembly.");
    }

    internal static TemplateTable LoadTemplates(JsonUtil json, string data)
    {
        var items = json.DeserializeFromFile<Dictionary<MongoId, TemplateItem>>(Path.Combine(data, "database/templates/items.json"))!;
        return new() { MainQuestNotes = [], MainQuests = new() { Chapters = [] }, QuestChains = new() { Elements = [] },
            VariableGroups = [], QuestVariables = [], SubtitleTracks = [], Tapes = [], Endings = new() { Elements = [] },
            LeagueRanks = [], Items = items, Character = [], CustomisationStorage = [], Prestige = null!, Quests = [],
            RepeatableQuests = null!, Handbook = null!, Customization = [], Dialogue = null!, Profiles = [], Prices = [],
            DefaultEquipmentPresets = [], Achievements = [], CustomAchievements = [], LocationServices = null! };
    }
}
