using System.Text.Json;
using EFT.InventoryLogic;
using Liquidwarp.Catalogue.Client;
using NUnit.Framework;
using Category = Liquidwarp.Catalogue.Client.SupplyMenu.Category;
using ItemTpl = SPTarkov.Server.Core.Models.Enums.ItemTpl;

namespace Liquidwarp.Catalogue.Tests;

public sealed class ClientDecisionTests
{
    [TestCase(1, 1)]
    [TestCase(12, 12)]
    [TestCase(13, 7, 6)]
    [TestCase(16, 8, 8)]
    [TestCase(21, 11, 10)]
    [TestCase(22, 11, 11)]
    [TestCase(24, 12, 12)]
    [TestCase(25, 9, 8, 8)]
    [TestCase(26, 9, 9, 8)]
    [TestCase(37, 10, 9, 9, 9)]
    public void SupplyColumnsPutExtraRowsOnTheLeft(int count, params int[] expected)
    {
        var columns = new SupplyColumns(count);
        var heights = Enumerable.Range(0, columns.Count).Select(columns.Rows);
        Assert.That(heights, Is.EqualTo(expected));
    }

    [Test]
    public void SupplyColumnsCoverEveryItemAndRespectTheRowLimit()
    {
        Assert.That(new SupplyColumns(0).Count, Is.Zero);
        for (int count = 1; count <= 512; count++)
        {
            var columns = new SupplyColumns(count);
            var heights = Enumerable.Range(0, columns.Count).Select(columns.Rows).ToArray();
            Assert.That(heights.Sum(), Is.EqualTo(count));
            Assert.That(heights.Max(), Is.LessThanOrEqualTo(12));
            Assert.That(heights.Max() - heights.Min(), Is.LessThanOrEqualTo(1));
        }
    }

    [TestCase(400, 250, 900, 600, 1f)]
    [TestCase(800, 250, 408, 600, 0.5f)]
    [TestCase(400, 600, 900, 308, 0.5f)]
    [TestCase(800, 600, 408, 158, 0.25f)]
    public void ColumnScaleFitsBothAxesWithoutEnlarging(int width, int height, int room, int screenHeight, float expected) =>
        Assert.That(SupplyColumns.ScaleToFit(width, height, room, screenHeight), Is.EqualTo(expected));

    [Test]
    public void ManualSuppliesUseThreeAmmoStacksOrOneItem()
    {
        Assert.That(SupplyMenu.ManualQuantity(new AmmoTemplate { StackMaxSize = 80 }), Is.EqualTo(240));
        Assert.That(SupplyMenu.ManualQuantity(new AmmoTemplate { StackMaxSize = 1 }), Is.EqualTo(3));
        Assert.That(SupplyMenu.ManualQuantity(new MedKitTemplate()), Is.EqualTo(1));
        Assert.That(SupplyMenu.ManualQuantity(new ThrowWeapTemplate()), Is.EqualTo(1));
    }

