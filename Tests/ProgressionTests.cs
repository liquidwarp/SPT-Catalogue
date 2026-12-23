using System.Text.Json;
using Liquidwarp.Catalogue.Server;
using NUnit.Framework;
using SPTarkov.Common.Extensions;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Models.Enums.Hideout;

namespace Liquidwarp.Catalogue.Tests;

public sealed class ProgressionTests : ServerFixture
{
    [Test]
    public async Task FoundInRaidSettingAppliesToNewGearAndItsFittedParts()
    {
        Award(Rifle, Magazine);
        await Settings.OnLoadAsync();
        var first = await Issue(1, (Magazine, 1));
        var earlier = first.ProfileChanges[Session].Items!.NewItems!.Single();
        Assert.That(earlier.Upd!.SpawnedInSession, Is.False);

        var path = $"{Session}.json";
        File.WriteAllText(path, """{"spawnedGearFoundInRaid":true,"disableTraderCurrencyRequirements":false}""");
        Settings.Apply(path);
        var result = await Issue(2, (Rifle, 1), (Magazine, 2));
        Assert.That(result.Warnings, Is.Empty);
        var added = result.ProfileChanges[Session].Items!.NewItems!;
        Assert.That(added.Count, Is.EqualTo(Gear.Recipe(Rifle).Length + 2));
        Assert.That(added.Any(i => i.ParentId != Inventory.Stash!.Value.ToString()), Is.True);
        Assert.That(added.All(i => i.Upd!.SpawnedInSession == true), Is.True);

        var saved = Json.DeserializeFromFile<SptProfile>($"user/profiles/{Session}.json")!;
        var items = saved.CharacterData!.PmcData!.Inventory!.Items!.ToDictionary(i => i.Id);
        Assert.That(added.All(i => items[i.Id].Upd!.SpawnedInSession == true), Is.True);
        Assert.That(items[earlier.Id].Upd!.SpawnedInSession, Is.False);
    }

    [Test]
    public async Task MagazineThroughItemEventHasStashDeltaAndDurableReceipt()
    {
        Award(Magazine);
        var result = await Issue(1, (Magazine, 1));
        Assert.That(result.Warnings, Is.Empty);
        var item = result.ProfileChanges[Session].Items!.NewItems!.Single();
        Assert.That(item.ParentId, Is.EqualTo(Inventory.Stash!.Value.ToString()));
        Assert.That(item.Location, Is.Not.Null);
        Assert.That(item.Upd!.SpawnedInSession, Is.False);
        var saved = Json.DeserializeFromFile<SptProfile>($"user/profiles/{Session}.json")!;
        var receipt = UnlockLedger.Read(saved).Receipt;
        Assert.That(receipt.RootIds, Is.EqualTo(new[] { item.Id.ToString() }));
        Assert.That(saved.CharacterData!.PmcData!.Inventory!.Items!.Last().Id, Is.EqualTo(item.Id));

        Saves.DeleteProfileById(Session);
        Saves.AddProfile(saved);
        Profile = saved;
        Assert.That((await Issue(1, (Magazine, 1))).ProfileChanges[Session].Items!.NewItems, Is.Empty);
        Assert.That((await Issue(1, (Magazine, 2))).Warnings, Is.Not.Empty);
        Assert.That((await Issue(3, (Magazine, 1))).Warnings, Is.Not.Empty);
        Assert.That((await Issue(2, (Magazine, 1))).Warnings, Is.Empty);
        Assert.That(Items.Select(i => i.Id).Distinct().Count(), Is.EqualTo(3));
    }

