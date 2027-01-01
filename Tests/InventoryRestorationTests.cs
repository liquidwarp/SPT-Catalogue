using HarmonyLib;
using Liquidwarp.Catalogue.Server;
using NUnit.Framework;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.DI.Routing;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Request;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Inventory;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Routers.ItemEvents;

namespace Liquidwarp.Catalogue.Tests;

public sealed class InventoryRestorationTests : ServerFixture
{
    private static readonly string Salewa = ItemTpl.MEDKIT_SALEWA_FIRST_AID_KIT;
    private static readonly string Cms = ItemTpl.MEDICAL_CMS_SURGICAL_KIT;
    private static readonly string Water = ItemTpl.DRINK_BOTTLE_OF_WATER_06L;

    [SetUp]
    public Task Patch() => new Mod(Service).OnLoadAsync();

    [TearDown]
    public void Unpatch() => new Harmony(MyModInfo.MOD_GUID).UnpatchSelf();

    [TestCase("{}", true)]
    [TestCase("""{"restoreUnlockedItems":false}""", false)]
    [TestCase("""{"restoreUnlockedItems":true,"disableTraderCurrencyRequirements":false}""", true)]
    public async Task CatalogueReadAndEmptyBatchLeaveRepairsForLogin(string json, bool enabled)
    {
        var path = $"{Session}.json";
        File.WriteAllText(path, json);
        Settings.Apply(path);
        Award(Cms);
        var surgery = NewStashItem(Cms, 0, 0) with { Upd = new() { MedKit = new() { HpResource = 1 } } };
        Items.Add(surgery);

        var expected = enabled ? Templates.Items[Cms].Properties!.MaxHpResource : 1;
        var first = await Service.ReadCatalogue(Session, null, default);
        await Service.ReadCatalogue(Session, first.Revision, default);
        Assert.That(surgery.Upd!.MedKit!.HpResource, Is.EqualTo(1));
        var result = await Send(Callbacks());
        Assert.That(result.ProfileChanges[Session].Items!.ChangedItems, Is.Empty);
        Assert.That(surgery.Upd.MedKit.HpResource, Is.EqualTo(1));
        Service.RestoreProfile(Session);
        Assert.That(surgery.Upd.MedKit.HpResource, Is.EqualTo(expected));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task DirectGrantUnlocksOnReadButMovingTheExistingKitDoesNotRefillIt(bool differentOwnerId)
    {
        var partial = NewStashItem(Salewa, 0, 0) with { Upd = new() { MedKit = new() { HpResource = 10 } } };
        Items.Add(partial);
        AddFullStacks(Salewa, Settings.UnlockThresholds.ConsumableStacks - 1);
        var before = await Service.ReadCatalogue(Session, null, default);
        Assert.That(before.Templates, Does.Not.Contain(Salewa));
        Items.Add(NewStashItem(Salewa, 2, 0));
        var after = await Service.ReadCatalogue(Session, before.Revision, default);
        Assert.That(after.Templates, Does.Contain(Salewa));
        Assert.That(partial.Upd!.MedKit!.HpResource, Is.EqualTo(10));

        Profile.CharacterData!.ScavData = new() { Id = new MongoId() };
        Inventory.FastPanel = [];
        var result = await Send(Callbacks(InventoryActions()), new
        {
            Action = "Move", item = partial.Id.ToString(),
            fromOwner = new { id = (differentOwnerId ? new MongoId() : Session).ToString(), type = "Profile" },
            to = new { id = Inventory.Stash!.Value.ToString(), container = "hideout", location = new { x = 5, y = 0, r = 0 } }
        });
        Assert.That(result.Warnings, Is.Empty);
        Assert.That(result.ProfileChanges[Session].Items!.ChangedItems, Is.Empty);
        Assert.That(partial.Location?.Value is ItemLocation { X: 5 }, Is.True);
        Assert.That(partial.Upd.MedKit.HpResource, Is.EqualTo(10));
        Service.RestoreProfile(Session);
        Assert.That(partial.Upd.MedKit.HpResource, Is.EqualTo(Templates.Items[Salewa].Properties!.MaxHpResource));
    }

    [TestCase(5, 55)]
    [TestCase(5, null)]
    [TestCase(null, 55)]
    public async Task PartialResourceAndFoodDrinkCannotUnlockEachOther(int? remaining, int? consumed)
    {
        var fence = NewStashItem(Water, 0, 0) with
            { Upd = new() { Resource = new() { Value = remaining, UnitsConsumed = consumed } } };
        var other = NewStashItem(Water, 1, 0) with { Upd = new() { FoodDrink = new() { HpPercent = 8 } } };
        Items.AddRange([fence, other]);
        AddFullStacks(Water, Settings.UnlockThresholds.ConsumableStacks - 1);
        var before = Json.Serialize(Items);
        Service.RestoreProfile(Session);
        Assert.That(UnlockLedger.Read(Profile).Templates, Does.Not.Contain(Water));
        Assert.That(Json.Serialize(Items), Is.EqualTo(before));

        var capacity = Templates.Items[Water].Properties!.MaxResource;
        Items.Add(NewStashItem(Water, 2, 0) with { Upd = new() { Resource = new() { Value = capacity, UnitsConsumed = 0 } } });
        Service.RestoreProfile(Session);
        Assert.That(UnlockLedger.Read(Profile).Templates, Does.Contain(Water));
        Assert.That(fence.Upd!.Resource!.Value, Is.EqualTo(capacity));
        Assert.That(fence.Upd.Resource.UnitsConsumed, Is.Zero);
        Assert.That(other.Upd!.FoodDrink!.HpPercent, Is.EqualTo(capacity));
        Assert.That((await Send(Callbacks())).ProfileChanges[Session].Items!.ChangedItems, Is.Empty);
    }

    private TestRouter ReportChange(Item item) => new(new ItemRouteAction<BaseInteractionRequestData>(
        "ReportChange", (_, _, _, id, output, _) =>
        {
            output.ProfileChanges[id].Items!.ChangedItems!.Add(Cloner.Clone(item)!);
            return ValueTask.FromResult(output);
        }));

    [TestCase(1, 0, 0)]
    [TestCase(null, 1, 0)] // Only the reduced maximum is recorded.
    [TestCase(0, 0, 3)]
    [TestCase(5, 2, 3)]
    public async Task VisorWearTriggersExactlyOneRepair(int? durabilityLoss, int maxLoss, int hits)
    {
        var visor = NewStashItem(ItemTpl.FACESHIELDS_ALTYN_HELMET_FACE_SHIELD, 0, 0);
        var max = Templates.Items[visor.Template].Properties!.MaxDurability;
        visor.Upd = new()
        {
            FaceShield = new() { Hits = hits },
            Togglable = new() { On = false },
            Repairable = new() { Durability = max - durabilityLoss, MaxDurability = max - maxLoss }
        };
        Items.Add(visor);
        var stock = Callbacks(ReportChange(visor));
        var update = (await Send(stock, new { Action = "ReportChange" })).ProfileChanges[Session].Items!.ChangedItems!.Single();
        Assert.That(update.Id, Is.EqualTo(visor.Id));
        Assert.That(update.Upd!.FaceShield!.Hits, Is.Zero);
        Assert.That(update.Upd.Repairable, Is.EqualTo(new UpdRepairable { Durability = max, MaxDurability = max }));
        Assert.That(update.Upd.Togglable!.On, Is.False);
        Assert.That((await Send(stock)).ProfileChanges[Session].Items!.ChangedItems, Is.Empty);
    }

    [Test]
    public async Task KnifeChargesRefillOnceWithoutAddingDurability()
    {
        var knife = NewItem(ItemTpl.ONEHANDEDSHORTMELEE_CULTIST_KNIFE, Inventory.Equipment!.Value, "Scabbard") with
            { Upd = new() { SideEffect = new() { Value = 0 } } };
        Items.Add(knife);
        var stock = Callbacks(ReportChange(knife));
        var update = (await Send(stock, new { Action = "ReportChange" })).ProfileChanges[Session].Items!.ChangedItems!.Single();
        Assert.That(update.Id, Is.EqualTo(knife.Id));
        Assert.That(update.Upd!.SideEffect!.Value, Is.EqualTo(Templates.Items[knife.Template].Properties!.MaxResource));
        Assert.That(update.Upd.Repairable, Is.Null);
        Assert.That((await Send(stock)).ProfileChanges[Session].Items!.ChangedItems, Is.Empty);
    }

    [Test]
    public void RefillOneNestedKitInALargeInventory()
    {
        Award(Salewa);
        for (int i = 0; i < 2000; i++) Items.Add(NewStashItem(Optic, i % 10, i / 10));
        var bag = NewStashItem(ItemTpl.BACKPACK_DUFFLE_BAG, 0, 201);
        var kit = NewItem(Salewa, bag.Id, "main") with { Upd = new() { MedKit = new() { HpResource = 1 } } };
        Items.AddRange([bag, kit]);
        var changes = Outputs.GetOutput(Session).ProfileChanges[Session].Items!;

        void Refill()
        {
            kit.Upd!.MedKit!.HpResource = 1;
            changes.ChangedItems!.Clear();
            Service.RestoreBatch(Session, changes, [kit.Id]);
        }

        Refill();
        var start = System.Diagnostics.Stopwatch.GetTimestamp();
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) Refill();
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        var elapsed = System.Diagnostics.Stopwatch.GetElapsedTime(start);
        TestContext.Progress.WriteLine($"100 single-kit restorations allocated {allocated:N0} bytes in {elapsed.TotalMilliseconds:F2} ms.");
        Assert.That(allocated, Is.LessThan(100 * 4096), "One refill should not build a stash-wide index.");
        Assert.That(changes.ChangedItems!.Single().Id, Is.EqualTo(kit.Id));
        Assert.That(kit.Upd!.MedKit!.HpResource, Is.EqualTo(Templates.Items[Salewa].Properties!.MaxHpResource));
    }

