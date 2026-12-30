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
        GearClient._revision = 0;
        PreviewRows.Previews.Clear();
        Singleton<ItemFactory>.Instance.ItemTemplates.Clear();
        NotificationManager.LastMessage = null;
    }

    private Ammo Stack(int count) => new("ball", count)
    {
        Owner = _inventory, CurrentAddress = new GridItemAddress(_inventory.Stash.Grid)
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
    public async Task StashDeliveryReportsTheRoundTotalWithoutMovingStacks()
    {
        _delivery.SetResult([Stack(80), Stack(80), Stack(80)]);
        await Supplies.Issue("ball", 240, _inventory.Stash.Grid, () => true);
        Assert.That(_requests.Single().Quantity, Is.EqualTo(240));
        Assert.That(_inventory.Moves, Is.Empty);
        Assert.That(NotificationManager.LastMessage, Does.Contain("240"));
    }

    [Test]
    public async Task FullGridRejectsBeforeSpawning()
    {
        PreviewRows.Previews["ball"] = new Ammo("ball");
        var full = new Grid(new CompoundItem("rig"), "main") { Capacity = 0 };
        _delivery.SetResult(null);
        await Supplies.Issue("ball", 240, full, () => true);
        Assert.That(_requests, Is.Empty);
        Assert.That(GearClient.Warning, Does.Contain("space"));
    }

    [Test]
    public async Task ClosingGridDuringDeliveryLeavesEverythingInStash()
    {
        PreviewRows.Previews["ball"] = new Ammo("ball");
        var grid = new CompoundItem("rig").AddGrid();
        var current = true;
        var issue = Supplies.Issue("ball", 240, grid, () => current);
        Assert.That(_requests.Single().Quantity, Is.EqualTo(240));
        current = false;
        _delivery.SetResult([Stack(80), Stack(80), Stack(80)]);
        await issue;
        Assert.That(_inventory.Moves, Is.Empty);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task ContainerStopsAtFirstFailedMoveOrFullGrid(bool reject)
    {
        PreviewRows.Previews["ball"] = new Ammo("ball");
        var grid = new Grid(new CompoundItem("rig"), "main") { Capacity = 2 };
        var first = Stack(80);
        var second = Stack(80);
        _delivery.SetResult([first, second, Stack(80)]);
        _inventory.Reject = reject;
        await Supplies.Issue("ball", 240, grid, () => true);
        Assert.That(_requests, Has.Count.EqualTo(1));
        Assert.That(_inventory.Moves, Has.Count.EqualTo(reject ? 1 : 2));
        Assert.That(grid.Items, Is.EqualTo(reject ? Array.Empty<Item>() : new Item[] { first, second }));
        Assert.That(GearClient.Warning, Does.Contain("stash"));
    }
}
