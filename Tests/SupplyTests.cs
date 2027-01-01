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
    public async Task TargetedStashGrantUsesClickedCellAndReplaysOnlyTheSameTarget()
    {
        Award(Salewa);
        var target = new SupplyTarget(Inventory.Stash!.Value.ToString(), "hideout", 6, 18);
        var line = new SpawnLine { TemplateId = Salewa, Quantity = 1, Target = target };
        using var request = JsonDocument.Parse(GearProtocol.SpawnCommand(1, [line]));
        var stock = Callbacks(new SpawnRouter(Service));
        var first = await Send(stock, request.RootElement);
        Assert.That(first.Warnings, Is.Empty);
        var kit = first.ProfileChanges[Session].Items!.NewItems!.Single();
        var location = (ItemLocation)kit.Location!.Value.Value;
        Assert.That((location.X, location.Y, location.R), Is.EqualTo((6, 18, ItemRotation.Horizontal)));
        Assert.That(kit.Upd!.MedKit!.HpResource, Is.EqualTo(Templates.Items[Salewa].Properties!.MaxHpResource));
        Assert.That(UnlockLedger.Read(Profile).Receipt.Lines.Single().Target, Is.EqualTo(target));
        var saved = Json.DeserializeFromFile<SptProfile>($"user/profiles/{Session}.json")!;
        Assert.That(UnlockLedger.Read(saved).Receipt.Lines.Single().Target, Is.EqualTo(target));
        var replay = await Send(stock, request.RootElement);
        Assert.That(replay.ProfileChanges[Session].Items!.NewItems, Is.Empty);
        line.Target = target with { X = 5 };
        Assert.That((await Issue(new SpawnRequest { Sequence = 1, Lines = [line] })).Warnings, Is.Not.Empty);
        Assert.That(Items.Count(i => i.Template == Salewa), Is.EqualTo(1));
    }

    [Test]
    public async Task LargeSupplyFitsSelectedRigPocketEvenWithFullStashAndOccupiedSibling()
    {
        Award(Salewa);
        ResizeStash(1, 1);
        var rig = NewItem(ItemTpl.CHESTRIG_SCAV_VEST, Inventory.Equipment!.Value, "TacticalVest");
        var sibling = NewItem(Salewa, rig.Id, "2") with { Location = new ItemLocationOrIndex(new ItemLocation { X = 0, Y = 0 }) };
        Items.AddRange([NewStashItem(Grenade, 0, 0), rig, sibling]);
        var line = new SpawnLine { TemplateId = Salewa, Quantity = 1, Target = new(rig.Id, "3", 0, 1) };
        var response = await Issue(new SpawnRequest { Sequence = 1, Lines = [line] });
        Assert.That(response.Warnings, Is.Empty);
        var added = response.ProfileChanges[Session].Items!.NewItems!.Single();
        Assert.That((added.ParentId, added.SlotId), Is.EqualTo((rig.Id.ToString(), "3")));
        var position = (ItemLocation)added.Location!.Value.Value;
        Assert.That((position.X, position.Y), Is.EqualTo((0, 0)));
        Assert.That(sibling.SlotId, Is.EqualTo("2"));
    }

    [Test]
    public async Task OversizedSupplyRejectsEvenWithStashSpaceAndNextClickCanReuseSequence()
    {
        Award(Salewa);
        var rig = NewItem(ItemTpl.CHESTRIG_SCAV_VEST, Inventory.Equipment!.Value, "TacticalVest");
        Items.Add(rig);
        var line = new SpawnLine { TemplateId = Salewa, Quantity = 1, Target = new(rig.Id, "1", 0, 0) };
        var stock = Callbacks(new SpawnRouter(Service));
        using var request = JsonDocument.Parse(GearProtocol.SpawnCommand(1, [line]));
        var response = await Send(stock, request.RootElement);
        var error = response.Warnings!.Single();
        Assert.That(error.Code, Is.EqualTo(BackendErrorCodes.NotEnoughSpace));
        Assert.That(error.ErrorMessage, Is.EqualTo("Not enough space in the selected grid."));
        Assert.That(Items.Any(i => i.Template == Salewa), Is.False);
        Assert.That(UnlockLedger.Read(Profile).Receipt.Sequence, Is.Zero);

        line.Target = new(rig.Id, "2", 0, 0);
        var retry = await Issue(new SpawnRequest { Sequence = 1, Lines = [line] });
        Assert.That(retry.Warnings, Is.Empty);
        Assert.That(Items.Single(i => i.Template == Salewa).ParentId, Is.EqualTo(rig.Id.ToString()));
    }

    [Test]
    public async Task FullTargetedStashRejectsWithoutChangingInventory()
    {
        Award(Grenade);
        ResizeStash(1, 1);
        Items.Add(NewStashItem(Grenade, 0, 0));
        var target = new SupplyTarget(Inventory.Stash!.Value.ToString(), "hideout", 0, 0);
        var before = Json.Serialize(Items);
        var response = await Issue(new SpawnRequest { Sequence = 1, Lines = [new() { TemplateId = Grenade, Quantity = 1, Target = target }] });
        Assert.That(response.Warnings!.Single().Code, Is.EqualTo(BackendErrorCodes.NotEnoughSpace));
        Assert.That(Json.Serialize(Items), Is.EqualTo(before));
        Assert.That(UnlockLedger.Read(Profile).Receipt.Sequence, Is.Zero);
    }

    [Test]
    public void GridSearchPrefersTheClickThenCoverageThenNearbySpaceInEitherOrientation()
    {
        var map = new int[4, 5];
        var rotated = SupplyPlacement.Find(map, 1, 2, 2, 3)!;
        Assert.That((rotated.X, rotated.Y, rotated.R), Is.EqualTo((2, 3, ItemRotation.Vertical)));
        var corner = SupplyPlacement.Find(map, 2, 2, 4, 3)!;
        Assert.That((corner.X, corner.Y), Is.EqualTo((3, 2)));
        map[2, 3] = 1;
        var nearby = SupplyPlacement.Find(map, 2, 2, 4, 3)!;
        Assert.That((nearby.X, nearby.Y), Is.EqualTo((3, 0)).Or.EqualTo((1, 2)));
        int[,] onlyRotated = { { 1, 0, 1 }, { 1, 1, 1 }, { 0, 0, 0 } };
        var last = SupplyPlacement.Find(onlyRotated, 1, 3, 1, 0)!;
        Assert.That((last.X, last.Y, last.R), Is.EqualTo((0, 2, ItemRotation.Vertical)));
        Assert.That(SupplyPlacement.Find(onlyRotated, 2, 2, 1, 0), Is.Null);
    }

    [Test]
    public void AllThreeByThreeLayoutsFindTheNearestAvailableFootprint()
    {
        var map = new int[3, 3];
        for (int mask = 0; mask < 512; mask++)
        {
            for (int i = 0; i < 9; i++) map[i / 3, i % 3] = (mask >> i) & 1;
            foreach (var (w, h) in new[] { (1, 2), (1, 3), (2, 2), (2, 3) })
            {
                // Bit masks independently enumerate all legal positions and the cells they cover.
                var footprints = new HashSet<int>();
                foreach (var (width, height) in new[] { (w, h), (h, w) })
                    for (int y = 0; y <= 3 - height; y++)
                        for (int x = 0; x <= 3 - width; x++)
                        {
                            int bits = Footprint(x, y, width, height);
                            if ((mask & bits) == 0) footprints.Add(bits);
                        }
                for (int click = 0; click < 9; click++)
                {
                    if ((mask & (1 << click)) != 0) continue;
                    var result = SupplyPlacement.Find(map, w, h, click % 3, click / 3);
                    if (result == null && footprints.Count == 0) continue;
                    Assert.That(result, Is.Not.Null);
                    var rotated = result!.R == ItemRotation.Vertical;
                    int placed = Footprint(result.X!.Value, result.Y!.Value, rotated ? h : w, rotated ? w : h);
                    Assert.That(footprints, Does.Contain(placed));
                    // Measure against each occupied cell instead of the production rectangle calculation.
                    (int Distance, int Corner) Score(int bits)
                    {
                        int nearest = int.MaxValue, corner = int.MaxValue;
                        for (int cell = 0; cell < 9; cell++)
                        {
                            if ((bits & (1 << cell)) == 0) continue;
                            int distance = Math.Abs(cell % 3 - click % 3) + Math.Abs(cell / 3 - click / 3);
                            if (corner == int.MaxValue) corner = distance;
                            nearest = Math.Min(nearest, distance);
                        }
                        return (nearest, corner);
                    }
                    Assert.That(Score(placed), Is.EqualTo(footprints.Min(Score)));
                }
            }
        }

        static int Footprint(int x, int y, int w, int h)
        {
            int bits = 0;
            for (int row = y; row < y + h; row++) bits |= ((1 << w) - 1) << (row * 3 + x);
            return bits;
        }
    }

    [Test]
    public async Task GridTargetRejectsAmmoGearAndBatchesBeforePlacingAnything()
    {
        Award(Ammo, Magazine, Grenade);
        var target = new SupplyTarget(Inventory.Stash!.Value.ToString(), "hideout", 2, 1);
        SpawnLine AtCell(string template, int count = 1) => new() { TemplateId = template, Quantity = count, Target = target };
        SpawnLine[][] invalid =
        [
            [AtCell(Ammo)], [AtCell(Magazine)], [AtCell(Grenade, 2)],
            [new() { TemplateId = Magazine, Quantity = 1 }, AtCell(Grenade)]
        ];
        foreach (var lines in invalid)
        {
            var response = await Issue(new SpawnRequest { Sequence = 1, Lines = lines });
            Assert.That(response.Warnings!.Single().ErrorMessage, Does.Contain("single consumable"));
            Assert.That(Items, Has.Count.EqualTo(1));
            Assert.That(UnlockLedger.Read(Profile).Receipt.Sequence, Is.Zero);
        }
    }

    [TestCase("restricted")]
    [TestCase("locked")]
    [TestCase("detached")]
    public async Task UnavailableGridsCannotReceiveDirectGrants(string reason)
    {
        Award(Grenade);
        var container = NewStashItem(reason == "restricted" ? ItemTpl.CONTAINER_MEDICINE_CASE : ItemTpl.BACKPACK_DUFFLE_BAG, 0, 0);
        if (reason == "locked") container.Upd = new() { PinLockState = PinLockState.Locked };
        if (reason == "detached") container.ParentId = new MongoId();
        Items.Add(container);
        var line = new SpawnLine { TemplateId = Grenade, Quantity = 1, Target = new(container.Id, "main", 0, 0) };
        var result = await Issue(new SpawnRequest { Sequence = 1, Lines = [line] });
        Assert.That(result.Warnings!.Single().ErrorMessage, Does.Contain("selected grid"));
        Assert.That(result.ProfileChanges[Session].Items!.NewItems, Is.Empty);
        Assert.That(Items.Any(i => i.Template == Grenade), Is.False);
        Assert.That(UnlockLedger.Read(Profile).Receipt.Sequence, Is.Zero);
    }

    [Test]
    public async Task OnlyOwnedRoundsCountAndAChamberCanCompleteTheFifthStack()
    {
        AddFullStacks(Ammo, 4);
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
        AddFullStacks(shell, Settings.UnlockThresholds.AmmoStacks - 1);
        Service.Observe(Session);
        Assert.That(UnlockLedger.Read(Profile).Templates, Does.Not.Contain(shell));
        Items.Add(NewStashItem(shell, 2, 0));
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
        AddFullStacks(Ammo, Settings.UnlockThresholds.AmmoStacks - 1);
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
    public async Task MultiUseMedicineRequiresAllUsesInEachCopy(string template)
    {
        var max = Templates.Items[template].Properties!.MaxHpResource!.Value;
        var partial = NewStashItem(template, 0, 0) with { Upd = new() { MedKit = new() { HpResource = max - 1 } } };
        AddFullStacks(template, Settings.UnlockThresholds.ConsumableStacks - 1);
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
            AddFullStacks(Ammo, Settings.UnlockThresholds.AmmoStacks);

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
        var path = $"{Session}.json";
        File.WriteAllText(path, """{"unlockThresholds":{"ammoStacks":1}}""");
        Settings.Apply(path);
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
    public async Task StackableDrinksRequireTwentyFivePristineUnitsAcrossAnyStacks()
    {
        var original = Templates.Items[Water];
        Templates.Items[Water] = original with { Properties = original.Properties! with { StackMaxSize = 5 } };
        try
        {
            Item Stack(int x, int count) => NewStashItem(Water, x, 0) with { Upd = new() { StackObjectsCount = count } };
            var growing = Stack(3, 1);
            var used = Stack(4, 5);
            used.Upd!.FoodDrink = new() { HpPercent = 59 };
            AddFullStacks(Water, 2);
            Items.AddRange([Stack(0, 5), Stack(1, 4), Stack(2, 4), growing, used, Stack(5, 0)]);
            Service.Observe(Session);
            var before = await Service.ReadCatalogue(Session, null, default);
            Assert.That(before.Templates, Does.Not.Contain(Water));

            growing.Upd!.StackObjectsCount++;
            var after = await Service.ReadCatalogue(Session, before.Revision, default);
            Assert.That(after.Templates, Does.Contain(Water));
            Assert.That(used.Upd.FoodDrink.HpPercent, Is.EqualTo(59));
        }
        finally
        {
            Templates.Items[Water] = original;
        }
    }

    [Test]
    public async Task FifthFullSupplyUnlocksWithoutChangingExistingCopiesDuringDiscovery()
    {
        var med = NewStashItem(Salewa, 0, 0) with { Upd = new() { MedKit = new() { HpResource = 399 } } };
        var drink = NewStashItem(Water, 2, 0) with { Upd = new() { FoodDrink = new() { HpPercent = 59 } } };
        Items.AddRange([med, drink]);
        AddFullStacks(Grenade, 4, row: 7);
        AddFullStacks(Salewa, 4);
        AddFullStacks(Water, 4, row: 5);
        var before = await Service.ReadCatalogue(Session, null, default);
        Assert.That(before.Templates, Does.Not.Contain(Grenade).And.Not.Contain(Salewa).And.Not.Contain(Water));

        Items.AddRange([NewStashItem(Grenade, 3, 0), NewStashItem(Salewa, 5, 0), NewStashItem(Water, 6, 0) with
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

    [TestCase(false)]
    [TestCase(true)]
    public async Task SpareMagazinesPreserveUnlockedStacksInLoadOrder(bool includeLocked)
    {
        Award(Magazine, Ammo, Tracer);
        var mag = NewStashItem(Magazine, 0, 0);
        Item Stack(string template, int position, int count) => NewItem(template, mag.Id, "cartridges") with
        {
            Location = new ItemLocationOrIndex(position), Upd = new() { StackObjectsCount = count, SpawnedInSession = true }
        };
        // Inventory order differs from cartridge order. Locked stacks leave both a leading and an internal gap.
        Items.AddRange([mag, Stack(Tracer, includeLocked ? 3 : 1, 2), Stack(Ammo, includeLocked ? 1 : 0, 18)]);
        if (includeLocked) Items.AddRange([Stack(ItemTpl.AMMO_545X39_BS, 0, 3), Stack(ItemTpl.AMMO_545X39_BP, 2, 1)]);
        string? SourceLoad() => Json.Serialize(Items.Where(i => i.ParentId == mag.Id.ToString()).ToList());
        var original = SourceLoad();
        Assert.That(original, Is.Not.Null);
        var request = new SpawnRequest { Sequence = 1, Lines = [new() { TemplateId = Magazine, Quantity = 2, CopyLoadFrom = mag.Id }] };
        Assert.That((await Issue(request)).Warnings, Is.Empty);
        Assert.That(SourceLoad(), Is.EqualTo(original));
        var receipt = UnlockLedger.Read(Profile).Receipt;
        Assert.That(receipt.RootIds, Has.Length.EqualTo(2));
        foreach (var id in receipt.RootIds)
        {
            var load = Items.Where(i => i.ParentId == id).OrderBy(i => i.Location?.Value is int index ? index : -1).ToList();
            Assert.That(load.Select(i => i.Location?.Value), Is.EqualTo(new[] { 0, 1 }));
            Assert.That(load.Select(i => i.Template.ToString()), Is.EqualTo(new[] { Ammo, Tracer }));
            Assert.That(load.Select(i => i.Upd!.StackObjectsCount), Is.EqualTo(new[] { 18d, 2d }));
            // SPT strips the FiR field entirely for ammunition, even with FiR grants enabled.
            Assert.That(load.All(i => i.Upd!.SpawnedInSession == null), Is.True);
        }
        Assert.That((await Issue(1, (Magazine, 2))).Warnings, Is.Not.Empty);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task EmptyOrFullyLockedLoadsGiveEmptySpares(bool loaded)
    {
        Award(Magazine);
        var mag = NewStashItem(Magazine, 0, 0);
        Items.Add(mag);
        if (loaded) Items.Add(NewItem(Tracer, mag.Id, "cartridges"));
        var request = new SpawnRequest { Sequence = 1, Lines = [new() { TemplateId = Magazine, Quantity = 2, CopyLoadFrom = mag.Id }] };
        var response = await Issue(request);
        Assert.That(response.Warnings, Is.Empty);
        var additions = response.ProfileChanges[Session].Items!.NewItems!;
        Assert.That(additions.Select(i => i.Template.ToString()), Is.EqualTo(new[] { Magazine, Magazine }));
        Assert.That(Items.Count(i => i.ParentId == mag.Id.ToString()), Is.EqualTo(loaded ? 1 : 0));
    }

    [Test]
    public async Task ModdedCartridgeSlotsAreCompactedIndependently()
    {
        var original = Templates.Items[Magazine];
        var slot = original.Properties!.Cartridges!.First();
        Templates.Items[Magazine] = original with { Properties = original.Properties with
            { Cartridges = [slot with { Name = "left" }, slot with { Name = "right" }] } };
        try
        {
            Award(Magazine, Ammo, Tracer);
            var mag = NewStashItem(Magazine, 0, 0);
            Item Stack(string tpl, string name, int index) =>
                NewItem(tpl, mag.Id, name) with { Location = new ItemLocationOrIndex(index) };
            Items.AddRange([mag, Stack(Tracer, "left", 2), Stack(Ammo, "right", 1), Stack(Ammo, "left", 1),
                Stack(ItemTpl.AMMO_545X39_BP, "left", 0), Stack(ItemTpl.AMMO_545X39_BP, "right", 0)]);
            var request = new SpawnRequest { Sequence = 1, Lines = [new() { TemplateId = Magazine, Quantity = 1, CopyLoadFrom = mag.Id }] };
            var result = await Issue(request);
            Assert.That(result.Warnings, Is.Empty);
            var added = result.ProfileChanges[Session].Items!.NewItems!;
            var copy = added.Single(i => i.Template == Magazine);
            Assert.That(added.Where(i => i.ParentId == copy.Id.ToString())
                .Select(i => (i.SlotId, i.Template.ToString(), i.Location?.Value)),
                Is.EquivalentTo(new[] { ("left", Ammo, 0), ("left", Tracer, 1), ("right", Ammo, 0) }));
        }
        finally { Templates.Items[Magazine] = original; }
    }

    [Test]
    public async Task CylinderCopiesKeepPhysicalChambers()
    {
        const string cylinder = "624c3074dbbd335e8e6becf3", round = "56d59d3ad2720bdb418b4577";
        Award(cylinder, round);
        var mag = NewStashItem(cylinder, 0, 0);
        Items.AddRange([mag, NewItem(round, mag.Id, "camora_002")]);
        var result = await Issue(new SpawnRequest { Sequence = 1, Lines = [new() { TemplateId = cylinder, Quantity = 1, CopyLoadFrom = mag.Id }] });
        Assert.That(result.Warnings, Is.Empty);
        var stack = result.ProfileChanges[Session].Items!.NewItems!.Single(i => i.Template == round);
        Assert.That(stack.SlotId, Is.EqualTo("camora_002"));
        Assert.That(stack.Location, Is.Null);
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
