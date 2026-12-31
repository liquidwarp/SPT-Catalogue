using Comfort.Common;
using EFT;
using EFT.Communications;
using EFT.InventoryLogic;
using Liquidwarp.Catalogue.Client;
using NUnit.Framework;

namespace Liquidwarp.Catalogue.Tests;

[NonParallelizable]
public sealed class SupplyActionTests
{
    private SupplyInventory _inventory = null!;
    private TaskCompletionSource<List<Item>?> _delivery = null!;
    private readonly List<SpawnLine> _requests = [];

    [SetUp]
    public void OpenInventory()
    {
        GearClient.Inventory = _inventory = new();
        _inventory.Stash.AddGrid();
        _delivery = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _requests.Clear();
        GearClient.OnSpawn = line =>
        {
            _requests.Add(line);
            return _delivery.Task;
        };
    }

    [TearDown]
    public void CloseInventory()
    {
        GearClient.Inventory = null;
        GearClient.OnSpawn = null!;
        GearClient.Warning = null;
        GearClient.Unlocked.Clear();
        GearClient.OutOfRaid = true;
        GearClient._revision = 0;
        PreviewRows.Previews.Clear();
        Singleton<ItemFactory>.Instance.ItemTemplates.Clear();
        NotificationManager.LastMessage = null;
    }

    private Ammo Stack(int count) => new("ball", count)
    {
        Owner = _inventory, CurrentAddress = _inventory.Stash.Grid.CreateItemAddress(new(0, 0, ItemRotation.Horizontal))
    };

    [Test]
    public void MenuExcludesGearLockedItemsAndMissingTemplates()
    {
        var templates = Singleton<ItemFactory>.Instance.ItemTemplates;
        templates.Add("round", new AmmoTemplate());
        templates.Add("medicine", new MedKitTemplate());
        templates.Add("food", new FoodDrinkTemplate());
        templates.Add("grenade", new ThrowWeapTemplate());
        templates.Add("gear", new ItemTemplate("gear"));
        GearClient.Unlocked.UnionWith(["round", "medicine", "grenade", "gear", "removed"]);
        Assert.That(Supplies.Templates().Select(t => t.StringId), Is.EquivalentTo(new[] { "round", "medicine", "grenade" }));
    }

    [Test]
    public void WeaponAmmoUsesChambersThenMagazineThenCaliber()
    {
        var weapon = new Weapon("rifle");
        var ball = Stack(1);
        var tracer = new Ammo("tracer") { Caliber = "other" };
        Assert.That(Ammunition.Compatible(weapon, ball), Is.True);
        Assert.That(Ammunition.Compatible(weapon, tracer), Is.False);
        weapon.Fit("mag", new Magazine { Caliber = "other" });
        Assert.That(Ammunition.Compatible(weapon, ball), Is.False);
        Assert.That(Ammunition.Compatible(weapon, tracer), Is.True);
        weapon.Chambers.Add(new Slot(weapon, "first", null) { Filters = [new(["slug"])] });
        weapon.Chambers.Add(new Slot(weapon, "second", null) { Filters = [new(["ball"])] });
        Assert.That(Ammunition.Compatible(weapon, ball), Is.True);
        Assert.That(Ammunition.Compatible(weapon, tracer), Is.False);
    }

    [Test]
    public async Task FullLockedIncompatibleAndForeignMagazinesNeverRequestRounds()
    {
        _delivery.SetResult(null);
        await Ammunition.Fill(new Magazine { Owner = _inventory, Count = 30 }, Stack(1));
        await Ammunition.Fill(new Magazine { Owner = _inventory, PinLockState = EItemPinLockState.Locked }, Stack(1));
        await Ammunition.Fill(new Magazine { Owner = _inventory, Caliber = "other" }, Stack(1));
        await Ammunition.Fill(new Magazine { Owner = new SupplyInventory() }, Stack(1));
        Assert.That(_requests, Is.Empty);
    }

    [Test]
    public async Task FillUsesOnlyDeliveredStacksAndRechecksCapacity()
    {
        var mag = new Magazine { Owner = _inventory, MaxCount = 100, Count = 7 };
        var load = Ammunition.Fill(mag, new Ammo("ball"));
        Assert.That((_requests.Single().TemplateId, _requests.Single().Quantity), Is.EqualTo(("ball", 93)));
        Assert.That(_inventory.Loads, Is.Empty);
        mag.Count += 3;
        var first = Stack(80);
        var second = Stack(13);
        _delivery.SetResult([first, second]);
        await load;
        Assert.That(_inventory.Loads, Is.EqualTo(new[] { (first, 80), (second, 10) }));
        Assert.That(mag.Count, Is.EqualTo(100));
    }

    [TestCase("owner changed")]
    [TestCase("locked")]
    [TestCase("stack locked")]
    [TestCase("stack in ammo case")]
    [TestCase("stack in chamber")]
    [TestCase("stack moved")]
    [TestCase("full")]
    [TestCase("no delivery")]
    public async Task StaleMagazineOrRejectedGrantDoesNotLoad(string reason)
    {
        var mag = new Magazine { Owner = _inventory };
        var load = Ammunition.Fill(mag, new Ammo("ball"));
        if (reason == "owner changed") mag.Owner = null;
        if (reason == "locked") mag.PinLockState = EItemPinLockState.Locked;
        if (reason == "full") mag.Count = mag.MaxCount;
        var stack = Stack(30);
        if (reason == "stack moved") stack.Owner = null;
        if (reason == "stack locked") stack.PinLockState = EItemPinLockState.Locked;
        if (reason == "stack in ammo case")
        {
            var box = new SimpleContainer { Owner = _inventory };
            _inventory.Stash.Grid.Put(box);
            box.AddGrid().Put(stack);
        }
        if (reason == "stack in chamber") new Weapon("rifle") { Owner = _inventory }.Fit("chamber", stack);
        _delivery.SetResult(reason == "no delivery" ? null : [stack]);
        await load;
        Assert.That(_inventory.Loads, Is.Empty);
        if (reason == "locked") Assert.That(GearClient.Warning, Does.Contain("stash"));
    }