    [Test]
    public async Task ShotgunnerSuppliesABareMossbergAndPreservesTheFactoryBuildAndReceipt()
    {
        const string mossberg = "5e870397991fd70db46995c8", speedFeed = "5e87076ce2db31558c75a11d", moe = "5eea21647547d6330471b3c9";
        Award(mossberg, moe);
        await Issue(1, (mossberg, 1));
        var original = Items.Single(i => i.Template == mossberg);
        var originalGuard = Items.Single(i => i.Template == speedFeed);
        var bare = new SpawnLine { TemplateId = mossberg, Quantity = 1, BareWeapon = true };
        var request = new SpawnRequest { Sequence = 2, Lines = [bare, new() { TemplateId = moe, Quantity = 1 }] };
        var result = await Issue(request);
        Assert.That(result.Warnings, Is.Empty);
        var added = result.ProfileChanges[Session].Items!.NewItems!;
        Assert.That(added.Select(i => i.Template.ToString()), Is.EquivalentTo(new[] { mossberg, moe }));
        Assert.That(added.All(i => i.ParentId == Inventory.Stash!.Value.ToString()), Is.True);
        Assert.That(originalGuard.ParentId, Is.EqualTo(original.Id.ToString()));
        Assert.That((await Issue(request)).ProfileChanges[Session].Items!.NewItems, Is.Empty);
        Assert.That((await Issue(2, (mossberg, 1), (moe, 1))).Warnings, Is.Not.Empty);
        Assert.That((await Issue(new SpawnRequest { Sequence = 3, Lines = [new() { TemplateId = moe, Quantity = 1, BareWeapon = true }] })).Warnings, Is.Not.Empty);
    }

    [Test]
    public async Task RejectsMalformedRequestsButTrustsTheClientsTemplateSelection()
    {
        Award(Magazine);
        foreach (var response in new[] { await Issue(1, (Magazine, 0)),
            await Issue(1, (Magazine, int.MaxValue), (Magazine, 1)), await Issue(1, ("bad id", 1)), await Issue(0, (Magazine, 1)) })
            Assert.That(response.Warnings, Is.Not.Empty);
        Assert.That(UnlockLedger.Read(Profile).Receipt.Sequence, Is.Zero);
        Assert.That(Items.Count, Is.EqualTo(1));
        Assert.That(UnlockLedger.Read(Profile).Templates, Does.Not.Contain(Optic));
        var grant = await Issue(1, (Magazine, 1), (Optic, 1));
        Assert.That(grant.Warnings, Is.Empty);
        Assert.That(grant.ProfileChanges[Session].Items!.NewItems!.Select(i => i.Template.ToString()),
            Is.EqualTo(new[] { Magazine, Optic }));
    }

