using System.Text.Json;
using Liquidwarp.Catalogue.Server;
using NUnit.Framework;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Models.Enums;

namespace Liquidwarp.Catalogue.Tests;

public sealed class SupplyTests : ServerFixture
{
    private static readonly string Box = ItemTpl.AMMOBOX_545X39_BT_120RND;
    private static readonly string Tracer = ItemTpl.AMMO_545X39_T;
    private static readonly string Water = ItemTpl.DRINK_BOTTLE_OF_WATER_06L;
    private static readonly string Salewa = ItemTpl.MEDKIT_SALEWA_FIRST_AID_KIT;
    private static readonly string Grenade = ItemTpl.GRENADE_F1_HAND;

    [Test]
    public async Task OnlyOwnedRoundsCountAndAChamberCanCompleteTheStack()
    {
        var rifle = NewItem(Rifle, Inventory.Equipment!.Value, "FirstPrimaryWeapon");
        var loose = NewStashItem(Ammo, 0, 0) with { Upd = new() { StackObjectsCount = Gear.StackLimit(Ammo) - 1 } };
        var pending = NewItem(Ammo, new MongoId(), "main");
        Items.AddRange([rifle, loose, pending]);
        var before = await Service.ReadCatalogue(Session, null, default);
        Assert.That(before.Templates, Does.Not.Contain(Ammo));

        // A transfer can reuse the same ID, without changing the number of items.
        pending.ParentId = rifle.Id;
        pending.SlotId = Templates.Items[Rifle].Properties!.Chambers!.First().Name;
        var earned = await Service.ReadCatalogue(Session, before.Revision, default);
        Assert.That(earned.Templates, Does.Contain(Ammo).And.Contain(Box));
        Items.RemoveAll(i => i.Template == Ammo);
        Assert.That((await Service.ReadCatalogue(Session, null, default)).Templates, Does.Contain(Ammo).And.Contain(Box));
    }

    [Test]
    public async Task OneRoundStackLimitUnlocksAndIssuesSeparateSingles()
    {
        string shell = ItemTpl.AMMO_40X46_M386;
        Assert.That(Gear.StackLimit(shell), Is.EqualTo(1));
        Items.Add(NewStashItem(shell, 0, 0));
        Service.Observe(Session);
        var response = await Issue(1, (shell, 3));
        Assert.That(response.Warnings, Is.Empty);
        var added = response.ProfileChanges[Session].Items!.NewItems!;
        Assert.That(added.Select(i => i.Upd!.StackObjectsCount), Is.EqualTo(new[] { 1d, 1d, 1d }));
        Assert.That(added.Select(i => i.Id), Is.Unique);
    }

    [Test]
    public async Task InPlaceStackGrowthUnlocksOnceAndResetUsesTheCurrentQuantity()
    {
        var loose = NewStashItem(Ammo, 0, 0) with { Upd = new() { StackObjectsCount = Gear.StackLimit(Ammo) - 1 } };
        Items.Add(loose);
        var before = await Service.ReadCatalogue(Session, null, default);
        loose.Upd!.StackObjectsCount++;
        var earned = await Service.ReadCatalogue(Session, before.Revision, default);
        Assert.That(earned.Revision, Is.EqualTo(before.Revision + 1));
        Assert.That(earned.Templates, Does.Contain(Ammo));
        loose.Upd.StackObjectsCount--;
        Service.Observe(Session);
        Assert.That(UnlockLedger.Read(Profile).Revision, Is.EqualTo(earned.Revision));
        var reset = await Send(Callbacks(new SpawnRouter(Service)), new { Action = GearProtocol.ResetCatalogue });
        Assert.That(reset.Warnings, Is.Empty);
        var current = await Service.ReadCatalogue(Session, earned.Revision, default);
        Assert.That(current.Revision, Is.GreaterThan(earned.Revision));
        Assert.That(current.Templates, Does.Not.Contain(Ammo).And.Not.Contain(Box));
        Assert.That((await Issue(1, (Ammo, 1))).Warnings, Is.Not.Empty);
    }

