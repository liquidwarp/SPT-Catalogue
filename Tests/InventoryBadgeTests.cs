using EFT.InventoryLogic;
using Liquidwarp.Catalogue.Client;
using NUnit.Framework;

namespace Liquidwarp.Catalogue.Tests;

[NonParallelizable]
public sealed class InventoryBadgeTests
{
    private const string Rifle = "000000000000000000000001";
    private const string Mount = "000000000000000000000002";
    private const string Optic = "000000000000000000000003";
    private const string ModFamily = "5448fe124bdc2da5018b4567";

    [TestCase(GearCategories.Ammo)]
    [TestCase(GearCategories.AmmoBox)]
    [TestCase(GearCategories.Grenade)]
    [TestCase(GearCategories.Medicine)]
    [TestCase(GearCategories.Provisions)]
    public void SupplyBadgeAndPurchaseFollowTheCatalogue(string family)
    {
        var item = new Item(Optic) { Template = new ItemTemplate(Optic) { Parent = new ItemTemplate(family) } };
        Assert.That(GearClient.NeedsUnlock(item), Is.True);
        Assert.That(GearClient.IsOfferUnlocked(item), Is.False);
        GearClient.Unlocked.Add(Optic);
        Assert.That(GearClient.NeedsUnlock(item), Is.False);
        Assert.That(GearClient.IsOfferUnlocked(item), Is.True);
    }

    [Test]
    public async Task ThresholdsRefreshEvenWhenUnlocksStayTheSame()
    {
        GearClient._revision = 7;
        var ammo = new Ammo(Optic) { StackMaxSize = 60 };
        var grenade = new ThrowWeap(Rifle) { StackMaxSize = 3 };
        var drink = new FoodDrink(Mount) { StackMaxSize = 5 };
        var reply = new CatalogueResponse
        {
            Revision = 7, UnlockThresholds = new() { AmmoStacks = 2, ConsumableStacks = 4 }
        };
        GearClient.OnFetch = _ => Task.FromResult(reply);
        try
        {
            await GearClient.RefreshSnapshot();
            Assert.That(GearClient.RequiredUnits(ammo), Is.EqualTo(120));
            Assert.That(GearClient.RequiredUnits(grenade), Is.EqualTo(6));
            Assert.That(GearClient.RequiredUnits(drink), Is.EqualTo(20));

            reply.UnlockThresholds = new();
            await GearClient.RefreshSnapshot();
            Assert.That(GearClient.RequiredUnits(ammo), Is.EqualTo(300));
            Assert.That(GearClient.RequiredUnits(grenade), Is.EqualTo(15));
            Assert.That(GearClient.RequiredUnits(drink), Is.EqualTo(25));
        }
        finally
        {
            GearClient.OnFetch = null!;
        }
    }

    [Test]
    public void StackRefreshTracksEnabledRoundsAndStackableSupplies()
    {
        var ammo = new Ammo(Optic);
        var drink = new FoodDrink(Mount) { StackMaxSize = 5 };
        var meds = new Meds(Rifle) { StackMaxSize = 2 };
        var grenade = new ThrowWeap(Rifle) { StackMaxSize = 3 };
        Assert.That(GearClient.TracksStack(ammo), Is.True);
        Assert.That(GearClient.TracksStack(drink), Is.True);
        Assert.That(GearClient.TracksStack(meds), Is.True);
        Assert.That(GearClient.TracksStack(new Meds(Rifle)), Is.False);
        GearClient.ApplyCategories(new() { Consumables = false });
        Assert.That(GearClient.TracksStack(drink), Is.False);
        Assert.That(GearClient.TracksStack(grenade), Is.True);
        Assert.That(GearClient.TracksStack(ammo), Is.True);
        GearClient.ApplyCategories(new() { Ammunition = false });
        Assert.That(GearClient.TracksStack(ammo), Is.False);
        Assert.That(GearClient.TracksStack(grenade), Is.False);
        Assert.That(GearClient.TracksStack(meds), Is.True);
    }