    [TestCase(false, 1, true)]
    [TestCase(true, 1, true)]
    [TestCase(false, 1, false)]
    [TestCase(false, 0, true)]
    public async Task StandaloneBuildPlacesOneFittedRifle(bool rotate, int spareRows, bool roomForBuild)
    {
        var owned = Gear.Create(Rifle);
        var (width, height) = Placement.GetItemSize(Rifle, owned[0].Id, owned);
        Assert.That(width, Is.GreaterThan(height));
        Assert.That(height, Is.GreaterThan(1));
        var rowWidth = rotate ? height : width;
        var rows = rotate ? width : height;
        var rotation = rotate ? ItemRotation.Vertical : ItemRotation.Horizontal;
        var original = Templates.Items[StashTpl];
        var grid = original.Properties!.Grids!.First();
        var tiny = new MongoId();
        Templates.Items[tiny] = original with { Id = tiny, Properties = original.Properties with { Grids =
            [grid with { Properties = grid.Properties! with { CellsH = rowWidth, CellsV = spareRows + rows + (roomForBuild ? rows : 0) } }] } };
        Items[0].Template = tiny;
        owned[0].ParentId = Inventory.Stash!.Value.ToString();
        owned[0].SlotId = "hideout";
        owned[0].Location = new ItemLocationOrIndex(new ItemLocation { X = 0, Y = spareRows, R = rotation, Rotation = rotate });
        Items.AddRange(owned);
        Service.Observe(Session);
        var originalWeapon = Json.Serialize(owned);
        var plan = Gear.Recipe(Rifle).Select(p => new WeaponBuildPart { TemplateId = p.Template, ParentIndex = p.ParentIndex, SlotId = p.Slot }).ToArray();
        var request = new SpawnRequest { Sequence = 1, Lines = [new() { TemplateId = Rifle, Quantity = 1, BuildParts = plan }] };
        var result = await Issue(request);
        Assert.That(Json.Serialize(owned), Is.EqualTo(originalWeapon));
        if (!roomForBuild)
        {
            Assert.That(result.Warnings!.Single().ErrorMessage, Is.EqualTo("Not enough stash space."));
            Assert.That(result.ProfileChanges[Session].Items!.NewItems, Is.Empty);
            Assert.That(Items.Count, Is.EqualTo(owned.Count + 1));
            Assert.That(UnlockLedger.Read(Profile).Receipt.Sequence, Is.Zero);
            return;
        }
        Assert.That(result.Warnings, Is.Empty);
        var added = result.ProfileChanges[Session].Items!.NewItems!;
        Assert.That(added.Select(i => i.Template.ToString()), Is.EqualTo(plan.Select(p => p.TemplateId)));
        Assert.That(added.Single(i => i.SlotId == "mod_magazine").Template.ToString(), Is.EqualTo(Magazine));
        Assert.That(added.Single(i => i.ParentId == Inventory.Stash!.Value.ToString()).Id, Is.Not.EqualTo(owned[0].Id));
        for (int i = 1; i < plan.Length; i++)
            Assert.That((added[i].ParentId, added[i].SlotId), Is.EqualTo((added[plan[i].ParentIndex].Id.ToString(), plan[i].SlotId)));
        var location = added[0].Location?.Value;
        Assert.That(location, Is.TypeOf<ItemLocation>());
        var body = (ItemLocation)location!;
        Assert.That((body.X, body.Y, body.R), Is.EqualTo((0, spareRows + rows, rotation)));
        Assert.That((await Issue(request)).ProfileChanges[Session].Items!.NewItems, Is.Empty);
        var changed = JsonSerializer.Deserialize<SpawnRequest>(JsonSerializer.Serialize(request))!;
        changed.Lines![0].BuildParts![1].SlotId = "another_slot";
        Assert.That((await Issue(changed)).Warnings, Is.Not.Empty);
    }

