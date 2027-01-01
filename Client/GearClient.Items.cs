using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using EFT;
using EFT.InventoryLogic;

namespace Liquidwarp.Catalogue.Client;

internal static partial class GearClient
{
    internal static bool Ready => _revision >= 0 && OutOfRaid;
    private static GearCategories _families = new(new CategorySettings());
    internal static CategorySettings Categories => _families.Settings;
    private static UnlockThresholds _unlockThresholds = new();
    internal static bool HasEnabledCategories => _families.Enabled.Count > 0;
    internal static bool CanChangeCatalogue(bool reset) => Ready && (reset || HasEnabledCategories);

    private static async Task ReadAndApply(IEftSession session)
    {
        var data = await Fetch(GearProtocol.Catalogue, _revision);
        // Keep the last usable snapshot until the replacement arrives, even if the full read fails.
        if (NativeIdentity.Same(session, _session) && _revision == data.Revision && Categories != data.Categories)
            data = await Fetch(GearProtocol.Catalogue);
        if (!NativeIdentity.Same(session, _session) || _requests == null) return;
        _requests.Resume(data.Receipt.Sequence);
        _unlockThresholds = data.UnlockThresholds;
        if (_revision == data.Revision && Categories == data.Categories) return;
        var pmc = session.Profile;
        var scav = session.ProfileOfPet;
        foreach (MongoID id in data.Examined)
        {
            if (pmc != null && !pmc.Examined(id)) pmc.LearnInEncyclopedia(id);
            if (scav != null && !scav.Examined(id)) scav.LearnInEncyclopedia(id);
        }
        ApplyCategories(data.Categories);
        Unlocked.Clear();
        foreach (var id in data.Templates) Unlocked.Add(id);
        WeaponBuilds = data.WeaponBuilds;
        _revision = data.Revision;
        Updated?.Invoke();
    }

    internal static void ApplyCategories(CategorySettings settings)
    {
        if (settings == Categories) return;
        _families = new(settings);
        Templates.Clear();
    }

    // Reading StringTemplateId copies a native string. Share the immutable ID and eligibility
    // across copies of a model, but always consult the current profile's unlocks.
    private sealed class TemplateInfo(string id)
    {
        internal readonly string Id = id;
        private bool? _covered;

        internal bool Covers(ItemTemplate template) => _covered ??= Classify(template, Id);
    }

    private static readonly ConditionalWeakTable<ItemTemplate, TemplateInfo> Templates = new();

    private static TemplateInfo Info(ItemTemplate template) =>
        Templates.GetValue(template, static key => new TemplateInfo(key.StringId));

    private static bool Classify(ItemTemplate template, string id)
    {
        if (template is WeaponTemplate { weapClass: GearCategories.SpecialWeaponClass }) return false;
        var included = false;
        if (template._type == NodeType.Item && !template.QuestItem && template.Width > 0 && template.Height > 0)
        {
            var parent = template;
            for (var depth = 0; parent != null && depth < GearCategories.MaxDepth; depth++, parent = parent.Parent)
            {
                var category = depth == 0 ? id : parent.StringId;
                if (GearCategories.Exclusions.Contains(category)) return false;
                included |= _families.Enabled.Contains(category);
            }
        }
        return included;
    }

    internal static bool CoversTemplate(Item item)
    {
        var template = item.Template;
        return Info(template).Covers(template);
    }

    internal static bool CanDiscardPart(Item part)
    {
        if (!Ready || !Categories.Gear || part is Magazine { Count: > 0 }) return false;
        if (Categories.Ammunition && Categories.Consumables) return true;
        // Removing a mount also removes everything fitted to it.
        foreach (var item in part.GetAllItems())
            if (!CoversTemplate(item)) return false;
        return true;
    }

    internal static bool IsUnlocked(Item? item) =>
        item?.Template is { } template && Unlocked.Contains(Info(template).Id);

    internal static bool IsOfferUnlocked(Item? item) => Ready && IsUnlocked(item) && LockedAttachments(item, firstOnly: true) == 0;

    // Until the first snapshot arrives we don't know which categories the server covers.
    internal static bool PurchaseNeedsRefresh(Item? item, bool readPending) =>
        readPending && (_revision < 0 || item == null || CoversTemplate(item));

    // The menu snapshot also belongs to this PMC during Scav raids. An empty snapshot is valid.
    internal static bool NeedsUnlock(Item? item) =>
        _revision >= 0 && item != null && CountLocked(item, firstOnly: true) != 0;

    private static int CountLocked(Item item, bool firstOnly)
    {
        int root = MissingFromCatalogue(item) ? 1 : 0;
        return firstOnly && root != 0 ? root : root + LockedAttachments(item, firstOnly);
    }

    internal static int LockedAttachments(Item? item, bool firstOnly = false)
    {
        if (item is not CompoundItem { Slots: { } slots }) return 0;
        int count = 0;
        // Il2CppArrayBase.GetEnumerator creates a new object for every compound item.
        for (int i = 0, length = slots.Length; i < length; i++)
        {
            var part = slots[i].ContainedItem;
            if (part == null || part is Ammo) continue;
            count += CountLocked(part, firstOnly);
            if (firstOnly && count != 0) return count;
        }
        return count;
    }

    private static bool MissingFromCatalogue(Item item)
    {
        var template = item.Template;
        var info = Info(template);
        return !Unlocked.Contains(info.Id) && info.Covers(template);
    }

    internal static long RequiredUnits(Item item) =>
        _unlockThresholds.RequiredUnits(item.StackMaxSize, item is Ammo or ThrowWeap);

    internal static bool TracksStack(Item? item) => item switch
    {
        Ammo => Categories.Ammunition,
        ThrowWeap => Categories.Ammunition && item.StackMaxSize > 1,
        Meds or FoodDrink => Categories.Consumables && item.StackMaxSize > 1,
        _ => false
    };

    internal static bool AcquisitionMayUnlock(Item? item)
    {
        if (item == null) return false;
        if (MissingFromCatalogue(item)) return true;
        // Discovery credits the contents of a delivered bag too, even though its tile ignores them.
        if (item is ContainerCollection collection)
            foreach (var child in collection.GetAllItemsFromCollection())
                if (MissingFromCatalogue(child)) return true;
        return false;
    }
}