    [Test]
    public void SingleItemRestorationRequiresAnOwnedParentChain()
    {
        Award(Salewa);
        var bag = NewStashItem(ItemTpl.BACKPACK_DUFFLE_BAG, 0, 0);
        var kit = NewItem(Salewa, bag.Id, "main") with { Upd = new() { MedKit = new() { HpResource = 10 } } };
        var box = NewStashItem(ItemTpl.AMMOBOX_545X39_BT_120RND, 5, 0);
        Items.AddRange([bag, kit, box]);
        var changes = Outputs.GetOutput(Session).ProfileChanges[Session].Items!;
        foreach (var owner in new[] { new MongoId().ToString(), "missing", kit.Id.ToString(), box.Id.ToString() })
        {
            bag.ParentId = owner;
            Service.RestoreBatch(Session, changes, [kit.Id]);
            Assert.That(changes.ChangedItems, Is.Empty);
            Assert.That(kit.Upd!.MedKit!.HpResource, Is.EqualTo(10));
        }
        bag.ParentId = Inventory.SortingTable!.Value.ToString();
        Service.RestoreBatch(Session, changes, [kit.Id]);
        Assert.That(changes.ChangedItems!.Single().Id, Is.EqualTo(kit.Id));
        Assert.That(kit.Upd!.MedKit!.HpResource, Is.EqualTo(Templates.Items[Salewa].Properties!.MaxHpResource));
    }

