using System.Text.Json;
using Liquidwarp.Catalogue.Server;
using NUnit.Framework;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;

namespace Liquidwarp.Catalogue.Tests;

public sealed class CategoryTests : ServerFixture
{
    private static readonly string Box = ItemTpl.AMMOBOX_545X39_BT_120RND;
    private static readonly string Grenade = ItemTpl.GRENADE_F1_HAND;
    private static readonly string Kit = ItemTpl.MEDKIT_SALEWA_FIRST_AID_KIT;
    private static readonly string Water = ItemTpl.DRINK_BOTTLE_OF_WATER_06L;
    private static readonly string Rig = ItemTpl.CHESTRIG_SCAV_VEST;

    private async Task Configure(string json)
    {
        var path = $"{Session}.json";
        File.WriteAllText(path, json);
        Settings.Apply(path);
        await LoadGear();
    }

    [Test]
    public async Task ShippedLegacyAndPartialSettingsDefaultToEnabled()
    {
        await Settings.OnLoadAsync();
        Assert.That(Settings.Categories, Is.EqualTo(new CategorySettings()));
        Assert.That(Settings.UnlockThresholds, Is.EqualTo(new UnlockThresholds { AmmoStacks = 5, ConsumableStacks = 5 }));
        await Configure("""{"restoreUnlockedItems":false}""");
        Assert.That(Settings.Categories, Is.EqualTo(new CategorySettings()));
        Assert.That(Settings.UnlockThresholds, Is.EqualTo(new UnlockThresholds { AmmoStacks = 5, ConsumableStacks = 5 }));
        await Configure("""{"categories":{"ammunition":false}}""");
        Assert.That(Settings.Categories, Is.EqualTo(new CategorySettings { Ammunition = false }));
    }

    [Test]
    public async Task CustomThresholdsApplyIndependentlyAndReachTheClient()
    {
        await Configure("""{"unlockThresholds":{"ammoStacks":2,"consumableStacks":4}}""");
        var limit = Gear.StackLimit(Ammo);
        Items.AddRange([
            NewStashItem(Ammo, 0, 0) with { Upd = new() { StackObjectsCount = limit } },
            NewStashItem(Ammo, 1, 0) with { Upd = new() { StackObjectsCount = limit - 1 } },
            NewStashItem(Kit, 2, 0), NewStashItem(Kit, 3, 0), NewStashItem(Kit, 4, 0),
            NewStashItem(Water, 5, 0), NewStashItem(Grenade, 6, 0)
        ]);
        var before = await Service.ReadCatalogue(Session, null, default);
        Assert.That(before.Templates, Is.Empty);
        Items.AddRange([NewStashItem(Ammo, 7, 0), NewStashItem(Kit, 8, 0), NewStashItem(Grenade, 9, 0)]);
        var router = new CatalogueRouter(Json, Http, Service);
        var response = await router.HandleStaticAsync(GearProtocol.Catalogue, null, Session, "");
        using var reply = JsonDocument.Parse((string)response);
        var catalogue = reply.RootElement.GetProperty("data").Deserialize<CatalogueResponse>()!;
        Assert.That(catalogue.UnlockThresholds, Is.EqualTo(new UnlockThresholds { AmmoStacks = 2, ConsumableStacks = 4 }));
        Assert.That(catalogue.Templates, Does.Contain(Ammo).And.Contain(Grenade).And.Contain(Kit).And.Not.Contain(Water));

        await Configure("""{"unlockThresholds":{"consumableStacks":1}}""");
        var changed = await Service.ReadCatalogue(Session, null, default);
        Assert.That(changed.UnlockThresholds, Is.EqualTo(new UnlockThresholds { AmmoStacks = 5, ConsumableStacks = 1 }));
        Assert.That(changed.Templates, Does.Contain(Water).And.Contain(Ammo));
    }

