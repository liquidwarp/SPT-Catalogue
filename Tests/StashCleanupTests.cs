using Liquidwarp.Catalogue.Server;
using NUnit.Framework;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Profile;

namespace Liquidwarp.Catalogue.Tests;

public sealed class StashCleanupTests : ServerFixture
{
    private const string Case = "5c127c4486f7745625356c13";
    private static object Request(int sequence) => new { Action = GearProtocol.Discard, sequence, requestId = Guid.NewGuid().ToString("N") };

    [Test]
    public async Task RemovesWholeReproducibleStashTreesAndReplaysOnlyTheirOriginalIds()
    {
        Award(Rifle, Optic, Magazine);
        await Issue(1, (Magazine, 1));
        var empty = Items.Single(i => i.Template == Magazine);
        var box = NewStashItem(Case, 0, 0);
        var inner = NewItem(Case, box.Id, "main") with { Location = new ItemLocationOrIndex(new ItemLocation { X = 0, Y = 0 }) };
        empty.ParentId = inner.Id;
        empty.SlotId = "main";
        var rifle = NewStashItem(Rifle, 0, 2);
        var chamber = Templates.Items[Rifle].Properties!.Chambers!.First().Name;
        var round = NewItem(Ammo, rifle.Id, chamber);
        var sight = NewItem(Optic, rifle.Id, "mod_scope");
        var loaded = NewStashItem(Rifle, 0, 5);
        var loadedMag = NewItem(Magazine, loaded.Id, "mod_magazine");
        var cartridges = NewItem(Ammo, loadedMag.Id, "cartridges") with
            { Location = new ItemLocationOrIndex(0), Upd = new() { StackObjectsCount = 17, SpawnedInSession = true } };
        var retained = new[] { box, inner, NewStashItem(Ammo, 0, 8),
            NewItem(Rifle, Inventory.Equipment!.Value, "FirstPrimaryWeapon"),
            NewItem(Optic, Inventory.SortingTable!.Value, "main") with { Location = new ItemLocationOrIndex(new ItemLocation { X = 0, Y = 0 }) } };
        var loadedChamber = NewItem(Ammo, loaded.Id, chamber) with { Upd = new() { SpawnedInSession = true } };
        Items.AddRange([rifle, round, sight, loaded, loadedChamber, loadedMag, cartridges, .. retained]);
        Pmc.InsuredItems!.AddRange([new() { ItemId = sight.Id }, new() { ItemId = loadedMag.Id }]);
        var request = Request(1);
        var stock = Callbacks(new SpawnRouter(Service));
        var response = await Send(stock, request);
        Assert.That(response.Warnings, Is.Empty);
        var delta = response.ProfileChanges[Session].Items!;
        var deleted = new[] { rifle.Id, empty.Id, loaded.Id };
        Assert.That(delta.DeletedItems.Select(i => i.Id), Is.EquivalentTo(deleted));
        var returned = delta.NewItems!;
        Assert.That(returned.Select(i => (i.Upd!.StackObjectsCount!.Value, i.Upd.SpawnedInSession == true)),
            Is.EquivalentTo(new[] { (1d, false), (18d, true) }));
        Assert.That(returned.All(i => i.Template == Ammo && i.ParentId == Inventory.Stash!.Value.ToString() &&
            i.SlotId == "hideout" && i.Location?.Value is ItemLocation), Is.True);
        var returnedIds = returned.Select(i => i.Id).ToArray();
        Assert.That(Items.Skip(1).Select(i => i.Id), Is.EquivalentTo(retained.Select(i => i.Id).Concat(returnedIds)));
        Assert.That(Pmc.InsuredItems, Is.Empty);
        var disk = Json.DeserializeFromFile<SptProfile>($"user/profiles/{Session}.json")!;
        var saved = UnlockLedger.Read(disk);
        Assert.That(saved.Discard.Skipped, Is.Zero);
        Assert.That(saved.Discard.AmmoIds, Is.EquivalentTo(returnedIds.Select(id => id.ToString())));
        Assert.That(saved.Receipt.Sequence, Is.EqualTo(1));
        Assert.That(saved.Templates, Does.Contain(Rifle));
        Assert.That(disk.CharacterData!.PmcData!.Inventory!.Items!.Count, Is.EqualTo(Items.Count));
        Saves.DeleteProfileById(Session);
        Saves.AddProfile(disk);
        Profile = disk;
        var later = NewStashItem(Optic, 0, 2);
        Items.Add(later);
        var replay = (await Send(stock, request)).ProfileChanges[Session].Items!;
        Assert.That(replay.DeletedItems.Select(i => i.Id), Is.EquivalentTo(deleted));
        Assert.That(replay.NewItems!.Select(i => i.Id), Is.EquivalentTo(returnedIds));
        Assert.That(Items.Where(i => returnedIds.Contains(i.Id)).Sum(i => i.Upd!.StackObjectsCount), Is.EqualTo(19));
        Assert.That(Items, Does.Contain(later));
        Assert.That((await Send(stock, Request(1))).Warnings, Is.Not.Empty);
        Assert.That((await Send(stock, Request(2))).Warnings, Is.Empty);
        Assert.That((await Send(stock, request)).Warnings, Is.Not.Empty);
        Assert.That((await Issue(2, (Rifle, 1))).Warnings, Is.Empty);
    }

