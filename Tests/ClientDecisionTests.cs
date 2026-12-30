using EFT.InventoryLogic;
using Liquidwarp.Catalogue.Client;
using NUnit.Framework;

namespace Liquidwarp.Catalogue.Tests;

public sealed class ClientDecisionTests
{
    [Test]
    public void ManualSuppliesUseThreeAmmoStacksOrOneItem()
    {
        Assert.That(SupplyMenu.ManualQuantity(new AmmoTemplate { StackMaxSize = 80 }), Is.EqualTo(240));
        Assert.That(SupplyMenu.ManualQuantity(new AmmoTemplate { StackMaxSize = 1 }), Is.EqualTo(3));
        Assert.That(SupplyMenu.ManualQuantity(new MedKitTemplate()), Is.EqualTo(1));
        Assert.That(SupplyMenu.ManualQuantity(new ThrowWeapTemplate()), Is.EqualTo(1));
    }

    [Test]
    public void SupplyCategoriesUseMedicalEffectsAndExcludeUnrecognizedItems()
    {
        static MedicalTemplate Treatment(params EDamageEffectType[] effects) =>
            new() { DamageEffects = effects.ToDictionary(effect => effect, _ => true) };
        Assert.That(SupplyMenu.CategoryFor(Treatment(EDamageEffectType.Fracture, EDamageEffectType.DestroyedPart)), Is.EqualTo("Surgery"));
        Assert.That(SupplyMenu.CategoryFor(Treatment(EDamageEffectType.Fracture)), Is.EqualTo("Fractures"));
        Assert.That(SupplyMenu.CategoryFor(Treatment(EDamageEffectType.HeavyBleeding)), Is.EqualTo("Bleeding"));
        Assert.That(SupplyMenu.CategoryFor(new MedicalTemplate()), Is.EqualTo("Medical supplies"));
        Assert.That(SupplyMenu.CategoryFor(new StimulatorTemplate()), Is.EqualTo("Injectors"));
        Assert.That(SupplyMenu.CategoryFor(new FoodDrinkTemplate()), Is.EqualTo("Provisions"));
        Assert.That(SupplyMenu.CategoryFor(new ThrowWeapTemplate()), Is.EqualTo("Throwables"));
        Assert.That(SupplyMenu.CategoryFor(new ItemTemplate("other")), Is.Null);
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