    [Test]
    public async Task StandaloneBuildChecksUnlocksAndSlotsAndHonorsCustomPlans()
    {
        Award(Rifle);
        var plan = Gear.Recipe(Rifle).Select(p => new WeaponBuildPart { TemplateId = p.Template, ParentIndex = p.ParentIndex, SlotId = p.Slot }).ToArray();
        var magazine = plan.Single(p => p.SlotId == "mod_magazine");
        var line = new SpawnLine { TemplateId = Rifle, Quantity = 1, BuildParts = plan };
        var request = new SpawnRequest { Sequence = 1, Lines = [line] };
        magazine.TemplateId = Optic;
        Assert.That((await Issue(request)).Warnings!.Single().ErrorMessage, Is.EqualTo("This weapon build includes locked gear."));
        Award(Optic);
        Assert.That((await Issue(request)).Warnings!.Single().ErrorMessage, Is.EqualTo("This weapon build has incompatible parts."));
        Assert.That(Items.Count, Is.EqualTo(1));
        Assert.That(UnlockLedger.Read(Profile).Receipt.Sequence, Is.Zero);

        // A custom receiver with only its magazine is distinct from the standard recipe.
        var loose = (await Issue(1, (Magazine, 1))).ProfileChanges[Session].Items!.NewItems!.Single();
        var original = Json.Serialize(loose);
        request = new() { Sequence = 2, Lines = [line] };
        magazine.TemplateId = Magazine;
        line.BuildParts = [plan[0], magazine];
        var result = await Issue(request);
        Assert.That(result.Warnings, Is.Empty);
        var added = result.ProfileChanges[Session].Items!.NewItems!;
        Assert.That(added.Count, Is.EqualTo(2));
        Assert.That(added[1].ParentId, Is.EqualTo(added[0].Id.ToString()));
        Assert.That(added[1].Id, Is.Not.EqualTo(loose.Id));
        Assert.That(Json.Serialize(Items.Single(i => i.Id == loose.Id)), Is.EqualTo(original));
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    [TestCase(5)]
    public async Task MagazineBatchesAreEmptyStashCopiesOfTheFittedModel(int copies)
    {
        var weapon = NewItem(Rifle, Inventory.Equipment!.Value, "FirstPrimaryWeapon");
        var fitted = NewItem(Magazine, weapon.Id, "mod_magazine");
        var rounds = NewItem(Ammo, fitted.Id, "cartridges") with { Upd = new() { StackObjectsCount = 17 } };
        Items.AddRange([weapon, fitted, rounds]);
        Service.Observe(Session);

        var result = await Issue(1, (fitted.Template, copies));
        Assert.That(result.Warnings, Is.Empty);
        var added = result.ProfileChanges[Session].Items!.NewItems!;
        Assert.That(added, Has.Count.EqualTo(copies));
        Assert.That(added.All(i => i.Template == fitted.Template && i.ParentId == Inventory.Stash!.Value.ToString() &&
            i.Location != null && i.Upd!.SpawnedInSession == false), Is.True);
        Assert.That(Items.Select(i => i.Id).Distinct().Count(), Is.EqualTo(4 + copies));
        Assert.That(Items.Single(i => i.ParentId == weapon.Id.ToString()).Id, Is.EqualTo(fitted.Id));
        var retainedRounds = Items.Single(i => i.Template == Ammo);
        Assert.That(retainedRounds.ParentId, Is.EqualTo(fitted.Id.ToString()));
        Assert.That(retainedRounds.Upd!.StackObjectsCount, Is.EqualTo(17));
    }

    [Test]
    public async Task OnlyTheMainStashCountsAndLatePlacementFailureRollsBackWholeBatch()
    {
        Award(Magazine);
        // The real SPT grid has room for one magazine after applying a temporary stash-size template.
        var original = Templates.Items[StashTpl];
        var grid = original.Properties!.Grids!.First();
        var size = Templates.Items[Magazine].Properties!;
        var tiny = new MongoId();
        Templates.Items[tiny] = original with { Id = tiny, Properties = original.Properties with
            { Grids = [grid with { Properties = grid.Properties! with { CellsH = size.Width, CellsV = size.Height } }] } };
        Items[0].Template = tiny;
        Items.Add(NewItem("544a5caa4bdc2d1a388b4568", Inventory.Equipment!.Value, "TacticalVest"));
        Items.Add(NewItem("544a5cde4bdc2d39388b456b", Inventory.Equipment.Value, "Backpack"));
        var failed = await Issue(1, (Magazine, 2));
        Assert.That(failed.Warnings!.Single().ErrorMessage, Is.EqualTo("Not enough stash space."));
        Assert.That(failed.ProfileChanges[Session].Items!.NewItems, Is.Empty);
        Assert.That(Items.Any(i => i.Template == Magazine), Is.False);
        Assert.That((await Issue(1, (Magazine, 1))).Warnings, Is.Empty);
        Assert.That((await Issue(2, (Magazine, 1))).Warnings, Is.Not.Empty);
    }

    [Test]
    public void WeaponUnlockAddsFactoryPartsAndRecoveredPartsIndependently()
    {
        var custom = NewItem(Rifle, Inventory.Equipment!.Value.ToString(), "FirstPrimaryWeapon");
        Items.Add(custom);
        Items.Add(NewItem(Optic, custom.Id, "mod_scope"));
        Service.Observe(Session);
        var ledger = UnlockLedger.Read(Profile);
        var fresh = Gear.Create(Rifle);
        Assert.That(fresh.Count, Is.GreaterThan(4));
        Assert.That(ledger.Templates, Does.Contain(Optic));
        Assert.That(fresh.Select(i => i.Template.ToString()), Does.Not.Contain(Optic));
        Assert.That(fresh.All(i => ledger.Templates.Contains(i.Template.ToString())), Is.True);
        Assert.That(fresh.Select(i => i.Id).Intersect(Gear.Create(Rifle).Select(i => i.Id)), Is.Empty);
        Assert.That(fresh.Skip(1).All(i => fresh.Any(p => p.Id.ToString() == i.ParentId)), Is.True);
        Assert.That(fresh.All(i => i.Upd!.SpawnedInSession == false), Is.True);
        Assert.That(fresh[0].Upd!.Repairable!.Durability, Is.EqualTo(fresh[0].Upd!.Repairable!.MaxDurability));
        Assert.That(fresh.Any(i => i.SlotId is "cartridges" or "patron_in_weapon"), Is.False);
        Assert.That(Gear.Eligible(Ammo), Is.False);
    }

    [Test]
    public async Task UnlockExaminesRecoveredAndFactoryGearAndPreservesReadEntries()
    {
        var factoryPart = Gear.Recipe(Rifle).Skip(1).First(p => Gear.Eligible(p.Template)).Template;
        var original = Templates.Items[factoryPart];
        var receiver = new MongoId();
        Templates.Items[factoryPart] = original with { Properties = original.Properties! with { ExaminedByDefault = false } };
        Templates.Items[receiver] = Templates.Items[Rifle] with
        {
            Id = receiver, Properties = Templates.Items[Rifle].Properties! with { ExaminedByDefault = false }
        };
        try
        {
            Pmc.Encyclopedia = new() { [factoryPart] = true };
            var scav = Profile.CharacterData!.ScavData = new() { Encyclopedia = [] };
            Items.Add(NewItem(Rifle, Inventory.Stash!.Value, "hideout"));
            Items.Add(NewItem(receiver, Inventory.Stash.Value, "hideout"));
            var catalogue = await Service.ReadCatalogue(Session, null, default);
            Assert.That(Pmc.Encyclopedia[factoryPart], Is.True);
            Assert.That(scav.Encyclopedia[factoryPart], Is.False);
            Assert.That(Pmc.Encyclopedia[receiver], Is.False);
            Assert.That(scav.Encyclopedia[receiver], Is.False);
            Assert.That(catalogue.Examined, Does.Contain(factoryPart.ToString()).And.Contain(receiver.ToString()));
            Assert.That(catalogue.Templates, Does.Not.Contain(receiver.ToString()));
            Assert.That(Pmc.Info!.Experience, Is.Zero);
            scav.Encyclopedia[receiver] = true;
            Service.Observe(Session);
            Assert.That(scav.Encyclopedia[receiver], Is.True);
            Assert.That(Pmc.Encyclopedia.ContainsKey(Ammo), Is.False);
        }
        finally
        {
            Templates.Items[factoryPart] = original;
            Templates.Items.Remove(receiver);
        }
    }

    [Test]
    public async Task SpawnedPacaCarriesDurabilityOnlyOnItsFourPanels()
    {
        const string paca = "5648a7494bdc2d9d488b4583";
        Award(paca);
        var result = await Issue(1, (paca, 1));
        Assert.That(result.Warnings, Is.Empty);
        var added = result.ProfileChanges[Session].Items!.NewItems!;
        var carrier = added.Single(i => i.Template == paca);
        Assert.That(carrier.Upd!.Repairable, Is.Null);
        var panels = added.Where(i => i.ParentId == carrier.Id.ToString()).ToArray();
        Assert.That(panels, Has.Length.EqualTo(4));
        foreach (var panel in panels)
        {
            var hp = Templates.Items[panel.Template].Properties!.MaxDurability;
            Assert.That(hp, Is.Positive);
            Assert.That(panel.Upd!.Repairable!.Durability, Is.EqualTo(hp));
            Assert.That(panel.Upd.Repairable.MaxDurability, Is.EqualTo(hp));
        }
    }

    [TestCase("545cdb794bdc2d3a198b456a")] // 6B43
    [TestCase("5d5d87f786f77427997cfaef")] // A18
    public async Task ArmorIncludesIntegralInsertsAndExcludesEvenUnlockedRemovablePlates(string armor)
    {
        var slots = Templates.Items[armor].Properties!.Slots!;
        var front = slots.Single(s => s.Name == "Front_plate").Properties!.Filters!.Single();
        var plate = front.Plate!.Value.ToString();
        Award(armor, plate);
        var result = await Issue(1, (armor, 1));
        Assert.That(result.Warnings, Is.Empty);
        var added = result.ProfileChanges[Session].Items!.NewItems!;
        var carrier = added.Single(i => i.Template == armor);
        var panels = added.Where(i => i.ParentId == carrier.Id.ToString()).ToArray();
        Assert.That(panels, Is.Not.Empty);
        Assert.That(panels.Select(i => i.SlotId), Is.EquivalentTo(
            slots.Where(s => s.Properties!.Filters!.Any(f => f.Locked == true)).Select(s => s.Name)));
        Assert.That(panels.All(i => !Gear.Eligible(i.Template)), Is.True);
        Assert.That(panels.All(i => i.Upd!.Repairable!.Durability == i.Upd.Repairable.MaxDurability), Is.True);

        var separate = await Issue(2, (plate, 1));
        Assert.That(separate.Warnings, Is.Empty);
        Assert.That(separate.ProfileChanges[Session].Items!.NewItems!.Single().Template.ToString(), Is.EqualTo(plate));
    }

    [Test]
    public void KnownInventorySkipsIndexAllocationAndChecksDirectGrantsOnEveryScan()
    {
        for (int i = 0; i < 300; i++) Items.Add(NewStashItem(Optic, i % 10, i / 10));
        Service.Observe(Session);
        var known = UnlockLedger.Read(Profile);
        Assert.That(known.Templates, Is.EquivalentTo(new[] { Optic }));
        Service.Observe(Session);
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) Service.Observe(Session);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        TestContext.Progress.WriteLine($"100 unchanged 300-item ownership scans allocated {allocated:N0} bytes.");
        Assert.That(allocated, Is.LessThan(100 * 1024), "An unchanged scan should not allocate per inventory item.");
        Assert.That(UnlockLedger.Read(Profile), Is.SameAs(known));

        // A direct grant can replace an existing item without changing the size of the inventory.
        const string otherOptic = "584924ec24597768f12ae244";
        Items[^1] = NewStashItem(otherOptic, 9, 29);
        Service.Observe(Session);
        Assert.That(UnlockLedger.Read(Profile).Templates, Is.EquivalentTo(new[] { Optic, otherOptic }));
    }