    [Test]
    public void SinglePanelUsesItsImmediateCarrierInsideABag()
    {
        const string armor = "5648a7494bdc2d9d488b4583";
        Award(armor);
        var bag = NewStashItem(ItemTpl.BACKPACK_DUFFLE_BAG, 0, 0);
        var carrier = Gear.Create(armor);
        carrier[0].ParentId = bag.Id;
        var panel = carrier[1];
        panel.Upd!.Repairable!.Durability = 1;
        Items.AddRange([bag, .. carrier]);
        var changes = Outputs.GetOutput(Session).ProfileChanges[Session].Items!;
        Service.RestoreBatch(Session, changes, [panel.Id]);
        Assert.That(changes.ChangedItems!.Single().Id, Is.EqualTo(panel.Id));
        Assert.That(panel.Upd.Repairable.Durability, Is.EqualTo(Templates.Items[panel.Template].Properties!.MaxDurability));
    }

    [Test]
    public void UnrepairableItemsDoNotRebuildTheInventoryIndex()
    {
        for (int i = 0; i < 300; i++) Items.Add(NewStashItem(Optic, i % 10, i / 10));
        Service.Observe(Session);
        Measure("Full inventory");

        var panel = Gear.Create("5648a7494bdc2d9d488b4583")[1]; // PACA integral panel
        panel.ParentId = Inventory.Stash!.Value;
        panel.SlotId = "hideout";
        panel.Upd!.Repairable!.Durability = 1;
        Items.Add(panel);
        Measure("Loose panel");
        Assert.That(panel.Upd.Repairable.Durability, Is.EqualTo(1));
        Items.Remove(panel);

        // The cloned receiver still requires vital parts, but has no preset or trader build.
        var receiver = new MongoId();
        Templates.Items[receiver] = Templates.Items[Rifle] with { Id = receiver };
        try
        {
            var gun = NewStashItem(receiver, 0, 0) with
                { Upd = new() { Repairable = new() { Durability = 1, MaxDurability = 50 } } };
            Items.Add(gun);
            Service.Observe(Session);
            Assert.That(UnlockLedger.Read(Profile).Templates, Does.Contain(receiver.ToString()));
            Assert.That(Gear.CanIssue(receiver), Is.False);
            Measure("Unissuable receiver");
            Assert.That(gun.Upd!.Repairable!.Durability, Is.EqualTo(1));
        }
        finally { Templates.Items.Remove(receiver); }

        void Measure(string scenario)
        {
            Service.RestoreProfile(Session);
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++) Service.RestoreProfile(Session);
            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            TestContext.Progress.WriteLine($"{scenario} allocated {allocated:N0} bytes in 100 restoration checks.");
            Assert.That(allocated, Is.LessThan(100 * 1024), scenario);
        }
    }

    [Test]
    public void SlottedPanelRequiresAnUnlockedParentAndMatchingRecipe()
    {
        const string armor = "5648a7494bdc2d9d488b4583"; // PACA
        var carrier = Gear.Create(armor);
        carrier[0].ParentId = Inventory.Equipment!.Value;
        var panel = carrier[1];
        panel.Upd!.Repairable!.Durability = 1;
        Items.AddRange(carrier);

        Assert.That(Gear.RestoreUnlocked(Inventory, [Optic]), Is.Null);
        panel.SlotId = "unrelated_slot";
        Assert.That(Gear.RestoreUnlocked(Inventory, [armor]), Is.Null);
        Assert.That(panel.Upd.Repairable.Durability, Is.EqualTo(1));
    }

    [Test]
    public void ArmorUnlockCoversOnlyItsFittedIntegralPanels()
    {
        const string armor = "545cdb794bdc2d3a198b456a";
        var carrier = Gear.Create(armor);
        carrier[0].ParentId = Inventory.Equipment!.Value;
        var panels = carrier.Skip(1).ToArray();
        Assert.That(panels, Is.Not.Empty);
        var loose = NewStashItem(panels[0].Template, 0, 0);
        var front = Templates.Items[armor].Properties!.Slots!.Single(s => s.Name == "Front_plate");
        var plate = NewItem(front.Properties!.Filters!.Single().Plate!.Value, carrier[0].Id, front.Name);
        foreach (var item in panels.Append(loose).Append(plate))
            item.Upd = new() { Repairable = new() { Durability = 0, MaxDurability = 1 } };
        Items.AddRange([.. carrier, loose, plate]);

        Assert.That(Gear.MayRestore(Items, [armor]), Is.True);
        Gear.RestoreUnlocked(Inventory, [armor]);
        foreach (var panel in panels)
        {
            var hp = Templates.Items[panel.Template].Properties!.MaxDurability;
            Assert.That(panel.Upd!.Repairable, Is.EqualTo(new UpdRepairable { Durability = hp, MaxDurability = hp }));
        }
        Assert.That(loose.Upd!.Repairable!.Durability, Is.Zero);
        Assert.That(plate.Upd!.Repairable!.Durability, Is.Zero);
        Assert.That(Gear.MayRestore(Items, [armor]), Is.False);
        Gear.RestoreUnlocked(Inventory, [plate.Template.ToString()]);
        Assert.That(plate.Upd.Repairable.Durability, Is.EqualTo(Templates.Items[plate.Template].Properties!.MaxDurability));
    }

    private InventoryItemEventRouter InventoryActions()
    {
        var controller = new InventoryController(TestLog.For<InventoryController>(), Templates, TradersDb, Http,
            null!, Placement, null!, Profiles, null!, ItemHelper, null!, null!, null!, Localizer, null!, Outputs, null!, Cloner);
        return new InventoryItemEventRouter(new(controller, null!), null!);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task ScavRifleRepairsOnlyOnTransferToPmc(bool alreadyUnlocked)
    {
        if (alreadyUnlocked) Award(Rifle);
        var equipment = new MongoId();
        var gun = NewItem(Rifle, equipment, "FirstPrimaryWeapon") with
            { Upd = new() { Repairable = new() { Durability = 20, MaxDurability = 60 }, SpawnedInSession = true } };
        var other = NewItem(Rifle, equipment, "SecondPrimaryWeapon") with
            { Upd = new() { Repairable = new() { Durability = 17, MaxDurability = 35 } } };
        var scav = Profile.CharacterData!.ScavData = new() { Id = new MongoId(),
            Inventory = new() { Equipment = equipment, Items = [gun, other] } };
        await Service.ReadCatalogue(Session, null, default);
        Assert.That(UnlockLedger.Read(Profile).Templates.Contains(Rifle), Is.EqualTo(alreadyUnlocked));
        Assert.That(gun.Upd!.Repairable!.Durability, Is.EqualTo(20));
        Assert.That(gun.Upd.Repairable.MaxDurability, Is.EqualTo(60));

        var stock = Callbacks(InventoryActions());
        var result = await Send(stock, new
        {
            Action = "Move", item = gun.Id.ToString(), fromOwner = new { id = scav.Id.ToString(), type = "Profile" },
            to = new { id = Inventory.Stash!.Value.ToString(), container = "hideout", location = new { x = 0, y = 0, r = 0 } }
        });

        Assert.That(result.Warnings, Is.Empty);
        var delta = result.ProfileChanges[Session].Items!;
        Assert.That(delta.NewItems, Is.Empty);
        var update = delta.ChangedItems!.Single();
        Assert.That(update.Id, Is.EqualTo(gun.Id));
        Assert.That(update.ParentId, Is.EqualTo(Inventory.Stash.Value.ToString()));
        Assert.That(update.Upd!.SpawnedInSession, Is.True);
        var max = Templates.Items[Rifle].Properties!.MaxDurability;
        Assert.That(update.Upd.Repairable, Is.EqualTo(new UpdRepairable { Durability = max, MaxDurability = max }));
        Assert.That(Items.Single(i => i.Id == gun.Id).Upd!.Repairable, Is.EqualTo(update.Upd.Repairable));
        Assert.That(UnlockLedger.Read(Profile).Templates, Does.Contain(Rifle));
        Assert.That(scav.Inventory.Items!.Single().Upd!.Repairable!.Durability, Is.EqualTo(17));
    }

    [Test]
    public async Task MailTransferTracksTheMovedTreeEvenWhenInventoryOrderChanges()
    {
        Award(Salewa);
        var bag = NewStashItem(ItemTpl.BACKPACK_DUFFLE_BAG, 0, 0);
        var inside = NewItem(Salewa, bag.Id, "main") with { Upd = new() { MedKit = new() { HpResource = 10 } } };
        var unrelated = NewStashItem(Salewa, 6, 0) with { Upd = new() { MedKit = new() { HpResource = 12 } } };
        var mail = new TestRouter(new ItemRouteAction<InventoryMoveRequestData>("Move", (_, _, _, _, output, _) =>
        {
            // A second mod inserts the delivery at the front and grants a separate kit at the end.
            Items.InsertRange(0, [inside, bag]);
            Items.Add(unrelated);
            return ValueTask.FromResult(output);
        }));
        var result = await Send(Callbacks(mail), new
        {
            Action = "Move", item = bag.Id.ToString(), fromOwner = new { id = new MongoId().ToString(), type = "Mail" }
        });
        Assert.That(result.ProfileChanges[Session].Items!.ChangedItems!.Single().Id, Is.EqualTo(inside.Id));
        Assert.That(inside.Upd!.MedKit!.HpResource, Is.EqualTo(Templates.Items[Salewa].Properties!.MaxHpResource));
        Assert.That(unrelated.Upd!.MedKit!.HpResource, Is.EqualTo(12));
    }

    [Test]
    public async Task ScavTransferIncludesContentsButNotItemsPackedLaterInTheBatch()
    {
        Award(Salewa);
        Inventory.FastPanel = [];
        var equipment = new MongoId();
        var bag = NewItem(ItemTpl.BACKPACK_DUFFLE_BAG, equipment, "Backpack");
        var inside = NewItem(Salewa, bag.Id, "main") with { Upd = new() { MedKit = new() { HpResource = 10 } } };
        var scav = Profile.CharacterData!.ScavData = new() { Id = new MongoId(),
            Inventory = new() { Equipment = equipment, Items = [bag, inside] } };
        var existing = NewStashItem(Salewa, 6, 0) with { Upd = new() { MedKit = new() { HpResource = 12 } } };
        Items.Add(existing);

        var result = await Send(Callbacks(InventoryActions()), new
        {
            Action = "Move", item = bag.Id.ToString(), fromOwner = new { id = scav.Id.ToString(), type = "Profile" },
            to = new { id = Inventory.Stash!.Value.ToString(), container = "hideout", location = new { x = 0, y = 0, r = 0 } }
        }, new
        {
            Action = "Move", item = existing.Id.ToString(),
            to = new { id = bag.Id.ToString(), container = "main", location = new { x = 2, y = 0, r = 0 } }
        });
        Assert.That(result.Warnings, Is.Empty);
        Assert.That(result.ProfileChanges[Session].Items!.ChangedItems!.Single().Id, Is.EqualTo(inside.Id));
        Assert.That(inside.Upd!.MedKit!.HpResource, Is.EqualTo(Templates.Items[Salewa].Properties!.MaxHpResource));
        Assert.That(existing.ParentId, Is.EqualTo(bag.Id.ToString()));
        Assert.That(existing.Upd!.MedKit!.HpResource, Is.EqualTo(12));
    }

    private HealthItemEventRouter HealthActions()
    {
        var health = new HealthController(TestLog.For<HealthController>(), Outputs, ItemHelper, null!, Placement,
            Profiles, Localizer, Http, Globals, Cloner);
        return new HealthItemEventRouter(new(health, null!, null!));
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task PartialDrinkIsRefilledInTheEatResponseWhenEnabled(bool enabled)
    {
        if (!enabled)
        {
            var path = $"{Session}.json";
            File.WriteAllText(path, """{"restoreUnlockedItems":false}""");
            Settings.Apply(path);
        }
        Award(Water);
        var water = NewStashItem(Water, 0, 0);
        Items.Add(water);
        Pmc.Health!.Hydration = new() { Current = 100, Maximum = 100 };
        Pmc.Health.Energy = new() { Current = 100, Maximum = 100 };
        var result = await Send(Callbacks(HealthActions()), new { Action = "Eat", item = water.Id.ToString(), count = 5 });
        Assert.That(result.Warnings, Is.Empty);
        if (!enabled)
        {
            Assert.That(result.ProfileChanges[Session].Items!.ChangedItems, Is.Empty);
            Assert.That(water.Upd!.FoodDrink!.HpPercent, Is.EqualTo(Templates.Items[Water].Properties!.MaxResource - 5));
            return;
        }
        var update = result.ProfileChanges[Session].Items!.ChangedItems!.Single();
        Assert.That(update.Id, Is.EqualTo(water.Id));
        Assert.That(update.Upd!.FoodDrink!.HpPercent, Is.EqualTo(Templates.Items[Water].Properties!.MaxResource));
        Assert.That(water.Upd!.FoodDrink, Is.EqualTo(update.Upd.FoodDrink));
    }

    [Test]
    public async Task PartialHealingRefillsOnlySurvivingUnlockedKits()
    {
        Award(Salewa);
        var kit = NewStashItem(Salewa, 0, 0);
        var spent = NewStashItem(Salewa, 2, 0) with { Upd = new() { MedKit = new() { HpResource = 2 } } };
        var untouched = NewStashItem(Salewa, 4, 0) with { Upd = new() { MedKit = new() { HpResource = 9 } } };
        Items.AddRange([kit, spent, untouched]);
        Pmc.Health!.BodyParts = new() { ["Chest"] = new() { Health = new() { Current = 30, Maximum = 80 } } };
        var stock = Callbacks(HealthActions());
        object Heal(Item item, int count) => new { Action = "Heal", item = item.Id.ToString(), part = "Chest", count };
        var result = await Send(stock, Heal(kit, 5), Heal(kit, 3), Heal(spent, 2));
        Assert.That(result.Warnings, Is.Empty);
        Assert.That(Pmc.Health.BodyParts["Chest"].Health!.Current, Is.EqualTo(40));
        var delta = result.ProfileChanges[Session].Items!;
        var refill = delta.ChangedItems!.Single();
        Assert.That(refill.Id, Is.EqualTo(kit.Id));
        Assert.That(refill.Upd!.MedKit!.HpResource, Is.EqualTo(Templates.Items[Salewa].Properties!.MaxHpResource));
        Assert.That(kit.Upd!.MedKit, Is.EqualTo(refill.Upd.MedKit));
        Assert.That(Items, Does.Not.Contain(spent));
        Assert.That(untouched.Upd!.MedKit!.HpResource, Is.EqualTo(9));
        kit.Upd!.MedKit!.HpResource = 13;
        Assert.That((await Send(stock)).ProfileChanges[Session].Items!.ChangedItems, Is.Empty);
        Assert.That(kit.Upd.MedKit.HpResource, Is.EqualTo(13));
    }

    [Test]
    public async Task DebugUnlockSavesUnlocksImmediatelyWithoutRefillingExistingKits()
    {
        var kit = NewStashItem(Salewa, 0, 0) with { Upd = new() { MedKit = new() { HpResource = 27 } } };
        Items.Add(kit);
        var result = await Send(Callbacks(new SpawnRouter(Service)), new { Action = GearProtocol.UnlockAll });
        Assert.That(result.ProfileChanges[Session].Items!.ChangedItems, Is.Empty);
        Assert.That(kit.Upd!.MedKit!.HpResource, Is.EqualTo(27));
        var path = $"user/profiles/{Session}.json";
        Assert.That(UnlockLedger.Read(Json.DeserializeFromFile<SptProfile>(path)!).Templates, Does.Contain(Salewa));
        await Saves.SaveProfileAsync(Session);
        var saved = Json.DeserializeFromFile<SptProfile>(path)!;
        var stored = saved.CharacterData!.PmcData!.Inventory!.Items!.Single(i => i.Id == kit.Id);
        Assert.That(stored.Upd!.MedKit!.HpResource, Is.EqualTo(27));
    }

    [Test]
    public async Task PartialUseFollowedByRemovalDoesNotReportAChangeForTheDeletedKit()
    {
        Award(Salewa);
        Pmc.Health!.BodyParts = new() { ["Chest"] = new() { Health = new() { Current = 30, Maximum = 80 } } };
        var kit = NewStashItem(Salewa, 0, 0) with { Upd = new() { MedKit = new() { HpResource = 27 } } };
        Items.Add(kit);
        var remove = new TestRouter(new ItemRouteAction<BaseInteractionRequestData>("RemoveKit", (_, pmc, _, id, output, _) =>
        {
            Placement.RemoveItem(pmc, kit.Id, id, output);
            return ValueTask.FromResult(output);
        }));
        var result = await Send(Callbacks(HealthActions(), remove),
            new { Action = "Heal", item = kit.Id.ToString(), part = "Chest", count = 5 }, new { Action = "RemoveKit" });
        var delta = result.ProfileChanges[Session].Items!;
        Assert.That(delta.DeletedItems.Single().Id, Is.EqualTo(kit.Id));
        Assert.That(delta.ChangedItems, Is.Empty);
        Assert.That(kit.Upd!.MedKit!.HpResource, Is.EqualTo(22));
    }

    [Test]
    public async Task DeliveryRestoresOnlyReportedCopiesWithoutDuplicateUpdates()
    {
        Award(Salewa);
        var kit = NewStashItem(Salewa, 0, 0) with { Upd = new() { MedKit = new() { HpResource = 10 } } };
        var untouched = NewStashItem(Salewa, 9, 0) with { Upd = new() { MedKit = new() { HpResource = 20 } } };
        Items.AddRange([kit, untouched]);
        var gun = NewStashItem(Rifle, 2, 0) with { Upd = new() { Repairable = new() { Durability = 5, MaxDurability = 40 } } };
        var full = NewStashItem(Salewa, 8, 0);
        var delivery = new TestRouter(new ItemRouteAction<BaseInteractionRequestData>("Deliver", (_, _, _, _, output, _) =>
        {
            Items.AddRange([gun, full]);
            var delta = output.ProfileChanges[Session].Items!;
            delta.NewItems!.AddRange([Cloner.Clone(gun)!, full]);
            delta.ChangedItems!.AddRange([Cloner.Clone(gun)!, Cloner.Clone(kit)!, Cloner.Clone(kit)!]);
            return ValueTask.FromResult(output);
        }));
        var result = await Send(Callbacks(delivery), new { Action = "Deliver" });
        var items = result.ProfileChanges[Session].Items!;
        Assert.That(untouched.Upd!.MedKit!.HpResource, Is.EqualTo(20));
        Assert.That(items.NewItems, Has.Count.EqualTo(2));
        Assert.That(items.NewItems!.Single(i => i.Id == gun.Id).Upd!.Repairable!.Durability,
            Is.EqualTo(Templates.Items[Rifle].Properties!.MaxDurability));
        Assert.That(items.ChangedItems!.Single().Upd!.MedKit!.HpResource,
            Is.EqualTo(Templates.Items[Salewa].Properties!.MaxHpResource));
    }
}
