using EFT.InventoryLogic;
using EFT.UI;
using Liquidwarp.Catalogue.Client;
using NUnit.Framework;
using static EFT.InventoryLogic.EEditBuildItemAvailability;

namespace Liquidwarp.Catalogue.Tests;

[NonParallelizable]
public sealed class EquipmentPresetTests
{
    private readonly Stash _stash = new();
    private readonly SortingTable _table = new();

    [TearDown]
    public void Reset()
    {
        PresetItems.NewBodies = null;
        GearClient.ApplyCategories(new());
        GearClient.Unlocked.Clear();
        PreviewRows.Previews.Clear();
        _stash.Containers.Clear();
        _table.Containers.Clear();
    }

    private static void UnlockPreview(Item preview)
    {
        GearClient.Unlocked.Add(preview.TemplateId);
        PreviewRows.Previews.Add(preview.TemplateId, preview);
    }

    private static Weapon Shotgun(string grip)
    {
        var gun = new Weapon("mossberg");
        gun.Fit("forestock", new Mod(grip));
        gun.Fit("stock", new Mod("factory-stock"));
        return gun;
    }

    [Test]
    public void PresetMatchingLeavesDisabledEntriesToEftEvenInMixedLoadouts()
    {
        const string weapon = "000000000000000000000001", ammo = "000000000000000000000002";
        var gun = new Weapon(weapon)
        {
            Template = new WeaponTemplate(weapon, "shotgun") { Parent = new ItemTemplate("5422acb9af1c889c16000029") }
        };
        var round = new Ammo(ammo) { Template = new ItemTemplate(ammo) { Parent = new ItemTemplate(GearCategories.Ammo) } };
        gun.Fit("chamber", round);
        Assert.That(PresetItems.ShouldMatch(gun, _stash), Is.True);
        Assert.That(PresetItems.ShouldMatch(gun, new InventoryEquipment()), Is.False);

        GearClient.ApplyCategories(new() { Gear = false });
        Assert.That(PresetItems.ShouldMatch(gun, _stash), Is.False);
        Assert.That(PresetItems.ShouldMatch(round, _stash), Is.True);
        GearClient.ApplyCategories(new() { Ammunition = false });
        Assert.That(PresetItems.ShouldMatch(gun, _stash), Is.True);
        Assert.That(PresetItems.ShouldMatch(round, _stash), Is.False);
        GearClient.ApplyCategories(new() { Gear = false, Ammunition = false, Consumables = false });
        Assert.That(PresetItems.ShouldMatch(gun, _stash), Is.False);
        Assert.That(PresetItems.ShouldMatch(round, _stash), Is.False);
    }

    [Test]
    public void PresetSearchSelectsTheMatchingMossbergWithoutStrippingTheOther()
    {
        var original = Shotgun("factory");
        var custom = Shotgun("magpul");
        var grid = _stash.AddGrid();
        grid.Put(original);
        grid.Put(custom, 1);
        var factoryParts = original.Slots.Select(s => s.ContainedItem).ToArray();
        var customParts = custom.Slots.Select(s => s.ContainedItem).ToArray();
        foreach (var (plan, expected) in new[] { (Shotgun("factory"), original), (Shotgun("magpul"), custom) })
        {
            var matches = PresetItems.Candidates(plan, [custom, original], _stash, _table);
            Assert.That(matches.Single(), Is.SameAs(expected));
        }
        Assert.That(original.Slots.Select(s => s.ContainedItem), Is.EqualTo(factoryParts));
        Assert.That(custom.Slots.Select(s => s.ContainedItem), Is.EqualTo(customParts));
    }

