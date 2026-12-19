using HarmonyLib;
using SPTarkov.Server.Core.Helpers.Quest;
using Liquidwarp.Catalogue.Server;
using Microsoft.AspNetCore.Http;
using NUnit.Framework;
using SPTarkov.Server.Core.Callbacks;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.HttpResponse;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Servers;
using SPTarkov.Server.Core.Routers;
using SPTarkov.Server.Core.Routers.Static;
using SPTarkov.Server.Core.Utils.Cloners;

namespace Liquidwarp.Catalogue.Tests;

public sealed class ProfileLoadTests : ServerFixture
{
    [SetUp]
    public Task Patch() => new Mod(Service, TestLog.For<Mod>()).OnLoadAsync();

    [TearDown]
    public void Unpatch() => new Harmony(MyModInfo.MOD_GUID).UnpatchSelf();

    [Test]
    public async Task ProfileListDiscoversExistingHoldings()
    {
        Items.Add(NewItem(Magazine, Inventory.Stash!.Value, "hideout"));
        Assert.That((await ReadProfileList()).Id, Is.EqualTo(Session));
        Assert.That(UnlockLedger.Read(Profile).Templates, Does.Contain(Magazine));
    }

    private sealed class ProfileCloner(ICloner cloner, Action beforeClone) : ICloner
    {
        public T? Clone<T>(T? obj)
        {
            if (obj is SptProfile) beforeClone();
            return cloner.Clone(obj);
        }
    }

    private async Task<PmcData> ReadProfileList(Action? beforeStockAction = null, Action? beforeClone = null)
    {
        var profiles = beforeClone == null ? Profiles : new ProfileHelper(TestLog.For<ProfileHelper>(), Templates, Globals,
            new ProfileCloner(Cloner, beforeClone), Saves, null!, null!, null!, null!);
        var install = Environment.GetEnvironmentVariable("CATALOGUE_TEST_SPT_PATH")!;
        var questConfig = Json.DeserializeFromFile<QuestConfig>(Path.Combine(install, "SPT_Runtime/SPT_Data/configs/quest.json"))!;
        var chapters = new MainStoryChapterHelper(Templates, new(), null!);
        var story = new StoryProgressHelper(Templates, new(), Outputs, null!, null!, null!, null!, chapters, questConfig, Cloner);
        var quests = new QuestHelper(TestLog.For<QuestHelper>(), Templates, new(), Outputs, Profiles, null!, null!,
            null!, null!, story, null!, Localizer, null!, chapters, Globals, Cloner);
        var controller = new ProfileController(TestLog.For<ProfileController>(), Saves, null!, null!, profiles, quests,
            ItemHelper, Templates, Cloner, null!);
        var callbacks = new ProfileCallbacks(Http, new(), controller, null!, Profiles);
        var stock = new ProfileStaticRouter(callbacks, Json);
        if (beforeStockAction != null) stock.OnBeforeAction += (_, _) => beforeStockAction();
        // A later Catalogue route returning a string would erase SPT's streamed response.
        var router = new HttpRouter([stock, new CatalogueRouter(Json, Http, Service)], []);
        var request = new DefaultHttpContext().Request;
        request.Path = "/client/game/profile/list";
        var response = await router.GetResponseObjectAsync(request, Session, null);
        Assert.That(response, Is.TypeOf<StreamedJsonBody>());
        var body = (GetBodyResponseData<List<PmcData>>)((StreamedJsonBody)response!).Payload!;
        return body.Data![0];
    }

    [Test]
    public async Task InventoryBatchWaitsForTheProfileClone()
    {
        var timeout = TimeSpan.FromSeconds(5);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var resume = new ManualResetEventSlim();
        var reading = Task.Run(() => ReadProfileList(beforeClone: () =>
        {
            entered.TrySetResult();
            if (!resume.Wait(timeout)) throw new TimeoutException("The test never released the profile clone.");
        }));
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stock = Callbacks(new SpawnRouter(Service));
        Task batch;
        try
        {
            await entered.Task.WaitAsync(timeout);
            Assert.That(Service.Gate(Session).CurrentCount, Is.Zero);
            batch = Task.Run(async () =>
            {
                started.SetResult();
                var result = await Send(stock, new { Action = GearProtocol.Action, sequence = 1,
                    lines = new[] { new { templateId = Optic, quantity = 1 } } });
                Assert.That(result.Warnings, Is.Empty);
            });
            await started.Task.WaitAsync(timeout);
            Assert.That(batch.Wait(TimeSpan.FromMilliseconds(100)), Is.False);
        }
        finally { resume.Set(); }
        var snapshot = await reading.WaitAsync(timeout);
        await batch.WaitAsync(timeout);
        Assert.That(snapshot.Inventory!.Items!.Any(i => i.Template == Optic), Is.False);
        Assert.That(Items.Count(i => i.Template == Optic), Is.EqualTo(1));
        Assert.That(Service.Gate(Session).CurrentCount, Is.EqualTo(1));
    }

    [Test]
    public void ProfileCloneFailureReleasesTheInventoryGate()
    {
        Assert.ThrowsAsync<InvalidOperationException>(() =>
            ReadProfileList(beforeClone: () => throw new InvalidOperationException("Failed clone")));
        Assert.That(Service.Gate(Session).CurrentCount, Is.EqualTo(1));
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
