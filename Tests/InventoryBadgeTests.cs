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
        GearClient.Unlocked.Clear();
        GearClient._revision = 0;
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