    [Test]
    public void ChamberWildcardIsDirectionalAndDoesNotApplyToOrdinarySlots()
    {
        static Weapon Rifle(string? ammo, bool chamber = true)
        {
            var gun = new Weapon("rifle");
            var slot = gun.Fit("round", ammo == null ? null : new Ammo(ammo));
            if (chamber) gun.Chambers.Add(slot);
            return gun;
        }
        var loaded = Rifle("ball");
        var round = loaded.Chambers[0].ContainedItem;
        Assert.That(PresetItems.SameBuild(Rifle(null), loaded), Is.True);
        Assert.That(PresetItems.SameBuild(Rifle("ball"), loaded), Is.True);
        Assert.That(PresetItems.SameBuild(Rifle("tracer"), loaded), Is.False);
        Assert.That(PresetItems.SameBuild(loaded, Rifle(null)), Is.False);
        Assert.That(PresetItems.SameBuild(Rifle(null, false), loaded), Is.False);
        Assert.That(loaded.Chambers[0].ContainedItem, Is.SameAs(round));

        var preview = Rifle(null);
        UnlockPreview(preview);
        var slot = new InventoryEquipment().Fit("primary", null);
        Assert.That(PreviewRows.Equipment([loaded], slot), Is.EqualTo(new Item[] { loaded, preview }));
        Assert.That(PreviewRows.Equipment([], new InventoryEquipment().Fit("primary", loaded)), Is.Empty);
    }

    [Test]
    public void ChamberedLauncherCoversPreviewOnlyWhenLooseOrFittedToTheSelectedSlot()
    {
        var preview = new Launcher();
        preview.Chambers.Add(preview.Fit("chamber", null));
        UnlockPreview(preview);
        var loaded = new Launcher();
        loaded.Chambers.Add(loaded.Fit("chamber", new Ammo("grenade")));
        var selected = new Weapon("selected").Fit("launcher", null);
        var spare = new Weapon("spare");
        var fitted = spare.Fit("launcher", loaded);
        var grid = _stash.AddGrid();
        grid.Put(spare);
        Assert.That(PreviewRows.MissingMods([loaded], selected, _stash, false).Single(), Is.SameAs(preview));
        Assert.That(PreviewRows.MissingMods([], fitted, _stash, false), Is.Empty);
        var loose = new Launcher();
        loose.Chambers.Add(loose.Fit("chamber", new Ammo("grenade")));
        grid.Put(loose, 1);
        Assert.That(PreviewRows.MissingMods([loose], selected, _stash, false), Is.Empty);
    }

    [TestCase(85, 100, true)]
    [TestCase(85, 85, true)]
    [TestCase(100, 100, false)]
    public void FreshPlateAvailabilityDependsOnBothDurabilityValues(int current, int max, bool offer)
    {
        UnlockPreview(new ArmorPlate(100, 100));
        var fitted = new CompoundItem("carrier").Fit("front", new ArmorPlate(current, max));
        Assert.That(PreviewRows.MissingMods([], fitted, _stash, false).Any(), Is.EqualTo(offer));
        Assert.That(PreviewRows.Equipment([], fitted), Is.Empty);
        var fresh = new ArmorPlate(100, 100);
        _stash.AddGrid().Put(fresh);
        Assert.That(PreviewRows.MissingMods([fresh], fitted, _stash, false), Is.Empty);
    }

    private static Magazine Load(params Item[] rounds)
    {
        var magazine = new Magazine();
        magazine.Containers.Add(new StackSlot(magazine, rounds));
        return magazine;
    }