    [Test]
    public async Task UnloadsLooseMagazineAndCylinderIntoSeparateLegalStacks()
    {
        const string drum = "5bed625c0db834001c062946", rhino = "624c3074dbbd335e8e6becf3", pistolAmmo = "56d59d3ad2720bdb418b4577";
        Award(drum, rhino);
        var mag = NewStashItem(drum, 0, 0);
        var cylinder = NewStashItem(rhino, 3, 0);
        var limit = Templates.Items[Ammo].Properties!.StackMaxSize;
        Item Load(int index, int count, bool fir) => NewItem(Ammo, mag.Id, "cartridges") with
            { Location = new ItemLocationOrIndex(index), Upd = new() { StackObjectsCount = count, SpawnedInSession = fir } };
        Items.AddRange([mag, cylinder, Load(0, limit - 1, false), Load(1, 3, true), Load(2, 3, false),
            NewItem(pistolAmmo, cylinder.Id, "camora_000"), NewItem(pistolAmmo, cylinder.Id, "camora_002")]);

        var response = await Send(Callbacks(new SpawnRouter(Service)), Request(1));
        Assert.That(response.Warnings, Is.Empty);
        var delta = response.ProfileChanges[Session].Items!;
        Assert.That(delta.DeletedItems.Select(i => i.Id), Is.EquivalentTo(new[] { mag.Id, cylinder.Id }));
        var stacks = delta.NewItems!;
        Assert.That(stacks.Select(i => (i.Template.ToString(), i.Upd!.StackObjectsCount!.Value, i.Upd.SpawnedInSession == true)),
            Is.EquivalentTo(new[] { (Ammo, (double)limit, false), (Ammo, 2d, false), (Ammo, 3d, true), (pistolAmmo, 2d, false) }));
        Assert.That(stacks.All(i => i.ParentId == Inventory.Stash!.Value.ToString() && i.SlotId == "hideout"), Is.True);
        Assert.That(stacks.Select(i => (ItemLocation)i.Location!.Value.Value).Select(p => (p.X, p.Y)), Is.Unique);
        Assert.That(Items.Skip(1).Select(i => i.Id), Is.EquivalentTo(stacks.Select(i => i.Id)));
    }

    private void ResizeStash(int width, int height)
    {
        var original = Templates.Items[StashTpl];
        var grid = original.Properties!.Grids!.First();
        var tiny = new MongoId();
        Templates.Items[tiny] = original with { Id = tiny, Properties = original.Properties with
            { Grids = [grid with { Properties = grid.Properties! with { CellsH = width, CellsV = height } }] } };
        Items[0].Template = tiny;
    }

    [Test]
    public async Task KeepsRifleLoadedWhenOnlyTheMagazineAmmoFits()
    {
        Award(Rifle, Magazine);
        const string weaponCase = "59fb023c86f7746d0d4b423c";
        var size = Templates.Items[weaponCase].Properties!;
        ResizeStash(size.Width + 1, size.Height);
        var box = NewStashItem(weaponCase, 0, 0);
        var rifle = NewItem(Rifle, box.Id, size.Grids!.First().Name);
        var magazine = NewItem(Magazine, rifle.Id, "mod_magazine");
        var cartridges = NewItem(Ammo, magazine.Id, "cartridges") with { Upd = new() { StackObjectsCount = 20 } };
        var chamber = NewItem("56dff026d2720bb8668b4567", rifle.Id, Templates.Items[Rifle].Properties!.Chambers!.First().Name);
        Items.AddRange([box, rifle, magazine, cartridges, chamber]);
        for (var y = 1; y < size.Height; y++) Items.Add(NewStashItem(Ammo, size.Width, y));
        var before = Items.ToArray();

        var stock = Callbacks(new SpawnRouter(Service));
        var reply = await Send(stock, Request(1));
        Assert.That(reply.Warnings, Is.Empty);
        Assert.That(reply.ProfileChanges[Session].Items!.NewItems, Is.Empty);
        Assert.That(reply.ProfileChanges[Session].Items!.DeletedItems, Is.Empty);
        Assert.That(UnlockLedger.Read(Profile).Discard.Skipped, Is.EqualTo(1));
        Assert.That(Items, Is.EquivalentTo(before));

        Items.RemoveAt(Items.Count - 1);
        var success = (await Send(stock, Request(2))).ProfileChanges[Session].Items!;
        Assert.That(success.DeletedItems.Single().Id, Is.EqualTo(rifle.Id));
        Assert.That(success.NewItems!.Select(i => (i.Template, i.Upd!.StackObjectsCount!.Value)),
            Is.EquivalentTo(new[] { (chamber.Template, 1d), (cartridges.Template, 20d) }));
    }

