using System.Text.Json;
using HarmonyLib;
using Liquidwarp.Lootprint.Server;
using Microsoft.AspNetCore.Http;
using NUnit.Framework;
using SPTarkov.Server.Core.Callbacks;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.Helpers.Commerce;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Helpers.Quest;
using SPTarkov.Server.Core.Helpers.Server;
using SPTarkov.Server.Core.Helpers.Traders;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.HttpResponse;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Servers;
using SPTarkov.Server.Core.Routers;
using SPTarkov.Server.Core.Routers.ItemEvents;
using SPTarkov.Server.Core.Routers.Static;
using SPTarkov.Server.Core.Servers.Ws;
using SPTarkov.Server.Core.Services.Commerce;
using SPTarkov.Server.Core.Services.Locales;
using Path = System.IO.Path;

namespace Liquidwarp.Lootprint.Tests;

public sealed class CirculateTests : ServerFixture
{
    private const string OldId = "666973ee1d80fbbbfeaf46c9";
    private const string QuestId = GearProtocol.CirculateQuestId;
    private const string CounterId = GearProtocol.CirculateConditionId;
    private string[] _models = [];
    private readonly string _data = Path.Combine(Environment.GetEnvironmentVariable("LOOTPRINT_TEST_SPT_PATH")!, "SPT_Runtime", "SPT_Data");

    [SetUp]
    public async Task LoadQuest()
    {
        using var file = File.OpenRead(Path.Combine(_data, "database/templates/quests.json"));
        using var db = JsonDocument.Parse(file);
        var quest = Json.Deserialize<Quest>(db.RootElement.GetProperty(QuestId).GetRawText())!;
        Templates.Quests[QuestId] = quest;
        var objective = quest.Conditions.AvailableForFinish!.Single();
        _models = objective.Target!.List!.Distinct().ToArray();
        Locales.Global["en"] = new(() => new(), true);
        await Circulate.OnLoadAsync();
        Assert.That(objective.Id, Is.EqualTo(new MongoId(CounterId)));
        Assert.That(objective.Target!.List, Is.Empty);
        Assert.That(objective.Value, Is.EqualTo(50));
        Assert.That(Locales.Global["en"].Value![CounterId], Does.Contain("backpack"));
        await new Mod(Service, TestLog.For<Mod>()).OnLoadAsync();
    }

    [TearDown]
    public void Unpatch() => new Harmony(MyModInfo.MOD_GUID).UnpatchSelf();

    private ItemEventCallbacks Quests()
    {
        Pmc.Info!.GameVersion = "standard";
        Pmc.RepeatableQuests = [];
        Pmc.TradersInfo![Traders.RAGMAN] = new() { Standing = 0 };
        TradersDb[Traders.RAGMAN] = Offer(Traders.RAGMAN);
        var connections = new SptWebSocketConnectionHandler(TestLog.For<SptWebSocketConnectionHandler>(), null!, Json, Profiles, []);
        var notify = new NotificationSendHelper(TestLog.For<NotificationSendHelper>(), connections, Saves, new(), new(), Json);
        var mail = new MailSendService(TestLog.For<MailSendService>(), Templates, new(), Saves, new(null!),
            new(TestLog.For<DialogueHelper>(), Profiles), notify, null!, ItemHelper, Cloner);
        var trader = new TraderHelper(TestLog.For<TraderHelper>(), Globals, TradersDb, Profiles, null!, null!, null!, new(), null!, null!);
        var rewards = new RewardHelper(TestLog.For<RewardHelper>(), Globals, null!, Templates, new(), ItemHelper, Profiles, Localizer,
            trader, new(Globals, ItemHelper, Cloner), null!, notify, Cloner);
        var questRewards = new QuestRewardHelper(TestLog.For<QuestRewardHelper>(), Templates, new(InventoryConfig), Profiles, rewards, Localizer, Cloner);
        var locale = new LocaleService(TestLog.For<LocaleService>(), Locales,
            Json.DeserializeFromFile<LocaleConfig>(Path.Combine(_data, "configs/locale.json"))!);
        var config = Json.DeserializeFromFile<QuestConfig>(Path.Combine(_data, "configs/quest.json"))!;
        var helper = new QuestHelper(TestLog.For<QuestHelper>(), Templates, new(), Outputs, locale, Profiles, questRewards,
            rewards, Localizer, null!, mail, config, Cloner);
        var controller = new QuestController(TestLog.For<QuestController>(), new(), Http, Outputs, mail, helper, questRewards, Localizer, Cloner);
        return Callbacks(new QuestItemEventRouter(new QuestCallbacks(Http, controller, null!)));
    }