    [Test]
    public async Task FailedCategoryRefreshKeepsTheLastSnapshotUntilRetry()
    {
        GearClient._revision = 7;
        GearClient.Unlocked.Add(Optic);
        var categories = new CategorySettings { Gear = false };
        var fail = true;
        var reads = new List<int>();
        GearClient.OnFetch = revision =>
        {
            reads.Add(revision);
            if (revision < 0 && fail) throw new IOException("Full read failed");
            return Task.FromResult(new CatalogueResponse
            {
                Revision = 7, Categories = categories, Templates = revision < 0 ? [Rifle] : []
            });
        };

        var updates = 0;
        void Updated() => updates++;
        GearClient.Updated += Updated;
        try
        {
            Assert.ThrowsAsync<IOException>(GearClient.RefreshSnapshot);
            Assert.That(GearClient.Ready, Is.True);
            Assert.That(GearClient.Categories.Gear, Is.True);
            Assert.That(GearClient.Unlocked, Is.EquivalentTo(new[] { Optic }));
            Assert.That(updates, Is.Zero);

            fail = false;
            await GearClient.RefreshSnapshot();
            await GearClient.RefreshSnapshot();
            Assert.That(reads, Is.EqualTo(new[] { 7, -1, 7, -1, 7 }));
            Assert.That(GearClient.Categories, Is.EqualTo(categories));
            Assert.That(GearClient.Unlocked, Is.EquivalentTo(new[] { Rifle }));
            Assert.That(updates, Is.EqualTo(1));
        }
        finally
        {
            GearClient.Updated -= Updated;
            GearClient.OnFetch = null!;
        }
    }

    [Test]
    public void PendingPurchasesWaitOnlyForCoveredOffersAfterTheFirstRead()
    {
        var mount = new Mod(Mount) { Template = new ItemTemplate(Mount) { Parent = new ItemTemplate(ModFamily) } };
        var round = new Ammo(Optic) { Template = new ItemTemplate(Optic) { Parent = new ItemTemplate(GearCategories.Ammo) } };
        var kit = new Item(Rifle) { Template = new ItemTemplate(Rifle) { Parent = new ItemTemplate(GearCategories.Medicine) } };
        GearClient._revision = -1;
        Assert.That(GearClient.PurchaseNeedsRefresh(mount, readPending: true), Is.True);
        Assert.That(GearClient.PurchaseNeedsRefresh(mount, readPending: false), Is.False);

        GearClient.ApplyCategories(new() { Gear = false, Consumables = false });
        GearClient._revision = 0;
        Assert.That(GearClient.PurchaseNeedsRefresh(mount, readPending: true), Is.False);
        Assert.That(GearClient.PurchaseNeedsRefresh(kit, readPending: true), Is.False);
        Assert.That(GearClient.PurchaseNeedsRefresh(round, readPending: true), Is.True);
        Assert.That(GearClient.PurchaseNeedsRefresh(round, readPending: false), Is.False);
        GearClient.Unlocked.Add(Optic);
        Assert.That(GearClient.IsOfferUnlocked(round), Is.True);

        GearClient.ApplyCategories(new() { Gear = false, Ammunition = false, Consumables = false });
        Assert.That(GearClient.PurchaseNeedsRefresh(round, readPending: true), Is.False);
    }

    [Test]
    public void ChamberedAmmoIsDiscoverableWithoutBecomingAnAttachment()
    {
        var weapon = new Weapon(Rifle);
        var round = new Ammo(Optic) { Template = new ItemTemplate(Optic) { Parent = new ItemTemplate(GearCategories.Ammo) } };
        weapon.Chambers.Add(weapon.Fit("round", round));
        GearClient.Unlocked.Add(Rifle);
        Assert.That(GearClient.NeedsUnlock(weapon), Is.False);
        Assert.That(GearClient.IsOfferUnlocked(weapon), Is.True);
        Assert.That(GearClient.AcquisitionMayUnlock(weapon), Is.True);
    }

    [TearDown]
    public void Reset()
    {
        GearClient.ApplyCategories(new());
        GearClient.Unlocked.Clear();
        GearClient._revision = 0;
    }

    [Test]
    public void CategoryChangesRefreshCachedBadgesAndProtectRemovedTrees()
    {
        var mount = new Mod(Mount) { Template = new ItemTemplate(Mount) { Parent = new ItemTemplate(ModFamily) } };
        var round = new Ammo(Optic) { Template = new ItemTemplate(Optic) { Parent = new ItemTemplate(GearCategories.Ammo) } };
        var kit = new Item(Rifle) { Template = new ItemTemplate(Rifle) { Parent = new ItemTemplate(GearCategories.Medicine) } };
        Assert.That(GearClient.NeedsUnlock(mount), Is.True);
        GearClient.ApplyCategories(new() { Gear = false });
        Assert.That(GearClient.NeedsUnlock(mount), Is.False);
        Assert.That(GearClient.CanDiscardPart(mount), Is.False);
        Assert.That(GearClient.AcquisitionMayUnlock(round), Is.True);
        Assert.That(GearClient.NeedsUnlock(kit), Is.True);

        GearClient.ApplyCategories(new() { Ammunition = false, Consumables = false });
        Assert.That(GearClient.NeedsUnlock(mount), Is.True);
        Assert.That(GearClient.CanDiscardPart(mount), Is.True);
        Assert.That(GearClient.AcquisitionMayUnlock(round), Is.False);
        Assert.That(GearClient.NeedsUnlock(kit), Is.False);
        mount.Fit("round", round);
        Assert.That(GearClient.CanDiscardPart(mount), Is.False);
        GearClient.ApplyCategories(new() { Gear = false, Ammunition = false, Consumables = false });
        Assert.That(GearClient.HasEnabledCategories, Is.False);
        Assert.That(GearClient.AcquisitionMayUnlock(mount), Is.False);
    }