    [Test]
    public async Task ReusesMagazineSpaceOnlyIfAllRoundsFit()
    {
        Award(Magazine);
        ResizeStash(1, 2);
        var mag = NewStashItem(Magazine, 0, 0);
        var rounds = new[] { Ammo, "56dff026d2720bb8668b4567", "56dfef82d2720bbd668b4567" }
            .Select((tpl, index) => NewItem(tpl, mag.Id, "cartridges") with { Location = new ItemLocationOrIndex(index) }).ToArray();
        Assert.That(rounds.All(i => Gear.IsLoadedAmmo(mag, i)), Is.True);
        Items.AddRange([mag, .. rounds]);
        Pmc.InsuredItems!.Add(new() { ItemId = mag.Id });
        var stock = Callbacks(new SpawnRouter(Service));

        var failed = (await Send(stock, Request(1))).ProfileChanges[Session].Items!;
        Assert.That(failed.NewItems, Is.Empty);
        Assert.That(failed.DeletedItems, Is.Empty);
        Assert.That(UnlockLedger.Read(Profile).Discard.Skipped, Is.EqualTo(1));
        Assert.That(Items.Skip(1), Is.EquivalentTo(rounds.Prepend(mag)));
        Assert.That(Pmc.InsuredItems.Single().ItemId, Is.EqualTo(mag.Id));

        Items.Remove(rounds[2]);
        var success = (await Send(stock, Request(2))).ProfileChanges[Session].Items!;
        Assert.That(success.DeletedItems.Single().Id, Is.EqualTo(mag.Id));
        Assert.That(success.NewItems!.Select(i => i.Template), Is.EquivalentTo(rounds.Take(2).Select(i => i.Template)));
        Assert.That(Pmc.InsuredItems, Is.Empty);
    }

    [Test]
    public async Task LocksNonIssuableContentsAndInvalidMagazineSlotsProtectTheOutermostGear()
    {
        Award(Magazine, Rifle);
        var stash = Inventory.Stash!.Value;
        var lockedBox = NewItem(Case, stash, "hideout") with { Upd = new() { PinLockState = PinLockState.Locked } };
        var mount = NewItem(Rifle, stash, "hideout");
        var fitted = NewItem(Magazine, mount.Id, "mod_magazine");
        var cylinder = NewItem(Magazine, stash, "hideout");
        var rifle = NewItem(Rifle, stash, "hideout");
        var pinned = NewItem(Magazine, stash, "hideout") with { Upd = new() { PinLockState = PinLockState.Pinned } };
        var lockedRound = NewItem(Ammo, rifle.Id, Templates.Items[Rifle].Properties!.Chambers!.First().Name)
            with { Upd = new() { PinLockState = PinLockState.Locked } };
        var protectedMag = NewItem(Magazine, stash, "hideout");
        Items.AddRange([lockedBox, NewItem(Magazine, lockedBox.Id, "main"), mount, fitted, NewItem(Optic, fitted.Id, "mod_scope"),
            NewItem(Ammo, fitted.Id, "cartridges"), protectedMag,
            NewItem(Ammo, protectedMag.Id, "cartridges") with { Upd = new() { PinLockState = PinLockState.Locked } },
            cylinder, NewItem(Ammo, cylinder.Id, "camora_000"), rifle, lockedRound, pinned]);
        var reply = await Send(Callbacks(new SpawnRouter(Service)), Request(1));
        Assert.That(reply.ProfileChanges[Session].Items!.DeletedItems.Select(i => i.Id), Is.EqualTo(new[] { pinned.Id }));
        Assert.That(reply.ProfileChanges[Session].Items!.NewItems, Is.Empty);
        Assert.That(UnlockLedger.Read(Profile).Discard.Skipped, Is.EqualTo(5));
    }

    [Test]
    public async Task DiscardsUnlockedStockPacaWithItsIssuedPanels()
    {
        const string paca = "5648a7494bdc2d9d488b4583";
        Award(paca);
        var preset = Globals.ItemPresets.Values.First(p => p.Encyclopedia == paca);
        var armor = preset.Items!.Single(i => i.ParentId == null) with { ParentId = Inventory.Stash, SlotId = "hideout" };
        var panels = preset.Items!.Where(i => i.ParentId == armor.Id.ToString()).ToArray();
        Assert.That(panels, Has.Length.EqualTo(4));
        Items.Add(armor);
        Items.AddRange(panels);

        var reply = await Send(Callbacks(new SpawnRouter(Service)), Request(1));
        Assert.That(reply.ProfileChanges[Session].Items!.DeletedItems.Select(i => i.Id), Is.EqualTo(new[] { armor.Id }));
        Assert.That(Items.Select(i => i.Id), Is.EqualTo(new[] { Inventory.Stash!.Value }));
        Assert.That(UnlockLedger.Read(Profile).Discard.Skipped, Is.Zero);
    }