    [TestCase(12)]
    [TestCase(50)]
    public async Task CatalogueUnlocksDriveNativeAcceptanceAndRewards(int priorUnlocks)
    {
        Award(_models.Take(priorUnlocks).ToArray());
        var stock = Quests();
        var finish = new { Action = "QuestComplete", qid = QuestId };
        Assert.That((await Send(stock, new { Action = "QuestAccept", qid = QuestId, type = "accept" })).Warnings, Is.Empty);
        var counter = Pmc.TaskConditionCounters![CounterId];
        Assert.That(counter.Value, Is.EqualTo(priorUnlocks));
        if (priorUnlocks < 50)
        {
            await Issue(1, (_models[0], 1));
            Items.Add(NewItem(_models[0], Inventory.Stash!.Value, "hideout"));
            Assert.That((await Service.Read(Session, true, default)).CirculateProgress, Is.EqualTo(priorUnlocks));
            foreach (var tpl in _models[priorUnlocks..49]) Items.Add(NewItem(tpl, Inventory.Stash.Value, "hideout"));
            Assert.That((await Service.Read(Session, true, default)).CirculateProgress, Is.EqualTo(49));
            Assert.That(counter.Value, Is.EqualTo(49));
            Items.Add(NewItem(_models[49], Inventory.Stash.Value, "hideout"));
        }
        Assert.That((await Send(stock, finish)).Warnings, Is.Empty);
        Assert.That(Pmc.Quests!.Single().Status, Is.EqualTo(QuestStatusEnum.Success));
        Assert.That(counter.Value, Is.EqualTo(50));
        Assert.That(Pmc.Info!.Experience, Is.EqualTo(32000));
    }

    [Test]
    public async Task SubmittedCompletionReachesSptIndependentlyOfTheCatalogueCount()
    {
        var stock = Quests();
        await Send(stock, new { Action = "QuestAccept", qid = QuestId, type = "accept" });
        Assert.That(Pmc.TaskConditionCounters![CounterId].Value, Is.Zero);
        Assert.That((await Send(stock, new { Action = "QuestComplete", qid = QuestId })).Warnings, Is.Empty);
        Assert.That(Pmc.Quests!.Single().Status, Is.EqualTo(QuestStatusEnum.Success));
    }

    [TestCase(QuestStatusEnum.Started, 123, 1)]
    [TestCase(QuestStatusEnum.Started, 250, 50)]
    [TestCase(QuestStatusEnum.AvailableForFinish, 123, 50)]
    [TestCase(QuestStatusEnum.Success, 250, null)]
    public async Task ExistingProfilesKeepEarnedUnlocksAndTurnIns(QuestStatusEnum status, int sales, int? expectedCounter)
    {
        Pmc.Quests!.Add(new() { QId = QuestId, Status = status, StartTime = 0, StatusTimers = [] });
        Pmc.TaskConditionCounters![OldId] = new() { Id = OldId, SourceId = QuestId, Type = "SellItemToTrader", Value = sales };
        Award(_models[0]);
        Items.Add(NewItem(Magazine, Inventory.Stash!.Value, "hideout"));
        var returned = await ReadProfileList();
        Assert.That(returned.TaskConditionCounters!.GetValueOrDefault(CounterId)?.Value, Is.EqualTo(expectedCounter));
        Assert.That(returned.Quests!.Single().Status, Is.EqualTo(status));
        Assert.That(UnlockLedger.Read(Profile).Templates, Does.Contain(Magazine));
        Assert.That((await Service.Read(Session, true, default)).CirculateProgress, Is.EqualTo(expectedCounter ?? 50));
    }

    private async Task<PmcData> ReadProfileList(Action? beforeStockAction = null)
    {
        var controller = new ProfileController(TestLog.For<ProfileController>(), Saves, null!, null!, null!, Profiles);
        var callbacks = new ProfileCallbacks(Http, new(), controller, Profiles);
        var stock = new ProfileStaticRouter(callbacks, Json);
        if (beforeStockAction != null) stock.OnBeforeAction += (_, _) => beforeStockAction();
        // A later Lootprint route returning a string would erase SPT's streamed response.
        var router = new HttpRouter([stock, new CatalogueRouter(Json, Http, Service)], []);
        var request = new DefaultHttpContext().Request;
        request.Path = "/client/game/profile/list";
        var response = await router.GetResponseObjectAsync(request, Session, null);
        Assert.That(response, Is.TypeOf<StreamedJsonBody>());
        var body = (GetBodyResponseData<List<PmcData>>)((StreamedJsonBody)response!).Payload!;
        return body.Data![0];
    }

    [Test]
    public async Task ProfileListWaitsForInventoryAndStillLoadsAfterDiscoveryFails()
    {
        new UnlockLedger { SchemaVersion = 99 }.Write(Profile);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var gate = Service.Gate(Session);
        await gate.WaitAsync();
        Task<PmcData> pending;
        try
        {
            pending = Task.Run(() => ReadProfileList(entered.SetResult));
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.That(pending.Wait(TimeSpan.FromMilliseconds(100)), Is.False);
        }
        finally { gate.Release(); }
        Assert.That((await pending.WaitAsync(TimeSpan.FromSeconds(5))).Id, Is.EqualTo(Session));
        Assert.That(gate.CurrentCount, Is.EqualTo(1));
    }
}