    [Test]
    public async Task LoadFailureStopsBeforeTheNextStack()
    {
        var mag = new Magazine { Owner = _inventory, MaxCount = 100 };
        _inventory.Reject = true;
        _delivery.SetResult([Stack(80), Stack(20)]);
        await Ammunition.Fill(mag, new Ammo("ball"));
        Assert.That(_inventory.Loads, Has.Count.EqualTo(1));
        Assert.That(GearClient.Warning, Does.Contain("stash"));
    }

    [Test]
    public async Task RaidStartBlocksMenusAndPendingSupplyActions()
    {
        var cell = Supplies.CellAt(_inventory.Stash.Grid, 0, 0);
        var weapon = new Weapon("rifle") { Owner = _inventory };
        var magazine = new Magazine { Owner = _inventory };
        Assert.That(Supplies.Owned(weapon), Is.True);
        GearClient.OutOfRaid = false;
        _delivery.SetResult(null);
        Assert.That(Supplies.Owned(weapon), Is.False);
        Assert.That(Supplies.Owned(magazine), Is.False);
        SupplyMenu.Present(new(), false, () => Assert.Fail("Opened a supply menu in raid"), () => { });
        await Supplies.Issue("kit", 1, cell, () => true);
        await Supplies.Issue("ball", 240, null, () => true);
        await Ammunition.Fill(magazine, Stack(1));
        Assert.That(_requests, Is.Empty);
    }

    [TestCase("perk")]
    [TestCase("filter")]
    [TestCase("missing preview")]
    public async Task IneligibleContainerShowsErrorWithoutSendingAStashRequest(string reason)
    {
        var grid = new Grid(new CompoundItem("secure"), "main")
        {
            PerkRestricted = reason == "perk", Restricted = reason == "filter"
        };
        if (reason != "missing preview") PreviewRows.Previews["kit"] = new Item("kit");
        _delivery.SetResult(null);
        await Supplies.Issue("kit", 1, Supplies.CellAt(grid, 0, 0), () => true);
        Assert.That(_requests, Is.Empty);
        Assert.That(GearClient.Warning, Does.Contain("cannot accept"));
        Assert.That(NotificationManager.LastMessage, Is.Null);
    }

    [Test]
    public async Task WeaponAmmunitionKeepsOrdinaryStashPlacement()
    {
        _delivery.SetResult([Stack(80), Stack(80), Stack(80)]);
        await Supplies.Issue("ball", 240, null, () => true);
        Assert.That(_requests.Single().Quantity, Is.EqualTo(240));
        Assert.That(_requests.Single().Target, Is.Null);
        Assert.That(NotificationManager.LastMessage, Does.Contain("240"));
    }

    [Test]
    public void CellCoordinatesExcludeBordersAndOccupiedCells()
    {
        var grid = _inventory.Stash.Grid;
        Assert.That(Supplies.CellAt(grid, 0, 0)!.LocationInGrid, Is.EqualTo(new LocationInGrid(0, 0, ItemRotation.Horizontal)));
        Assert.That(Supplies.CellAt(grid, 62.9f, 63)!.LocationInGrid, Is.EqualTo(new LocationInGrid(0, 1, ItemRotation.Horizontal)));
        Assert.That(Supplies.CellAt(grid, 629, 1889)!.LocationInGrid, Is.EqualTo(new LocationInGrid(9, 29, ItemRotation.Horizontal)));
        Assert.That(Supplies.CellAt(grid, -1, 0), Is.Null);
        Assert.That(Supplies.CellAt(grid, 630, 0), Is.Null);
        Assert.That(Supplies.CellAt(grid, 0, 1890), Is.Null);
        grid.Put(new Item("blocker"), 2, 3);
        Assert.That(Supplies.CellAt(grid, 130, 200), Is.Null);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task RequestCapturesOriginalGridAndCell(bool stash)
    {
        var grid = stash ? _inventory.Stash.Grid : new CompoundItem("rig").AddGrid("pocket");
        PreviewRows.Previews["kit"] = new Item("kit");
        var current = true;
        var issue = Supplies.Issue("kit", 1, Supplies.CellAt(grid, 134, 200), () => current);
        Assert.That(_requests.Single().Target, Is.EqualTo(new SupplyTarget(grid.ParentItem.Id, grid.ID, 2, 3)));
        current = false;
        _delivery.SetResult([new Item("kit")]);
        await issue;
        Assert.That(NotificationManager.LastMessage, Is.Null);
    }

    [Test]
    public async Task RejectedGridRequestDoesNotRetryOrReportSuccess()
    {
        var grid = new CompoundItem("rig").AddGrid();
        PreviewRows.Previews["kit"] = new Item("kit");
        _delivery.SetResult(null);
        await Supplies.Issue("kit", 1, Supplies.CellAt(grid, 0, 0), () => true);
        Assert.That(_requests.Single().Target, Is.Not.Null);
        Assert.That(NotificationManager.LastMessage, Is.Null);
    }
}