    [TestCase("locked")]
    [TestCase("wrong slot")]
    [TestCase("wrong insert")]
    public async Task ProtectsArmorWithLockedOrNonMatchingPanels(string condition)
    {
        const string paca = "5648a7494bdc2d9d488b4583";
        Award(paca);
        var armor = Gear.Create(paca);
        armor[0].ParentId = Inventory.Stash;
        armor[0].SlotId = "hideout";
        var front = armor.Single(i => i.SlotId == "Soft_armor_front");
        if (condition == "locked") front.Upd!.PinLockState = PinLockState.Locked;
        if (condition == "wrong slot") front.SlotId = "main";
        if (condition == "wrong insert") front.Template = armor.Single(i => i.SlotId == "Soft_armor_back").Template;
        Items.AddRange(armor);

        var reply = await Send(Callbacks(new SpawnRouter(Service)), Request(1));
        Assert.That(reply.Warnings, Is.Empty);
        Assert.That(Items.Skip(1), Is.EquivalentTo(armor));
        Assert.That(UnlockLedger.Read(Profile).Discard.Skipped, Is.EqualTo(1));
    }

    [Test]
    public async Task RetainedRigAndCustomStorageYieldTheirSafeGridContents()
    {
        // Give a non-gear template an inventory without inheriting a case class.
        var id = new MongoId();
        var template = Templates.Items["5449016a4bdc2d6f028b456f"];
        Templates.Items.Add(id, template with { Id = id, Properties = template.Properties! with { Grids = Templates.Items[Case].Properties!.Grids } });
        try
        {
            const string rigTemplate = "544a5caa4bdc2d1a388b4568", pistolTemplate = "5a7ae0c351dfba0017554310";
            Award(rigTemplate, pistolTemplate, Magazine);
            var custom = NewItem(id, Inventory.Stash!.Value, "hideout");
            var nested = NewItem(id, custom.Id, "main");
            var loose = NewItem(Magazine, nested.Id, "main");
            var fitted = NewItem(Magazine, custom.Id, "mod_special");
            var rig = NewItem(rigTemplate, nested.Id, "main");
            var grid = Templates.Items[rigTemplate].Properties!.Grids!.First().Name;
            var empty = NewItem(Magazine, rig.Id, grid);
            var pistol = NewItem(pistolTemplate, rig.Id, grid);
            var chambered = NewItem("56d59d3ad2720bdb418b4577", pistol.Id, Templates.Items[pistolTemplate].Properties!.Chambers!.First().Name);
            var loaded = NewItem(Magazine, rig.Id, grid);
            var keptRound = NewItem(Ammo, rig.Id, grid);
            Items.AddRange([custom, nested, loose, fitted, rig, empty, pistol, chambered, loaded, keptRound,
                NewItem(Ammo, loaded.Id, "cartridges")]);
            var reply = await Send(Callbacks(new SpawnRouter(Service)), Request(1));
            var delta = reply.ProfileChanges[Session].Items!;
            Assert.That(delta.DeletedItems.Select(i => i.Id), Is.EquivalentTo(new[] { loose.Id, empty.Id, pistol.Id, loaded.Id }));
            Assert.That(UnlockLedger.Read(Profile).Discard.Skipped, Is.EqualTo(1));
            var returned = delta.NewItems!;
            Assert.That(returned.Select(i => i.Template), Is.EquivalentTo(new[] { chambered.Template, keptRound.Template }));
            Assert.That(returned.All(i => i.ParentId == Inventory.Stash.Value.ToString()), Is.True);
            var retained = new[] { custom.Id, nested.Id, fitted.Id, rig.Id, keptRound.Id };
            Assert.That(Items.Skip(1).Select(i => i.Id), Is.EquivalentTo(retained.Concat(returned.Select(i => i.Id))));
        }
        finally { Templates.Items.Remove(id); }
    }

    [Test]
    public async Task EmptyStashHasAConfirmedZeroResult()
    {
        Assert.That((await Send(Callbacks(new SpawnRouter(Service)), Request(1))).Warnings, Is.Empty);
        var receipt = (await Service.ReadReceipts(Session, default)).Discard!;
        Assert.That(receipt.Sequence, Is.EqualTo(1));
        Assert.That(receipt.Skipped, Is.Zero);
        Assert.That(receipt.RootIds, Is.Empty);
    }
}
