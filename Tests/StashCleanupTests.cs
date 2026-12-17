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
        var retained = new[] { box, inner, loaded, NewItem(Ammo, loaded.Id, chamber), loadedMag,
            NewItem(Ammo, loadedMag.Id, "cartridges"), NewStashItem(Ammo, 0, 8),
            NewItem(Rifle, Inventory.Equipment!.Value, "FirstPrimaryWeapon"),
            NewItem(Optic, Inventory.SortingTable!.Value, "main") with { Location = new ItemLocationOrIndex(new ItemLocation { X = 0, Y = 0 }) } };
        Items.AddRange([rifle, round, sight, .. retained]);
        Pmc.InsuredItems!.AddRange([new() { ItemId = sight.Id }, new() { ItemId = loadedMag.Id }]);
        var request = Request(1);
        var stock = Callbacks(new SpawnRouter(Service));
        var response = await Send(stock, request);
        Assert.That(response.Warnings, Is.Empty);
        Assert.That(response.ProfileChanges[Session].Items!.DeletedItems.Select(i => i.Id), Is.EquivalentTo(new[] { rifle.Id, empty.Id }));
        Assert.That(Items.Skip(1), Is.EquivalentTo(retained));
        Assert.That(Pmc.InsuredItems.Select(i => i.ItemId), Is.EqualTo(new[] { loadedMag.Id }));
        var disk = Json.DeserializeFromFile<SptProfile>($"user/profiles/{Session}.json")!;
        var saved = UnlockLedger.Read(disk);
        Assert.That(saved.Discard.Skipped, Is.EqualTo(1));
        Assert.That(saved.Receipt.Sequence, Is.EqualTo(1));
        Assert.That(saved.Templates, Does.Contain(Rifle));
        Assert.That(disk.CharacterData!.PmcData!.Inventory!.Items!.Count, Is.EqualTo(Items.Count));
        Saves.DeleteProfileById(Session);
        Saves.AddProfile(disk);
        Profile = disk;
        var later = NewStashItem(Optic, 0, 2);
        Items.Add(later);
        Assert.That((await Send(stock, request)).ProfileChanges[Session].Items!.DeletedItems.Select(i => i.Id),
            Is.EquivalentTo(new[] { rifle.Id, empty.Id }));
        Assert.That(Items, Does.Contain(later));
        Assert.That((await Send(stock, Request(1))).Warnings, Is.Not.Empty);
        Assert.That((await Send(stock, Request(2))).Warnings, Is.Empty);
        Assert.That((await Send(stock, request)).Warnings, Is.Not.Empty);
        Assert.That((await Issue(2, (Rifle, 1))).Warnings, Is.Empty);
    }

    [Test]
    public async Task LocksNonIssuableContentsAndMagazineSlotsProtectTheOutermostGear()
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
        Items.AddRange([lockedBox, NewItem(Magazine, lockedBox.Id, "main"), mount, fitted, NewItem(Optic, fitted.Id, "mod_scope"),
            cylinder, NewItem(Ammo, cylinder.Id, "camora_000"), rifle, lockedRound, pinned]);
        var reply = await Send(Callbacks(new SpawnRouter(Service)), Request(1));
        Assert.That(reply.ProfileChanges[Session].Items!.DeletedItems.Select(i => i.Id), Is.EqualTo(new[] { pinned.Id }));
        Assert.That(UnlockLedger.Read(Profile).Discard.Skipped, Is.EqualTo(4));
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
            var keptRound = NewItem(Ammo, loaded.Id, "cartridges");
            Items.AddRange([custom, nested, loose, fitted, rig, empty, pistol, chambered, loaded, keptRound]);
            var reply = await Send(Callbacks(new SpawnRouter(Service)), Request(1));
            Assert.That(reply.ProfileChanges[Session].Items!.DeletedItems.Select(i => i.Id), Is.EquivalentTo(new[] { loose.Id, empty.Id, pistol.Id }));
            Assert.That(UnlockLedger.Read(Profile).Discard.Skipped, Is.EqualTo(2));
            Assert.That(Items.Skip(1), Is.EquivalentTo(new[] { custom, nested, fitted, rig, loaded, keptRound }));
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