    [Test]
    public void PendingMailPartialClaimsRacksAndDiscardingLastCopy()
    {
        var unclaimed = new MongoId();
        var magazine = NewItem(Magazine, unclaimed, "main");
        var optic = NewItem(Optic, unclaimed, "main");
        Items.AddRange([magazine, optic]);
        Service.Observe(Session);
        Assert.That(UnlockLedger.Read(Profile).Templates, Is.Empty);
        var caseItem = NewItem(StashTpl, Inventory.Stash!.Value, "hideout");
        Items.Add(caseItem);
        magazine.ParentId = caseItem.Id;
        Service.Observe(Session);
        Items.Remove(magazine);
        Service.Observe(Session);
        Assert.That(UnlockLedger.Read(Profile).Templates, Is.EquivalentTo(new[] { Magazine }));
        var rack = new MongoId();
        Inventory.HideoutAreaStashes = new() { [((int)HideoutAreas.WeaponStand).ToString()] = rack };
        optic.ParentId = rack;
        Service.Observe(Session);
        Assert.That(UnlockLedger.Read(Profile).Templates, Does.Contain(Optic));
        Assert.That(UnlockLedger.Read(new SptProfile { SptData = new() }).Templates, Is.Empty);
    }

    [Test]
    public async Task CatalogueReadUnlocksPmcEquipmentAndTransferredScavGear()
    {
        var scavEquipment = new MongoId();
        var optic = NewItem(Optic, scavEquipment, "mod_scope");
        Profile.CharacterData!.ScavData = new() { Inventory = new() { Equipment = scavEquipment, Items = [optic] } };
        Items.Add(NewItem(Magazine, Inventory.Equipment!.Value, "TacticalVest"));

        var first = await Service.ReadCatalogue(Session, null, default);
        Assert.That(first.Templates, Is.EquivalentTo(new[] { Magazine }));

        Profile.CharacterData.ScavData.Inventory.Items!.Remove(optic);
        optic.ParentId = Inventory.Stash!.Value;
        Items.Add(optic);
        var second = await Service.ReadCatalogue(Session, null, default);
        Assert.That(second.Templates, Is.EquivalentTo(new[] { Magazine, Optic }));
    }