    [Test]
    public async Task CatalogueFiltersEarnedItemsWithoutChangingTheLedger(
        [Values] bool gear, [Values] bool ammunition, [Values] bool consumables)
    {
        Award(Rifle, Optic, Magazine, Rig, Ammo, Grenade, Kit, Water);
        Pmc.Encyclopedia = new() { [Rifle] = true, [Ammo] = true, [Water] = true };
        var previous = UnlockLedger.Read(Profile);
        await Configure(JsonSerializer.Serialize(new { categories = new { gear, ammunition, consumables } }));
        var router = new CatalogueRouter(Json, Http, Service);
        var response = await router.HandleStaticAsync(GearProtocol.Catalogue, null, Session, "");
        using var reply = JsonDocument.Parse((string)response);
        var catalogue = reply.RootElement.GetProperty("data").Deserialize<CatalogueResponse>()!;
        Assert.That(catalogue.Categories, Is.EqualTo(new CategorySettings
            { Gear = gear, Ammunition = ammunition, Consumables = consumables }));
        Assert.That(catalogue.WeaponBuilds.ContainsKey(Rifle), Is.EqualTo(gear));
        Assert.That(catalogue.Examined.Contains(Rifle), Is.EqualTo(gear));
        Assert.That(catalogue.Examined.Contains(Ammo), Is.EqualTo(ammunition));
        Assert.That(catalogue.Examined.Contains(Water), Is.EqualTo(consumables));
        Assert.That(Pmc.Encyclopedia, Has.Count.EqualTo(3));
        Assert.That(UnlockLedger.Read(Profile), Is.SameAs(previous));

        (string Id, bool Enabled)[] examples =
        [
            (Rifle, gear), (Optic, gear), (Magazine, gear), (Rig, gear),
            (Ammo, ammunition), (Box, ammunition), (Grenade, ammunition),
            (Kit, consumables), (Water, consumables)
        ];
        foreach (var (id, enabled) in examples)
        {
            Assert.That(catalogue.Templates.Contains(id), Is.EqualTo(enabled), id);
            if (enabled) continue;
            Assert.That((await Issue(1, (id, 1))).Warnings, Is.Not.Empty, id);
        }
        Assert.That(Items, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task CategoryChangeWithTheSameRevisionRejectsMixedGrants()
    {
        Award(Magazine, Ammo);
        var before = await Service.ReadCatalogue(Session, null, default);
        await Configure("""{"categories":{"ammunition":false}}""");
        var cached = await Service.ReadCatalogue(Session, before.Revision, default);
        Assert.That(cached.Revision, Is.EqualTo(before.Revision));
        Assert.That(cached.Categories.Ammunition, Is.False);
        Assert.That(cached.Templates, Is.Empty);
        var refreshed = await Service.ReadCatalogue(Session, null, default);
        Assert.That(refreshed.Templates, Is.EqualTo(new[] { Magazine }));
        Assert.That((await Issue(1, (Magazine, 1), (Ammo, 1))).Warnings, Is.Not.Empty);
        Assert.That(Items, Has.Count.EqualTo(1));
        Assert.That((await Issue(1, (Magazine, 1))).Warnings, Is.Empty);
    }

    [Test]
    public async Task ResetClearsDisabledGearAndRediscoversEnabledContents()
    {
        Award(Rifle, Water);
        await Configure("""{"categories":{"gear":false}}""");
        var rig = NewStashItem(Rig, 0, 0);
        Items.AddRange([rig, NewItem(Kit, rig.Id, "1"), NewItem(Grenade, rig.Id, "2")]);
        AddFullStacks(Kit, Settings.UnlockThresholds.ConsumableStacks - 1);
        AddFullStacks(Grenade, Settings.UnlockThresholds.AmmoStacks - 1, row: 5);
        var first = await Service.ReadCatalogue(Session, null, default);
        Assert.That(first.Templates, Is.EquivalentTo(new[] { Water, Kit, Grenade }));
        Assert.That(UnlockLedger.Read(Profile).Templates, Does.Not.Contain(Rig));
        var stock = Callbacks(new SpawnRouter(Service));
        Assert.That((await Send(stock, new { Action = GearProtocol.UnlockAll })).Warnings, Is.Empty);
        Assert.That(UnlockLedger.Read(Profile).Templates, Does.Contain(Rifle).And.Not.Contain(Rig).And.Contain(Ammo));
        Assert.That((await Send(stock, new { Action = GearProtocol.ResetCatalogue })).Warnings, Is.Empty);
        var saved = UnlockLedger.Read(Profile).Templates;
        Assert.That(saved, Is.EquivalentTo(new[] { Kit, Grenade }));
        await Configure("{}");
        var restored = await Service.ReadCatalogue(Session, null, default);
        Assert.That(restored.Templates, Is.EquivalentTo(new[] { Rig, Kit, Grenade }));
    }

    [Test]
    public async Task ResetWithEveryCategoryDisabledClearsAllSavedUnlocks()
    {
        Award(Rifle, Ammo, Grenade, Kit, Water);
        var revision = UnlockLedger.Read(Profile).Revision;
        await Configure("""{"categories":{"gear":false,"ammunition":false,"consumables":false}}""");
        var result = await Send(Callbacks(new SpawnRouter(Service)), new { Action = GearProtocol.ResetCatalogue });
        Assert.That(result.Warnings, Is.Empty);
        var saved = UnlockLedger.Read(Profile);
        Assert.That(saved.Templates, Is.Empty);
        Assert.That(saved.Revision, Is.EqualTo(revision + 1));
        await Configure("{}");
        Assert.That((await Service.ReadCatalogue(Session, null, default)).Templates, Is.Empty);
    }

    [Test]
    public async Task DisabledArmorDoesNotTriggerAnInventoryWalkDuringRestoration()
    {
        const string paca = "5648a7494bdc2d9d488b4583";
        Award(paca, Kit);
        var armor = Gear.Create(paca);
        armor[0].ParentId = Inventory.Equipment!.Value;
        var panel = armor[1].Upd!.Repairable!;
        panel.Durability = 1;
        Items.AddRange(armor);
        for (int i = 0; i < 300; i++) Items.Add(NewStashItem(Optic, i % 10, i / 10));
        var earned = UnlockLedger.Read(Profile).Templates;
        Assert.That(Gear.MayRestore(Items, earned), Is.True);

        await Configure("""{"categories":{"gear":false}}""");
        Assert.That(Gear.MayRestore(Items, earned), Is.False);
        Service.RestoreProfile(Session);
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) Service.RestoreProfile(Session);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        TestContext.Progress.WriteLine($"Disabled armor allocated {allocated:N0} bytes in 100 restoration checks.");
        Assert.That(allocated, Is.LessThan(100 * 1024));

        var kit = NewItem(Kit, Inventory.Equipment.Value, "Pockets") with { Upd = new() { MedKit = new() { HpResource = 1 } } };
        Items.Add(kit);
        Assert.That(Gear.MayRestore(Items, earned), Is.True);
        Service.RestoreProfile(Session);
        Assert.That(kit.Upd!.MedKit!.HpResource, Is.EqualTo(Templates.Items[Kit].Properties!.MaxHpResource));
        Assert.That(panel.Durability, Is.EqualTo(1));
        Assert.That(Gear.MayRestore(Items, earned), Is.False);
    }

    [Test]
    public async Task GearOnlyKeepsDisabledSuppliesAndCreatesEmptySpares()
    {
        Award(Magazine, Ammo, Rig, Kit);
        await Configure("""{"categories":{"ammunition":false,"consumables":false}}""");
        var mag = NewStashItem(Magazine, 0, 0);
        var rounds = NewItem(Ammo, mag.Id, "cartridges") with
            { Location = new ItemLocationOrIndex(0), Upd = new() { StackObjectsCount = 17 } };
        var rig = NewStashItem(Rig, 2, 0);
        var kit = NewItem(Kit, rig.Id, "2") with { Upd = new() { MedKit = new() { HpResource = 1 } } };
        Items.AddRange([mag, rounds, rig, kit]);
        Service.RestoreProfile(Session);
        Assert.That(kit.Upd!.MedKit!.HpResource, Is.EqualTo(1));
        var spare = await Issue(new SpawnRequest
            { Sequence = 1, Lines = [new() { TemplateId = Magazine, Quantity = 1, CopyLoadFrom = mag.Id }] });
        Assert.That(spare.Warnings, Is.Empty);
        Assert.That(spare.ProfileChanges[Session].Items!.NewItems!.Single().Template.ToString(), Is.EqualTo(Magazine));
        var result = await Send(Callbacks(new SpawnRouter(Service)), new
            { Action = GearProtocol.Discard, sequence = 1, requestId = Guid.NewGuid().ToString("N") });
        Assert.That(result.Warnings, Is.Empty);
        Assert.That(Items, Does.Contain(rig).And.Contain(kit));
        Assert.That(Items.Any(i => i.Template == Magazine), Is.False);
        var returned = Items.Single(i => i.Template == Ammo);
        Assert.That(returned.ParentId, Is.EqualTo(Inventory.Stash!.Value.ToString()));
        Assert.That(returned.Upd!.StackObjectsCount, Is.EqualTo(17));
    }
}
