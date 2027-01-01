using System.Runtime.CompilerServices;
using HarmonyLib;
using SPTarkov.Server.Core.Helpers.InRaid;
using SPTarkov.Server.Core.Helpers.Quest;
using Liquidwarp.Catalogue.Server;
using Microsoft.AspNetCore.Http;
using NUnit.Framework;
using SPTarkov.Server.Core.Callbacks;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.HttpResponse;
using SPTarkov.Server.Core.Models.Eft.Match;
using SPTarkov.Server.Core.Models.Eft.Profile;
using ItemTpl = SPTarkov.Server.Core.Models.Enums.ItemTpl;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Servers;
using SPTarkov.Server.Core.Routers;
using SPTarkov.Server.Core.Routers.Static;
using SPTarkov.Server.Core.Services.InRaid;
using SPTarkov.Server.Core.Utils.Cloners;
using Path = System.IO.Path;

namespace Liquidwarp.Catalogue.Tests;

public sealed class ProfileLoadTests : ServerFixture
{
    private static readonly string Salewa = ItemTpl.MEDKIT_SALEWA_FIRST_AID_KIT;
    private static readonly string Cms = ItemTpl.MEDICAL_CMS_SURGICAL_KIT;
    private static readonly string Water = ItemTpl.DRINK_BOTTLE_OF_WATER_06L;

    // Exercise the installed methods and Catalogue's real postfixes without starting a game server.
    private static readonly Harmony Stubs = new(MyModInfo.MOD_GUID + ".tests");
    private static readonly System.Reflection.MethodInfo PostRaid = AccessTools.DeclaredMethod(
        typeof(LocationLifecycleService), "HandlePostRaidPmc",
        [typeof(MongoId), typeof(SptProfile), typeof(PmcData), typeof(bool), typeof(bool), typeof(bool),
            typeof(EndLocalRaidRequestData), typeof(string)]);
    private static Task _stockLogin = Task.CompletedTask;

    [SetUp]
    public async Task Patch()
    {
        await new Mod(Service).OnLoadAsync();
        Stubs.Patch(AccessTools.Method(typeof(GameController), nameof(GameController.GameStart)),
            prefix: new HarmonyMethod(typeof(ProfileLoadTests), nameof(StubLogin)));
        Stubs.Patch(PostRaid, prefix: new HarmonyMethod(typeof(ProfileLoadTests), nameof(StubPostRaid)));
    }

    [TearDown]
    public void Unpatch()
    {
        Stubs.UnpatchSelf();
        new Harmony(MyModInfo.MOD_GUID).UnpatchSelf();
        _stockLogin = Task.CompletedTask;
    }

    private static bool StubLogin(ref Task __result)
    {
        __result = _stockLogin;
        return false;
    }

    private static bool StubPostRaid() => false;

    private Task Login(MongoId? session = null) =>
        ((GameController)RuntimeHelpers.GetUninitializedObject(typeof(GameController))).GameStart(
            "/client/game/start", session ?? Session, 0);

    private void FinishPmc(bool transfer = false, bool dead = false) =>
        PostRaid.Invoke(RuntimeHelpers.GetUninitializedObject(typeof(LocationLifecycleService)),
            [Session, Profile, new PmcData(), dead, !dead && !transfer, transfer, new EndLocalRaidRequestData(), "woods"]);

    [Test]
    public void OnlyPmcCompletionIsPatchedOnTheRaidService()
    {
        var targets = new Harmony(MyModInfo.MOD_GUID).GetPatchedMethods()
            .Where(method => method.DeclaringType == typeof(LocationLifecycleService));
        Assert.That(targets, Is.EqualTo(new[] { PostRaid }));
        Assert.That(Harmony.GetPatchInfo(PostRaid)!.Postfixes.Any(p => p.owner == MyModInfo.MOD_GUID), Is.True);
        var router = new CatalogueRouter(Json, Http, Service);
        foreach (var url in new[] { "/client/game/start", "/client/match/local/start", "/client/match/local/end" })
            Assert.That(router.CanHandle(url, false), Is.False);
    }