    private static readonly string[] MultiUseMedicine =
        [ItemTpl.MEDICAL_CMS_SURGICAL_KIT, ItemTpl.DRUGS_IBUPROFEN_PAINKILLERS, ItemTpl.MEDICAL_ARMY_BANDAGE];

    [TestCaseSource(nameof(MultiUseMedicine))]
    public async Task MultiUseMedicineRequiresAllUsesInOneCopy(string template)
    {
        var max = Templates.Items[template].Properties!.MaxHpResource!.Value;
        var partial = NewStashItem(template, 0, 0) with { Upd = new() { MedKit = new() { HpResource = max - 1 } } };
        Items.AddRange([partial, NewStashItem(template, 2, 0) with { Upd = new() { MedKit = new() { HpResource = 1 } } }]);
        Service.Observe(Session);
        Assert.That(UnlockLedger.Read(Profile).Templates, Does.Not.Contain(template));
        partial.Upd!.MedKit!.HpResource = max;
        Service.Observe(Session);
        var issued = await Issue(1, (template, 1));
        Assert.That(issued.Warnings, Is.Empty);
        Assert.That(issued.ProfileChanges[Session].Items!.NewItems!.Single().Upd!.MedKit!.HpResource, Is.EqualTo(max));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task InheritedBoxesAreExaminedForBothCharactersWithoutLedgerEntries(bool restore)
    {
        string damagedBox = ItemTpl.AMMOBOX_545X39_BT_120RND_DAMAGED;
        Assert.That(Gear.ExaminedByDefault(damagedBox), Is.False);
        Pmc.Encyclopedia = [];
        var scav = Profile.CharacterData!.ScavData = new() { Encyclopedia = [] };
        if (restore)
        {
            Award(Ammo);
            Profile.SptData = Json.Deserialize<SptProfile>(Json.Serialize(Profile))!.SptData;
        }
        else
            Items.Add(NewStashItem(Ammo, 0, 0) with { Upd = new() { StackObjectsCount = Gear.StackLimit(Ammo) } });

        var catalogue = await Service.ReadCatalogue(Session, null, default);
        Assert.That(catalogue.Templates, Does.Contain(damagedBox));
        Assert.That(catalogue.Examined, Does.Contain(damagedBox));
        Assert.That(Pmc.Encyclopedia[damagedBox], Is.False);
        Assert.That(scav.Encyclopedia[damagedBox], Is.False);
        Assert.That(UnlockLedger.Read(Profile).Templates, Does.Not.Contain(damagedBox));
        Pmc.Encyclopedia[damagedBox] = true;
        Items.Add(NewStashItem(Grenade, 1, 0));
        Service.Observe(Session);
        Assert.That(Pmc.Encyclopedia[damagedBox], Is.True);
    }

    [Test]
    public void MagazinePresetRequiresEveryShortageToBeUnlocked()
    {
        (string, int, bool)[] missing = [(Ammo, 25, false), (Tracer, 5, false)];
        var unlocked = new HashSet<string> { Ammo };
        Assert.That(GearProtocol.PresetSupplies(missing, unlocked, requireAll: true), Is.Empty);
        Assert.That(GearProtocol.PresetSupplies(missing, unlocked).Single().Quantity, Is.EqualTo(25));
        unlocked.Add(Tracer);
        var batch = GearProtocol.PresetSupplies(missing, unlocked, requireAll: true);
        Assert.That(batch.Select(l => (l.TemplateId, l.Quantity)), Is.EquivalentTo(new[] { (Ammo, 25), (Tracer, 5) }));
    }

    [Test]
    public async Task UnpackedStackThresholdUsesOneSnapshotAndBoxesFollowTheRound()
    {
        var limit = Gear.StackLimit(Ammo);
        var box = NewStashItem(Box, 0, 0);
        var sealedRounds = NewItem(Ammo, box.Id, "cartridges") with { Upd = new() { StackObjectsCount = limit } };
        var loose = NewStashItem(Ammo, 2, 0) with { Upd = new() { StackObjectsCount = limit - 1 } };
        var mag = NewStashItem(Magazine, 3, 0);
        Items.AddRange([box, sealedRounds, loose, mag, NewStashItem(Tracer, 4, 0)]);
        for (int i = 0; i < 3; i++) Service.Observe(Session);
        var before = await Service.ReadCatalogue(Session, null, default);
        Assert.That(before.Templates, Does.Not.Contain(Ammo).And.Not.Contain(Box));
        Assert.That((await Issue(1, (Box, 1))).Warnings, Is.Not.Empty);
        var loaded = NewItem(Ammo, mag.Id, "cartridges");
        Items.Add(loaded);
        var after = await Service.ReadCatalogue(Session, before.Revision, default);
        Assert.That(after.Templates, Does.Contain(Ammo).And.Contain(Box).And.Not.Contain(Tracer));
        Assert.That(UnlockLedger.Read(Profile).Templates, Does.Not.Contain(Box));
        Items.RemoveAll(i => i.Template == Ammo);
        Assert.That((await Issue(1, (Box, 1))).Warnings, Is.Empty);
        var issued = UnlockLedger.Read(Profile).Receipt.RootIds.Single();
        Assert.That(Items.Where(i => i.ParentId == issued).Sum(i => i.Upd!.StackObjectsCount), Is.EqualTo(120));
        await Send(Callbacks(new SpawnRouter(Service)), new { Action = GearProtocol.ResetCatalogue });
        Assert.That((await Service.ReadCatalogue(Session, null, default)).Templates, Does.Not.Contain(Ammo).And.Not.Contain(Box));
        var unpacked = Items.First(i => i.ParentId == issued && i.Upd!.StackObjectsCount == limit);
        unpacked.ParentId = Inventory.Stash!.Value;
        unpacked.SlotId = "hideout";
        Assert.That((await Service.ReadCatalogue(Session, null, default)).Templates, Does.Contain(Ammo).And.Contain(Box));
    }

    [Test]
    public async Task UnlockingAndSpawningFullSuppliesLeavesPartialCopiesUntouched()
    {
        var med = NewStashItem(Salewa, 0, 0) with { Upd = new() { MedKit = new() { HpResource = 399 } } };
        var drink = NewStashItem(Water, 2, 0) with { Upd = new() { FoodDrink = new() { HpPercent = 59 } } };
        Items.AddRange([med, drink, NewStashItem(Grenade, 3, 0)]);
        var before = await Service.ReadCatalogue(Session, null, default);
        Assert.That(before.Templates, Does.Contain(Grenade).And.Not.Contain(Salewa).And.Not.Contain(Water));

        Items.AddRange([NewStashItem(Salewa, 5, 0), NewStashItem(Water, 6, 0) with
            { Upd = new() { FoodDrink = new() { HpPercent = 60 } } }]);
        Service.Observe(Session);
        var result = await Issue(1, (Water, 1), (Salewa, 1), (Grenade, 1));
        Assert.That(result.Warnings, Is.Empty);
        var added = result.ProfileChanges[Session].Items!.NewItems!;
        Assert.That(added.Single(i => i.Template == Water).Upd!.FoodDrink!.HpPercent, Is.EqualTo(60));
        Assert.That(added.Single(i => i.Template == Salewa).Upd!.MedKit!.HpResource, Is.EqualTo(400));
        Assert.That(Items.Single(i => i.Id == med.Id).Upd!.MedKit!.HpResource, Is.EqualTo(399));
        Assert.That(Items.Single(i => i.Id == drink.Id).Upd!.FoodDrink!.HpPercent, Is.EqualTo(59));
    }

    [Test]
    public async Task ThreeStacksAreAtomicWhenOnlyTwoFit()
    {
        Award(Ammo);
        ResizeStash(2, 1);
        var size = Gear.StackLimit(Ammo);
        var failed = await Issue(1, (Ammo, 3 * size));
        Assert.That(failed.Warnings!.Single().ErrorMessage, Is.EqualTo("Not enough stash space."));
        Assert.That(failed.ProfileChanges[Session].Items!.NewItems, Is.Empty);
        Assert.That(Items, Has.Count.EqualTo(1));
        Assert.That(UnlockLedger.Read(Profile).Receipt.Sequence, Is.Zero);
        Assert.That((await Issue(1, (Ammo, size + 1))).Warnings, Is.Empty);
        Assert.That(Items.Where(i => i.Template == Ammo).Select(i => i.Upd!.StackObjectsCount), Is.EqualTo(new[] { (double)size, 1d }));
    }

    [Test]
    public async Task ManualAndPresetGrantsSplitByTemplateAndRetryExactlyOnce()
    {
        var size = Gear.StackLimit(Ammo);
        Assert.That((await Issue(1, (Ammo, 1))).Warnings, Is.Not.Empty);
        Award(Ammo);
        Assert.That((await Issue(1, (Ammo, size * 3))).Warnings, Is.Empty);
        Assert.That(UnlockLedger.Read(Profile).Receipt.RootIds, Has.Length.EqualTo(3));
        var supplies = GearProtocol.PresetSupplies([(Ammo, size - 1, false), (Ammo, 6, false), (Tracer, 5, false)],
            UnlockLedger.Read(Profile).Templates);
        var request = new SpawnRequest { Sequence = 2, Lines = supplies.ToArray() };
        Assert.That((await Issue(request)).Warnings, Is.Empty);
        Assert.That((await Issue(request)).Warnings, Is.Empty);
        Assert.That(Items.Where(i => i.Template == Ammo).Select(i => i.Upd!.StackObjectsCount),
            Is.EqualTo(new double[] { size, size, size, size, 5 }));
        Assert.That(Items.Any(i => i.Template == Tracer), Is.False);
    }

    [Test]
    public async Task LoadedSparesRequireAllRoundsAndPreservePositions()
    {
        Award(Magazine, Ammo);
        var mag = NewStashItem(Magazine, 0, 0);
        Items.AddRange([mag, NewItem(Tracer, mag.Id, "cartridges") with { Location = new ItemLocationOrIndex(1) },
            NewItem(Ammo, mag.Id, "cartridges") with { Location = new ItemLocationOrIndex(0),
                Upd = new() { StackObjectsCount = 18, SpawnedInSession = true } }]);
        var request = new SpawnRequest { Sequence = 1, Lines = [new() { TemplateId = Magazine, Quantity = 2, CopyLoadFrom = mag.Id }] };
        Assert.That((await Issue(request)).Warnings, Is.Not.Empty);
        Award(Tracer);
        Assert.That((await Issue(request)).Warnings, Is.Empty);
        var receipt = UnlockLedger.Read(Profile).Receipt;
        Assert.That(receipt.RootIds, Has.Length.EqualTo(2));
        foreach (var id in receipt.RootIds)
        {
            var load = Items.Where(i => i.ParentId == id).OrderBy(i => i.Location?.Value is int index ? index : -1).ToList();
            Assert.That(load.Select(i => i.Template.ToString()), Is.EqualTo(new[] { Ammo, Tracer }));
            Assert.That(load.Select(i => i.Upd!.StackObjectsCount), Is.EqualTo(new[] { 18d, 1d }));
            // SPT strips the FiR field entirely for ammunition, even with FiR grants enabled.
            Assert.That(load.All(i => i.Upd!.SpawnedInSession == null), Is.True);
        }
        Assert.That((await Issue(1, (Magazine, 2))).Warnings, Is.Not.Empty);
    }

    [Test]
    public async Task LoadedSpareReplaySurvivesUnloadingAndRejectsAnotherSource()
    {
        Award(Magazine, Ammo);
        var gun = NewItem(Rifle, Inventory.Equipment!.Value, "FirstPrimaryWeapon");
        var source = NewItem(Magazine, gun.Id, "mod_magazine");
        var stack = NewItem(Ammo, source.Id, "cartridges") with { Upd = new() { StackObjectsCount = 13 } };
        Items.AddRange([gun, source, stack]);
        var command = new SpawnLine { TemplateId = Magazine, Quantity = 1, CopyLoadFrom = source.Id };
        using var request = JsonDocument.Parse(GearProtocol.SpawnCommand(1, [command]));
        var stock = Callbacks(new SpawnRouter(Service));
        var first = await Send(stock, request.RootElement);
        Assert.That(first.Warnings, Is.Empty);
        var copy = first.ProfileChanges[Session].Items!.NewItems!.Single(i => i.Template == Magazine);
        Assert.That(Items.Single(i => i.ParentId == copy.Id.ToString()).Upd!.StackObjectsCount, Is.EqualTo(13));
        Assert.That(Items.Single(i => i.Id == stack.Id).ParentId, Is.EqualTo(source.Id.ToString()));
        Items.Remove(stack);
        var before = Json.Serialize(Items);
        var retry = await Send(stock, request.RootElement);
        Assert.That(retry.Warnings, Is.Empty);
        Assert.That(retry.ProfileChanges[Session].Items!.NewItems, Is.Empty);
        command.CopyLoadFrom = copy.Id;
        Assert.That((await Issue(new SpawnRequest { Sequence = 1, Lines = [command] })).Warnings, Is.Not.Empty);
        Assert.That(Json.Serialize(Items), Is.EqualTo(before));
    }

    [Test]
    public async Task CleanupProtectsAnEntireMixedMagazineUntilItsLockedRoundsFit()
    {
        Award(Magazine, Ammo);
        ResizeStash(1, 2);
        var mag = NewStashItem(Magazine, 0, 0);
        var unlocked = NewItem(Ammo, mag.Id, "cartridges") with { Upd = new() { StackObjectsCount = 10 } };
        var locked = new string[] { Tracer, ItemTpl.AMMO_545X39_BS, ItemTpl.AMMO_545X39_BP }
            .Select(tpl => NewItem(tpl, mag.Id, "cartridges")).ToArray();
        Items.AddRange([mag, unlocked, .. locked]);
        var stock = Callbacks(new SpawnRouter(Service));
        static object Cleanup(int sequence) => new { Action = GearProtocol.Discard, sequence, requestId = Guid.NewGuid().ToString("N") };
        var before = Json.Serialize(Items);
        var first = await Send(stock, Cleanup(1));
        Assert.That(first.Warnings, Is.Empty);
        Assert.That(Json.Serialize(Items), Is.EqualTo(before));
        Assert.That(UnlockLedger.Read(Profile).Discard.RootIds, Is.Empty);

        Award(locked[2].Template);
        var request = Cleanup(2);
        var second = await Send(stock, request);
        Assert.That(second.Warnings, Is.Empty);
        var added = second.ProfileChanges[Session].Items!.NewItems!;
        Assert.That(added.Select(i => i.Template), Is.EquivalentTo(locked.Take(2).Select(i => i.Template)));
        Assert.That(Items.Skip(1).Select(i => i.Id), Is.EquivalentTo(added.Select(i => i.Id)));
        var replay = await Send(stock, request);
        Assert.That(replay.ProfileChanges[Session].Items!.NewItems!.Select(i => i.Id), Is.EquivalentTo(added.Select(i => i.Id)));
        Assert.That(Items, Has.Count.EqualTo(3));
    }

    [Test]
    public async Task CleanupDiscardsUnlockedSuppliesAndOnlyReturnsLockedRounds()
    {
        Award(Ammo, Magazine, Salewa, Grenade);
        var mag = NewStashItem(Magazine, 0, 0);
        var locked = NewStashItem(Ammo, 6, 0) with { Upd = new() { PinLockState = PinLockState.Locked } };
        Items.AddRange([mag, NewItem(Ammo, mag.Id, "cartridges"), NewItem(Tracer, mag.Id, "cartridges"),
            NewStashItem(Ammo, 1, 0), NewStashItem(Salewa, 2, 0), NewStashItem(Grenade, 3, 0),
            NewStashItem(Box, 4, 0), locked]);
        var result = await Send(Callbacks(new SpawnRouter(Service)),
            new { Action = GearProtocol.Discard, sequence = 1, requestId = Guid.NewGuid().ToString("N") });
        Assert.That(result.Warnings, Is.Empty);
        Assert.That(Items.Single(i => i.Template == Ammo).Id, Is.EqualTo(locked.Id));
        Assert.That(Items.Single(i => i.Template == Tracer).ParentId, Is.EqualTo(Inventory.Stash!.Value.ToString()));
        Assert.That(Items, Has.Count.EqualTo(3));
    }
}