    [Test]
    public void MagazineComparisonPreservesOrderAndQuantityAcrossSplitStacks()
    {
        var plan = Load(new Ammo("ball", 3), new Ammo("tracer"));
        Assert.That(PresetItems.SameBuild(plan, Load(new Ammo("ball"), new Ammo("ball", 2), new Ammo("tracer"))), Is.True);
        Assert.That(PresetItems.SameBuild(plan, Load(new Ammo("tracer"), new Ammo("ball", 3))), Is.False);
        Assert.That(PresetItems.SameBuild(plan, Load(new Ammo("ball", 2), new Ammo("tracer"))), Is.False);
        Assert.That(PresetItems.SameBuild(plan, Load(new Ammo("ball", 3), new Ammo("tracer", 2))), Is.False);
        Assert.That(PresetItems.SameBuild(Load(), plan), Is.False);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void ModdingKeepsOneEmptyMagazineButEditBuildGroupsByTemplate(bool loaded)
    {
        var empty = Load();
        UnlockPreview(empty);
        var slot = new Weapon("rifle").Fit("mag", loaded ? Load(new Ammo("ball")) : Load());
        var spare = Load();
        _stash.AddGrid().Put(spare);
        Assert.That(PreviewRows.MissingMods([spare], slot, _stash, false).Single(), Is.SameAs(empty));
        Assert.That(PreviewRows.MissingMods([], slot, _stash, true), Is.Empty);
    }

    [Test]
    public void PackedRigRequiresMatchingPlateSlotsGridPositionRotationAndContents()
    {
        static CompoundItem Rig(bool reverse = false, int x = 0, bool rotated = false, int count = 2)
        {
            var rig = new CompoundItem("rig");
            rig.Fit("front", new Mod(reverse ? "steel" : "ceramic"));
            rig.Fit("back", new Mod(reverse ? "ceramic" : "steel"));
            rig.AddGrid().Put(Load(new Ammo("ball", count)), x, 1, rotated);
            return rig;
        }
        var plan = Rig();
        Assert.That(PresetItems.SameBuild(plan, Rig()), Is.True);
        Assert.That(PresetItems.SameBuild(plan, Rig(reverse: true)), Is.False);
        Assert.That(PresetItems.SameBuild(plan, Rig(x: 1)), Is.False);
        Assert.That(PresetItems.SameBuild(plan, Rig(rotated: true)), Is.False);
        Assert.That(PresetItems.SameBuild(plan, Rig(count: 1)), Is.False);
    }

    [Test]
    public void PartialEquipSkipsTheEntireIncompleteRigUntilAmmoIsAvailable()
    {
        var plan = new InventoryEquipment();
        var rig = new CompoundItem("rig");
        plan.Fit("chest", rig);
        var plate = new Mod("plate");
        rig.Fit("front", plate);
        var ammo = new Ammo("locked");
        rig.AddGrid().Put(ammo);
        var pack = new CompoundItem("pack");
        plan.Fit("back", pack);
        GearClient.Unlocked.UnionWith(["rig", "plate", "pack"]);
        Assert.That(PresetItems.Supplies(plan, [rig, plate, ammo, pack]), Is.EqualTo(new Item[] { pack }));
        Assert.That(PresetItems.Supplies(plan, [rig, plate, pack]), Is.EqualTo(new Item[] { rig, plate, pack }));
    }

    [Test]
    public void PartialEquipSuppliesWholeRigWithUnlockedRoundsAndMedicine()
    {
        var plan = new InventoryEquipment();
        var rig = new CompoundItem("rig");
        plan.Fit("chest", rig);
        var ammo = new Ammo("ball", 23);
        var med = new Item("med");
        var grid = rig.AddGrid();
        grid.Put(ammo);
        grid.Put(med, 1);
        GearClient.Unlocked.UnionWith(["rig", "ball"]);
        Assert.That(PresetItems.Supplies(plan, [rig, ammo, med]), Is.Empty);
        GearClient.Unlocked.Add("med");
        var supplies = PresetItems.Supplies(plan, [rig, ammo, med]);
        var lines = GearProtocol.PresetSupplies(supplies.Select(i => (i.StringTemplateId, i.StackObjectsCount, false)),
            GearClient.Unlocked);
        Assert.That(lines.Select(l => (l.TemplateId, l.Quantity)), Is.EqualTo(new[] { ("ball", 23), ("med", 1), ("rig", 1) }));
    }

    [Test]
    public void IdenticalNewBodiesAreReservedForTheirOwnPresetEntries()
    {
        var first = Shotgun("factory");
        var second = Shotgun("magpul");
        var a = new Weapon("mossberg");
        var b = new Weapon("mossberg");
        var grid = _stash.AddGrid();
        grid.Put(a);
        grid.Put(b, 1);
        Assert.That(PresetItems.Candidates(first, [a, b], _stash, _table), Is.Empty);
        PresetItems.NewBodies = PresetItems.AssignBodies([first, second], [a, b]);
        Assert.That(PresetItems.Candidates(first, [b, a], _stash, _table).Single(), Is.SameAs(a));
        Assert.That(PresetItems.Candidates(second, [a, b], _stash, _table).Single(), Is.SameAs(b));
        Assert.That(PresetItems.Candidates(Shotgun("factory"), [a, b], _stash, _table), Is.Empty);
    }

    [Test]
    public void LooseSuppliesIncludeStorageCasesAndSortingTableButExcludePackedGear()
    {
        var box = new SimpleContainer();
        var rig = new CompoundItem("rig");
        var grid = _stash.AddGrid();
        grid.Put(box);
        grid.Put(rig, 1);
        var stored = new Mod("optic");
        var packed = new Mod("optic");
        var sorted = new Mod("optic");
        box.AddGrid().Put(stored);
        rig.AddGrid().Put(packed);
        _table.AddGrid().Put(sorted);
        Assert.That(PresetItems.Candidates(new Mod("optic"), [stored, packed, sorted], _stash, _table),
            Is.EqualTo(new Item[] { stored, sorted }));
    }

    [Test]
    public void EditBuildUsesOnlyChildrenOfTheSelectedLooseMount()
    {
        static Mod Mount(bool equipped)
        {
            var mount = new Mod("mount");
            mount.Fit("top", equipped ? new Mod("optic") : null);
            return mount;
        }
        var plan = new Weapon("rifle");
        plan.Fit("rail", Mount(true));
        plan.Fit("side", new Mod("optic"));
        var full = Mount(true);
        var spare = Mount(true);
        var empty = Mount(false);
        var grid = _stash.AddGrid();
        grid.Put(full);
        grid.Put(spare, 1);
        grid.Put(empty, 2);
        var body = new Weapon("rifle");
        var selected = new BuildSupplies(new EditBuildScreen(body, full, spare), body);
        var unused = new BuildSupplies(new EditBuildScreen(body, empty, spare), body);
        Assert.That(selected.Missing(plan).Select(m => m.TemplateId), Is.EqualTo(new[] { "optic" }));
        Assert.That(unused.Missing(plan).Select(m => m.TemplateId), Is.EqualTo(new[] { "optic", "optic" }));
    }

    [Test]
    public void EditBuildCartsReserveOneCopyAndDistinguishTraderLockedAndUnlockedParts()
    {
        var plan = new Weapon("rifle");
        var first = plan.Fit("first", new Mod("rail"));
        var second = plan.Fit("second", new Mod("rail"));
        var spare = new Mod("rail");
        _stash.AddGrid().Put(spare);
        var screen = new EditBuildScreen(new Weapon("rifle"), spare);
        var batch = new EditBuildCarts.Batch(screen, plan);
        Assert.That(batch.Availability(second, spare), Is.EqualTo(InInventory));
        Assert.That(batch.Availability(first, spare), Is.EqualTo(NotAvailable));
        screen.TraderStock.Add("rail");
        Assert.That(batch.Availability(first, spare), Is.EqualTo(AvailableFromMerchants));
        GearClient.Unlocked.Add("rail");
        Assert.That(batch.Availability(first, spare), Is.EqualTo(InInventory));
    }

    [Test]
    public void StandaloneBuildRequestsItsOwnSlotTreeAndOmitsDescendantsOfLockedMounts()
    {
        var plan = new Weapon("rifle");
        var mount = new Mod("mount");
        mount.Fit("top", new Mod("optic"));
        plan.Fit("rail", mount);
        GearClient.Unlocked.UnionWith(["rifle", "optic"]);
        var owned = new Weapon("rifle");
        Assert.That(StandaloneBuild.CanSupplyBody(new EditBuildScreen(null, owned), plan), Is.True);
        Assert.That(StandaloneBuild.CanSupplyBody(new EditBuildScreen(owned), plan), Is.False);
        var partial = StandaloneBuild.Prepare(plan, out var locked);
        Assert.That(locked.Single(), Is.SameAs(mount));
        Assert.That(partial.BuildParts, Has.Length.EqualTo(1));
        GearClient.Unlocked.Add("mount");
        var complete = StandaloneBuild.Prepare(plan, out locked);
        Assert.That(locked, Is.Empty);
        Assert.That(complete.BuildParts!.Select(p => (p.TemplateId, p.ParentIndex, p.SlotId)),
            Is.EqualTo(new[] { ("rifle", -1, (string?)null), ("mount", 0, "rail"), ("optic", 1, "top") }));
    }
}