    [Test]
    public async Task OnlyFinalResultsRepairGearAcrossTransit()
    {
        var gun = NewStashItem(Rifle, 0, 0) with { Upd = new() { Repairable = new() { Durability = 36, MaxDurability = 74 } } };
        Items.Add(gun);
        await ReadProfileList();
        Assert.That(UnlockLedger.Read(Profile).Templates, Does.Contain(Rifle));
        Assert.That(gun.Upd!.Repairable!.Durability, Is.EqualTo(36));
        FinishPmc(transfer: true);
        await ReadProfileList();
        var response = await Send(Callbacks());
        Assert.That(response.ProfileChanges[Session].Items!.ChangedItems, Is.Empty);
        Assert.That(gun.Upd.Repairable.Durability, Is.EqualTo(36));

        FinishPmc();
        Assert.That(gun.Upd.Repairable.Durability, Is.EqualTo(Templates.Items[Rifle].Properties!.MaxDurability));
        var snapshot = await ReadProfileList();
        var restored = snapshot.Inventory!.Items!.Single(i => i.Id == gun.Id).Upd!.Repairable!;
        Assert.That(restored, Is.EqualTo(gun.Upd.Repairable));
        Assert.That(restored.Durability, Is.EqualTo(Templates.Items[Rifle].Properties!.MaxDurability));
        Assert.That(restored.MaxDurability, Is.EqualTo(restored.Durability));
    }

    [Test]
    public async Task LoginDiscoversAndRestoresOnlyThatPlayerBeforeProfileRead()
    {
        var gun = NewStashItem(Rifle, 0, 0) with { Upd = new() { Repairable = new() { Durability = 12, MaxDurability = 70 } } };
        Items.Add(gun);
        await Login(new MongoId());
        Assert.That(gun.Upd!.Repairable!.Durability, Is.EqualTo(12));

        var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _stockLogin = pending.Task;
        var login = Login();
        Assert.That(gun.Upd.Repairable.Durability, Is.EqualTo(12));
        Assert.That(UnlockLedger.Read(Profile).Templates, Does.Not.Contain(Rifle));
        pending.SetResult();
        await login.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.That(UnlockLedger.Read(Profile).Templates, Does.Contain(Rifle));
        Assert.That(gun.Upd.Repairable.Durability, Is.EqualTo(Templates.Items[Rifle].Properties!.MaxDurability));
        gun.Upd.Repairable.Durability = 64;
        var snapshot = await ReadProfileList();
        Assert.That(snapshot.Inventory!.Items!.Single(i => i.Id == gun.Id).Upd!.Repairable!.Durability,
            Is.EqualTo(64));
    }

    [Test]
    public void FailedLoginDoesNotDiscoverOrRepairItems()
    {
        var gun = NewStashItem(Rifle, 0, 0) with { Upd = new() { Repairable = new() { Durability = 12, MaxDurability = 70 } } };
        Items.Add(gun);
        var failure = new InvalidOperationException("Login failed");
        _stockLogin = Task.FromException(failure);
        Assert.That(Assert.ThrowsAsync<InvalidOperationException>(() => Login()), Is.SameAs(failure));
        Assert.That(UnlockLedger.Read(Profile).Templates, Does.Not.Contain(Rifle));
        Assert.That(gun.Upd!.Repairable!.Durability, Is.EqualTo(12));
    }

    [Test]
    public async Task LoginWaitsForInventoryAndReleasesTheGateAfterDiscoveryFailure()
    {
        new UnlockLedger { SchemaVersion = 99 }.Write(Profile);
        var gate = Service.Gate(Session);
        await gate.WaitAsync();
        Task login;
        try
        {
            login = Login();
            Assert.That(login.IsCompleted, Is.False);
        }
        finally { gate.Release(); }
        await login.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.That(gate.CurrentCount, Is.EqualTo(1));
    }