    [Test]
    public void ResetRemainsAvailableWithEveryCategoryDisabledOnceTheCatalogueLoads()
    {
        GearClient.ApplyCategories(new() { Gear = false, Ammunition = false, Consumables = false });
        GearClient._revision = -1;
        Assert.That(GearClient.CanChangeCatalogue(reset: true), Is.False);
        GearClient._revision = 0;
        Assert.That(GearClient.CanChangeCatalogue(reset: true), Is.True);
        Assert.That(GearClient.CanChangeCatalogue(reset: false), Is.False);
    }

    [Test]
    public void SharedTemplateKeepsOnlyTheIdAndEligibilityAcrossCatalogueChanges()
    {
        var family = new ItemTemplate(ModFamily);
        var template = new ItemTemplate(Optic) { Parent = family };
        var first = new Mod(Optic) { Template = template };
        var second = new Mod(Optic) { Template = template };
        GearClient._revision = -1;
        Assert.That(GearClient.NeedsUnlock(first), Is.False);
        Assert.That(GearClient.IsUnlocked(first), Is.False);
        Assert.That(family.Reads, Is.Zero);
        GearClient._revision = 0;
        Assert.That(GearClient.NeedsUnlock(second), Is.True);
        GearClient.Unlocked.Add(Optic);
        Assert.That(GearClient.NeedsUnlock(first), Is.False);
        GearClient.Unlocked.Clear();
        Assert.That(GearClient.NeedsUnlock(second), Is.True);
        Assert.That(template.Reads, Is.EqualTo(1));
        Assert.That(family.Reads, Is.EqualTo(1));
    }

    [Test]
    public void BadgeScansRespectStashAndInspectOverrides()
    {
        var template = new ItemTemplate(Optic) { Parent = new ItemTemplate(ModFamily) };
        var stash = new Stash { StashTemplate = template };
        var rifle = new Weapon(Rifle);
        rifle.Slots.Add(new InspectSlot(rifle, new Mod(Optic) { Template = template }));
        Assert.That(GearClient.CoversTemplate(stash), Is.True);
        Assert.That(GearClient.NeedsUnlock(stash), Is.True);
        Assert.That(GearClient.LockedAttachments(rifle), Is.EqualTo(1));
        GearClient.Unlocked.Add(Optic);
        Assert.That(GearClient.IsUnlocked(stash), Is.True);
        Assert.That(GearClient.LockedAttachments(rifle), Is.Zero);
    }

    private sealed class InspectSlot(Item parent, Item visible) : Slot(parent, "inspect", null)
    {
        internal override Item ContainedItem => visible;
    }

    [Test]
    public void RepeatedBadgeScansCountEachFittedCopyAndSkipPackedGearWithoutManagedAllocations()
    {
        var rifle = new Weapon(Rifle);
        var mount = new Mod(Mount);
        var optic = new ItemTemplate(Optic) { Parent = new ItemTemplate(ModFamily) };
        rifle.Fit("mount", mount);
        rifle.Fit("empty", null);
        mount.Fit("left", new Mod(Optic) { Template = optic });
        mount.Fit("right", new Mod(Optic) { Template = optic });
        rifle.AddGrid().Put(new Mod(Optic) { Template = optic });
        GearClient.Unlocked.UnionWith([Rifle, Mount]);
        Assert.That(GearClient.NeedsUnlock(rifle), Is.True);
        Assert.That(GearClient.LockedAttachments(rifle), Is.EqualTo(2));

        int total = 0;
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++)
            if (GearClient.NeedsUnlock(rifle)) total += GearClient.LockedAttachments(rifle);
        var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.That(total, Is.EqualTo(200));
        Assert.That(bytes, Is.Zero);
    }
}