    [Test]
    public void HandbookSeparatesBalmsFromPillsAndProvidesAllSevenCaptions()
    {
        var db = Path.Combine(Environment.GetEnvironmentVariable("CATALOGUE_TEST_SPT_PATH")!, "SPT_Runtime/SPT_Data/database");
        using var handbook = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(db, "templates/handbook.json")));
        using var english = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(db, "locales/global/en.json")));
        var parents = handbook.RootElement.GetProperty("Items").EnumerateArray()
            .ToDictionary(i => i.GetProperty("Id").GetString()!, i => i.GetProperty("ParentId").GetString());
        var balm = new DrugsTemplate(ItemTpl.DRUGS_GOLDEN_STAR_BALM);
        var vaseline = new DrugsTemplate(ItemTpl.DRUGS_VASELINE_BALM);
        var pills = new DrugsTemplate(ItemTpl.DRUGS_IBUPROFEN_PAINKILLERS);
        var groups = SupplyMenu.Categories([balm, vaseline, pills], id => parents.GetValueOrDefault(id));
        Assert.That(groups[Category.InjuryTreatment], Is.EqualTo(new[] { balm, vaseline }));
        Assert.That(groups[Category.Pills], Is.EqualTo(new[] { pills }));
        Assert.That(Enum.GetValues<Category>().Select(c => english.RootElement.GetProperty(SupplyMenu.HandbookIds[c]).GetString()),
            Is.EqualTo(new[] { "Medkits", "Injury treatment", "Pills", "Injectors", "Food", "Drinks", "Throwables" }));
    }

    [Test]
    public void SupplyCategoriesFollowSubcategoriesAndFallBackForMissingOrUnusableEntries()
    {
        var balm = new DrugsTemplate("balm");
        Assert.That(SupplyMenu.CategoryFor(balm, id => id == "balm" ? "custom" : SupplyMenu.HandbookIds[Category.InjuryTreatment]),
            Is.EqualTo(Category.InjuryTreatment));
        Assert.That(SupplyMenu.CategoryFor(balm, id => id), Is.EqualTo(Category.Pills));
        Assert.That(SupplyMenu.CategoryFor(new MedKitTemplate(), _ => null), Is.EqualTo(Category.Medkits));
        Assert.That(SupplyMenu.CategoryFor(new MedicalTemplate(), _ => null), Is.EqualTo(Category.InjuryTreatment));
        Assert.That(SupplyMenu.CategoryFor(new DrinkTemplate(), id => id == "drink" ? "unknown" : null), Is.EqualTo(Category.Drinks));
        Assert.That(SupplyMenu.CategoryFor(new StimulatorTemplate(), _ => null), Is.EqualTo(Category.Injectors));
        Assert.That(SupplyMenu.CategoryFor(new ItemTemplate("other"), _ => null), Is.Null);
    }

    [Test]
    public void EmptyGridShowsOnlyPopulatedCategoriesInOrderAndOmitsAmmunition()
    {
        var food = new FoodTemplate();
        var water = new DrinkTemplate();
        var groups = SupplyMenu.Categories([water, new AmmoTemplate(), food, new MedKitTemplate(), new ThrowWeapTemplate()], _ => null);
        Assert.That(groups.Keys, Is.EqualTo(new[] { Category.Medkits, Category.Food, Category.Drinks, Category.Throwables }));
        Assert.That(groups[Category.Food], Is.EqualTo(new[] { food }));
        Assert.That(groups[Category.Drinks], Is.EqualTo(new[] { water }));
        Assert.That(SupplyMenu.Categories([new AmmoTemplate()], _ => SupplyMenu.HandbookIds[Category.Food]), Is.Empty);
    }

    [TestCase("helmet", "You can't edit equipped armor", true)]
    [TestCase("helmet", "You can't edit equipped weapon", true)]
    [TestCase("armor", "You can't edit equipped armor", true)]
    [TestCase("rig", "You can't edit equipped armor", true)]
    [TestCase("rifle", "You can't edit equipped weapon", true)]
    [TestCase("rifle", "bonus/UnlockWeaponModification_required", false)]
    [TestCase("helmet", "Item locked", false)]
    [TestCase("armor", null, false)]
    public void EquippedGearMenu(string template, string? error, bool allowModding)
    {
        Item item = template == "rifle" ? new Weapon(template) : new CompoundItem(template);
        Assert.That(EquippedGear.Allows(item, EItemInfoButton.Modding, error), Is.EqualTo(allowModding));
        Assert.That(EquippedGear.Allows(item, EItemInfoButton.EditBuild, error), Is.EqualTo(allowModding && item is Weapon));
        Assert.That(EquippedGear.Allows(item, EItemInfoButton.Insure, error), Is.False);
    }

    [Test]
    public void EquippedGearRequiresTheCurrentPmcAndAnUnlockedItemAndSlot()
    {
        var equipment = new InventoryEquipment();
        var helmet = new CompoundItem("helmet");
        var slot = equipment.Fit("Headwear", helmet);
        Assert.That(EquippedGear.IsEditable(helmet, equipment), Is.True);
        Assert.That(EquippedGear.IsEditable(helmet, new InventoryEquipment()), Is.False);
        Assert.That(EquippedGear.IsEditable(helmet, null), Is.False);

        slot.Locked = true;
        Assert.That(EquippedGear.IsEditable(helmet, equipment), Is.False);
        slot.Locked = false;
        helmet.PinLockState = EItemPinLockState.Locked;
        Assert.That(EquippedGear.IsEditable(helmet, equipment), Is.False);

        var visor = new Mod("visor");
        helmet.Fit("visor", visor);
        Assert.That(EquippedGear.IsEditable(visor, equipment), Is.False);
        var stale = new CompoundItem("helmet") { CurrentAddress = helmet.CurrentAddress };
        Assert.That(EquippedGear.IsEditable(stale, equipment), Is.False);
    }

    [Test]
    public void BuildShortagesCountRepeatedPartsInTemplateOrder()
    {
        var lines = GearProtocol.GroupMissingParts(["optic", "magazine", "optic"]);
        Assert.That(lines.Select(line => (line.TemplateId, line.Quantity)),
            Is.EqualTo(new[] { ("magazine", 1), ("optic", 2) }));
        Assert.That(GearProtocol.GroupMissingParts([]), Is.Empty);
    }

    [Test]
    public void LoadoutRequestsBareWeaponsAndAllUnlockedShortagesInOneBatch()
    {
        HashSet<string> unlocked = ["weapon", "magazine", "forestock"];
        var batch = GearProtocol.PresetSupplies(
            [("weapon", 1, true), ("magazine", 2, false), ("locked", 1, false), ("magazine", 1, false),
                ("forestock", 1, false), ("weapon", 1, true)], unlocked);
        Assert.That(batch.Select(line => (line.TemplateId, line.Quantity, line.BareWeapon)),
            Is.EqualTo(new[] { ("forestock", 1, false), ("magazine", 3, false), ("weapon", 2, true) }));
        Assert.That(GearProtocol.PresetSupplies([("locked", 1, false)], unlocked), Is.Empty);
        Assert.That(GearProtocol.PresetSupplies([], unlocked), Is.Empty);
    }

    private static readonly SpawnLine[] Lines = [new() { TemplateId = "part", Quantity = 1 }];
    private static readonly HashSet<string> Unlocked = ["part"];
    private static SpawnReceipt Receipt(long sequence) => new() { Sequence = sequence, Lines = Lines, RootIds = ["real-stash-id"] };

    [Test]
    public async Task AcknowledgedRootOnlyIsPassedToEquipOrInstall()
    {
        var queue = new TaskCompletionSource<List<string>?>();
        var applied = new List<string>();
        var click = StashSelection.IssueAndUse("part", _ => queue.Task, item => { applied.Add(item); return true; });
        Assert.That(applied, Is.Empty);
        queue.SetResult(["real-stash-id"]);
        Assert.That(await click, Is.EqualTo(StashUseResult.Applied));
        Assert.That(applied, Is.EqualTo(new[] { "real-stash-id" }));
    }

    [Test]
    public async Task ClosedSelectorLeavesIssuedGearInStashAndRejectedActionDoesNotEquip()
    {
        var stash = new List<string> { "real-stash-id" };
        Assert.That(await StashSelection.IssueAndUse("part", _ => Task.FromResult<List<string>?>(stash), _ => false), Is.EqualTo(StashUseResult.InStash));
        Assert.That(stash, Has.Count.EqualTo(1));
        Assert.That(await StashSelection.IssueAndUse<string>("part", _ => Task.FromResult<List<string>?>(null),
            _ => throw new AssertionException("The spawn was rejected")), Is.EqualTo(StashUseResult.NotIssued));
        Assert.That(await StashSelection.IssueAndUse<string>("part", _ => Task.FromResult<List<string>?>([]),
            _ => throw new AssertionException("No item was issued")), Is.EqualTo(StashUseResult.NotIssued));
    }

    [TestCase(false, true)]
    [TestCase(true, false)]
    [TestCase(false, false)]
    [TestCase(true, true)]
    public async Task DelayedMountReplacementRequiresTheSameDiscardChoice(bool atClick, bool atDelivery)
    {
        var queue = new TaskCompletionSource<List<string>?>();
        var discard = atClick;
        var fitted = "mount with optic";
        var click = StashSelection.IssueAndUse("mount", _ => queue.Task, item =>
        {
            fitted = item;
            return true;
        }, () => discard);
        discard = atDelivery;
        queue.SetResult(["new mount"]);
        var changed = atClick != atDelivery;
        Assert.That(await click, Is.EqualTo(changed ? StashUseResult.InStash : StashUseResult.Applied));
        Assert.That(fitted, Is.EqualTo(changed ? "mount with optic" : "new mount"));
    }

    [TestCase("Not enough space in the selected grid.")]
    [TestCase("")]
    public void GridFailureShowsPlacementErrorEvenWithoutBackendText(string error)
    {
        var session = new SpawnSession();
        SpawnLine[] request = [new() { TemplateId = "part", Quantity = 1, Target = new("rig", "pocket", 0, 0) }];
        var notice = Assert.ThrowsAsync<SpawnNotice>(async () => await session.Issue(request, Unlocked,
            (_, _) => Task.FromResult(error), () => Task.FromResult(new SpawnReceipt())));
        Assert.That(notice!.Message, Does.Contain("selected grid").And.Not.Contain("stash"));
        if (error.Length > 0) Assert.That(notice.Message, Is.EqualTo(error));
    }

    [Test]
    public async Task LostResponseReconcilesBeforeSendingAnotherCommand()
    {
        var session = new SpawnSession();
        session.Resume(3);
        var pending = new List<long>();
        Task<string> Send(long sequence, IReadOnlyList<SpawnLine> lines)
        {
            pending.Add(sequence);
            return Task.FromResult("");
        }
        Assert.ThrowsAsync<IOException>(async () => await session.Issue(Lines, Unlocked, Send, () => throw new IOException()));
        session.Resume(4); // Opening another selector must preserve the pending receipt check.
        Assert.ThrowsAsync<SpawnNotice>(async () => await session.Issue(Lines, Unlocked, Send, () => Task.FromResult(Receipt(4))));
        Assert.That(pending, Is.EqualTo(new[] { 4L }));
        var second = await session.Issue(Lines, Unlocked, Send, () => Task.FromResult(Receipt(5)));
        Assert.That(second.Sequence, Is.EqualTo(5));
        Assert.That(pending, Is.EqualTo(new[] { 4L, 5L }));
    }

    [Test]
    public async Task ResetDuringReceiptRecoveryCancelsTheWholeStaleSelection()
    {
        var session = new SpawnSession();
        HashSet<string> unlocked = ["part", "optic"];
        SpawnLine[] selected = [new() { TemplateId = "optic", Quantity = 1 }, Lines[0]];
        Assert.ThrowsAsync<IOException>(async () => await session.Issue(selected, unlocked, (_, _) => throw new IOException(),
            () => throw new AssertionException("Unexpected receipt read")));
        var recovery = new TaskCompletionSource<SpawnReceipt>();
        var click = session.Issue(selected, unlocked, (_, _) => throw new AssertionException("Stale selection was sent"),
            () => recovery.Task);
        unlocked.Remove("part");
        recovery.SetResult(new SpawnReceipt());
        Assert.ThrowsAsync<SpawnNotice>(async () => await click);

        unlocked.Add("part");
        var issued = await session.Issue(Lines, unlocked, (_, _) => Task.FromResult(""), () => Task.FromResult(Receipt(1)));
        Assert.That(issued.Sequence, Is.EqualTo(1));
    }

    [Test]
    public async Task ConcurrentClickSendsOneCommandAndMismatchedReceiptsCannotEquip()
    {
        var session = new SpawnSession();
        var ack = new TaskCompletionSource<string>();
        var first = session.Issue(Lines, Unlocked, (_, _) => ack.Task, () => Task.FromResult(Receipt(1)));
        Assert.ThrowsAsync<SpawnNotice>(async () => await session.Issue(Lines, Unlocked, (_, _) => throw new AssertionException("Duplicate command"),
            () => Task.FromResult(Receipt(1))));
        ack.SetResult("");
        Assert.That((await first).RootIds, Is.EqualTo(new[] { "real-stash-id" }));
        var different = Receipt(2);
        different.Lines = [new() { TemplateId = "other", Quantity = 1 }];
        Assert.ThrowsAsync<SpawnNotice>(async () => await session.Issue(Lines, Unlocked, (_, _) => Task.FromResult(""), () => Task.FromResult(different)));
        var bareReceiver = new SpawnLine[] { new() { TemplateId = "part", Quantity = 1, BareWeapon = true } };
        Assert.ThrowsAsync<SpawnNotice>(async () => await session.Issue(bareReceiver, Unlocked, (_, _) => Task.FromResult(""), () => Task.FromResult(Receipt(3))));
    }
}