    [Test]
    public async Task FinalPmcResultRestoresOwnedItemsBeforeTheRaidSave()
    {
        Award(Salewa, Ammo);
        var rifle = NewItem(Rifle, Inventory.Equipment!.Value, "FirstPrimaryWeapon") with
        {
            Upd = new() { Repairable = new() { Durability = 24, MaxDurability = 65 },
                SpawnedInSession = true, FireMode = new() { FireMode = "single" } }
        };
        var magazine = NewItem(Magazine, rifle.Id, "mod_magazine");
        var rounds = NewItem(Ammo, magazine.Id, "cartridges") with { Upd = new() { StackObjectsCount = 7 } };
        var rig = NewStashItem(ItemTpl.CHESTRIG_SCAV_VEST, 0, 0);
        var med = NewItem(Salewa, rig.Id, "2") with { Upd = new() { MedKit = new() { HpResource = 21 } } };
        var surgery = NewItem(Cms, rig.Id, "3") with { Upd = new() { MedKit = new() { HpResource = 2 } } };
        var drink = NewStashItem(Water, 5, 0) with { Upd = new() { FoodDrink = new() { HpPercent = 11 } } };
        var unowned = NewItem(Salewa, new MongoId()) with { Upd = new() { MedKit = new() { HpResource = 9 } } };
        Items.AddRange([rifle, magazine, rounds, rig, med, surgery, drink, NewStashItem(Water, 6, 0), unowned]);
        var ids = Items.Select(i => i.Id).ToArray();

        await Settings.OnLoadAsync();
        FinishPmc();
        await Saves.SaveProfileAsync(Session);
        var saved = Json.DeserializeFromFile<SptProfile>($"user/profiles/{Session}.json")!;
        var retained = saved.CharacterData!.PmcData!.Inventory!.Items!;
        Assert.That(retained.Select(i => i.Id), Is.EqualTo(ids));
        Upd State(Item item) => retained.Single(i => i.Id == item.Id).Upd!;
        var max = Templates.Items[Rifle].Properties!.MaxDurability;
        Assert.That(State(rifle).Repairable, Is.EqualTo(new UpdRepairable { Durability = max, MaxDurability = max }));
        Assert.That(State(rifle).SpawnedInSession, Is.True);
        Assert.That(State(rifle).FireMode!.FireMode, Is.EqualTo("single"));
        Assert.That(State(rounds).StackObjectsCount, Is.EqualTo(7));
        Assert.That(State(med).MedKit!.HpResource, Is.EqualTo(Templates.Items[Salewa].Properties!.MaxHpResource));
        Assert.That(State(surgery).MedKit!.HpResource, Is.EqualTo(2));
        Assert.That(State(drink).FoodDrink!.HpPercent, Is.EqualTo(Templates.Items[Water].Properties!.MaxResource));
        Assert.That(State(unowned).MedKit!.HpResource, Is.EqualTo(9));
        Assert.That(UnlockLedger.Read(saved).Templates, Does.Contain(Rifle).And.Contain(Water).And.Not.Contain(Cms));
    }

    [Test]
    public async Task PostDeathProfileRestoresOnlyRetainedItems()
    {
        Award(Salewa);
        var safe = NewItem(ItemTpl.SECURE_CONTAINER_ALPHA, Inventory.Equipment!.Value, "SecuredContainer");
        var kept = NewItem(Salewa, safe.Id, "main") with { Upd = new() { MedKit = new() { HpResource = 7 } } };
        var lost = NewItem(Rifle, Inventory.Equipment.Value, "FirstPrimaryWeapon") with
            { Upd = new() { Repairable = new() { Durability = 15, MaxDurability = 60 } } };
        var optic = NewItem(Optic, lost.Id, "mod_scope");
        Items.AddRange([safe, kept, lost, optic]);
        var loss = new LostOnDeathConfig { Equipment = new() { FirstPrimaryWeapon = true, SecuredContainer = false } };
        new InRaidHelper(TestLog.For<InRaidHelper>(), Templates, Placement, null!, loss, Cloner).DeleteInventory(Pmc, Session);
        FinishPmc(dead: true);
        Assert.That(kept.Upd!.MedKit!.HpResource, Is.EqualTo(Templates.Items[Salewa].Properties!.MaxHpResource));
        Assert.That(lost.Upd!.Repairable!.Durability, Is.EqualTo(15));

        var snapshot = await ReadProfileList();

        Assert.That(Items, Does.Contain(kept).And.Not.Contain(lost).And.Not.Contain(optic));
        var returned = snapshot.Inventory!.Items!.Single(i => i.Id == kept.Id);
        Assert.That(returned.Upd!.MedKit!.HpResource, Is.EqualTo(Templates.Items[Salewa].Properties!.MaxHpResource));
        Assert.That(UnlockLedger.Read(Profile).Templates, Does.Not.Contain(Rifle).And.Not.Contain(Optic));
    }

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