    [Test]
    public void ProfileSnapshotRoundTripsThroughUnmodifiedSptSerializer()
    {
        Profile.SptData!.GetExtensionData()["unrelated.mod"] = true;
        var earlier = Json.Serialize(Profile);
        Award(Optic);
        var latest = Json.Deserialize<SptProfile>(Json.Serialize(Profile))!;
        Assert.That(UnlockLedger.Read(latest).Templates, Does.Contain(Optic));
        Assert.That(latest.SptData!.GetExtensionData().ContainsKey("unrelated.mod"), Is.True);
        Assert.That(UnlockLedger.Read(Json.Deserialize<SptProfile>(earlier)!).Templates, Is.Empty);
        Assert.That(JsonDocument.Parse(Json.Serialize(Gear.Create(Magazine)[0])!).RootElement.GetRawText(),
            Does.Not.Contain("catalogue"));
    }

    [Test]
    public async Task ReceiptReadRetriesFailedDiskWriteWithoutIssuingTwice()
    {
        Award(Magazine);
        var filename = $"user/profiles/{Session}.json";
        Directory.CreateDirectory(filename);
        try { Assert.CatchAsync(async () => await Issue(1, (Magazine, 1))); }
        finally { Directory.Delete(filename); }
        var recovered = await Service.ReadReceipts(Session, default);
        Assert.That(recovered.Receipt.RootIds, Has.Length.EqualTo(1));
        var saved = Json.DeserializeFromFile<SptProfile>(filename)!;
        Assert.That(UnlockLedger.Read(saved).Receipt.RootIds, Is.EqualTo(recovered.Receipt.RootIds));
        Assert.That((await Issue(1, (Magazine, 1))).ProfileChanges[Session].Items!.NewItems, Is.Empty);
        Assert.That(Items.Count(i => i.Template == Magazine), Is.EqualTo(1));
    }

    [Test]
    public void ModdedReceiverWithNoPresetStaysEarnedAcrossItemModRemoval()
    {
        var tpl = new MongoId();
        var custom = Templates.Items[Rifle] with { Id = tpl };
        Templates.Items.Add(tpl, custom);
        try
        {
            Award(tpl);
            Assert.That(Gear.CanIssue(tpl), Is.False);
            var snapshot = Json.Serialize(Profile);
            Templates.Items.Remove(tpl);
            var absent = new GearDefinitions(Templates, Globals, TradersDb, ItemHelper);
            Assert.That(absent.Eligible(tpl), Is.False);
            Assert.That(absent.IsWeapon(tpl), Is.False);
            Assert.That(UnlockLedger.Read(Json.Deserialize<SptProfile>(snapshot)!).Templates, Does.Contain(tpl.ToString()));
            Templates.Items.Add(tpl, custom);
            Assert.That(new GearDefinitions(Templates, Globals, TradersDb, ItemHelper).Eligible(tpl), Is.True);
        }
        finally { Templates.Items.Remove(tpl); }
    }
}
