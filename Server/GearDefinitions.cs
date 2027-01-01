using System.Collections.Concurrent;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Helpers.Items;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace Liquidwarp.Catalogue.Server;

[Injectable(InjectionType.Singleton, TypePriority = int.MaxValue)]
public sealed partial class GearDefinitions(TemplateTable templates, GlobalTable globals, TradersTable traders,
    ItemHelper itemHelper, ServerSettings settings) : IOnLoad
{
    // SPT has finished registering modded content and has not started its trader update loop.
    public Task OnLoadAsync(CancellationToken ct = default)
    {
        foreach (var (id, item) in templates.Items)
        {
            if (item.Type != "Item" || !IsAmmoBox(id)) continue;
            // Only a fixed, unambiguous cartridge slot can inherit its round's unlock.
            if (item.Properties?.StackSlots?.ToArray() is [{ MaxCount: > 0, Properties.Filters: { } filters }] &&
                filters.ToArray() is [{ Filter: { } allowed }] && allowed.ToArray() is [var round] &&
                IsAmmo(round) && Eligible(round) && StackLimit(round) > 0)
                _boxRounds[id] = round;
        }
        if (settings.Categories.Gear)
            _recipes = new WeaponRecipes(templates, this).Load(globals, traders);
        return Task.CompletedTask;
    }

    private readonly Dictionary<MongoId, MongoId> _boxRounds = new();
    internal bool IsAmmoBox(MongoId id) => MatchesFilter(id, BaseClasses.AMMO_BOX);
    internal bool IsSupply(MongoId id) => MatchesFilter(id, GearCategories.Supplies);
    internal bool IsAmmo(MongoId id) => MatchesFilter(id, BaseClasses.AMMO);
    internal bool Unlocked(MongoId id, HashSet<string> earned) =>
        earned.Contains(_boxRounds.GetValueOrDefault(id, id).ToString());

    // Boxes inherit their round's unlock without becoming permanent ledger entries.
    internal IEnumerable<string> UnlockedTemplates(HashSet<string> earned)
    {
        foreach (var id in earned)
            if (MongoId.IsValidMongoId(id) && Eligible(id)) yield return id;
        foreach (var box in _boxRounds.Keys)
            if (Unlocked(box, earned) && EligibleTemplateId(box) is { } id) yield return id;
    }

    private readonly ConcurrentDictionary<MongoId, string?> _eligible = new();
    private ConcurrentDictionary<MongoId, RecipePart[]> _recipes = new();

    // EFT slot filters can name a concrete template. SPT's base-class cache contains its parents.
    internal bool MatchesFilter(MongoId tpl, HashSet<MongoId> filter) =>
        filter.Contains(tpl) || itemHelper.IsOfBaseclasses(tpl, filter);

    internal bool MatchesFilter(MongoId tpl, MongoId filter) =>
        templates.Items.ContainsKey(tpl) && (tpl == filter || itemHelper.IsOfBaseclass(tpl, filter));

    // The ledger stores strings. Format an eligible template ID only once across ownership scans.
    internal string? EligibleTemplateId(MongoId id) =>
        _eligible.GetOrAdd(id, static (tpl, self) => self.IsEligible(tpl) ? tpl.ToString() : null, this);
    public bool Eligible(MongoId id) => EligibleTemplateId(id) != null;
    internal IEnumerable<MongoId> AllTemplates => templates.Items.Keys;

    private bool IsEligible(MongoId tpl) =>
        templates.Items.TryGetValue(tpl, out var item) && item?.Type == "Item" &&
        item.Properties is { QuestItem: not true, Width: > 0, Height: > 0, WeapClass: not GearCategories.SpecialWeaponClass } &&
        MatchesFilter(tpl, settings.Families.Enabled) &&
        (!IsAmmoBox(tpl) || _boxRounds.ContainsKey(tpl)) &&
        !MatchesFilter(tpl, GearCategories.Exclusions);

    public RecipePart[] Recipe(MongoId id) => _recipes.GetOrAdd(id, static (tpl, self) => self.MakeStandaloneRecipe(tpl), this);

    public bool CanIssue(MongoId id) => Eligible(id) && Recipe(id).Length > 0;
    internal bool ExaminedByDefault(MongoId id) => templates.Items[id].Properties?.ExaminedByDefault == true;
    public bool IsWeapon(MongoId id) => MatchesFilter(id, BaseClasses.WEAPON);
    internal Grid? FindGrid(MongoId parent, string? slot) => slot != null && templates.Items.TryGetValue(parent, out var item)
        ? item.Properties?.Grids?.FirstOrDefault(g => g?.Name == slot) : null;
    internal bool IsGrid(MongoId parent, string? slot) => FindGrid(parent, slot) != null;

    internal bool IsCartridgeSlot(MongoId magazine, string? slot) =>
        slot != null && templates.Items.TryGetValue(magazine, out var item) &&
        item.Properties?.Cartridges?.Any(s => s?.Name == slot) == true;

    internal bool IsLoadedAmmo(Item parent, Item child)
    {
        if (child.SlotId == null || !MatchesFilter(child.Template, BaseClasses.AMMO) ||
            !templates.Items.TryGetValue(parent.Template, out var item) || item.Properties is not { } props) return false;
        if (props.Chambers?.Any(slot => slot?.Name == child.SlotId) == true) return true;
        if (!MatchesFilter(parent.Template, BaseClasses.MAGAZINE)) return false;
        return IsCartridgeSlot(parent.Template, child.SlotId) ||
            (MatchesFilter(parent.Template, BaseClasses.CYLINDER_MAGAZINE) &&
             props.Slots?.Any(slot => slot?.Name == child.SlotId) == true);
    }

    internal int StackLimit(MongoId template) => templates.Items[template].Properties?.StackMaxSize ?? 0;

    internal long RequiredUnits(MongoId template) =>
        settings.UnlockThresholds.RequiredUnits(StackLimit(template), MatchesFilter(template, GearCategories.Ammunition));

    internal bool IsIssuedIntegralInsert(Item parent, Item child)
    {
        if (!MatchesFilter(child.Template, BaseClasses.BUILT_IN_INSERTS)) return false;
        foreach (var part in Recipe(parent.Template))
            if (part.ParentIndex == 0 && part.Template == child.Template && part.Slot == child.SlotId) return true;
        return false;
    }

    private RecipePart[] MakeStandaloneRecipe(MongoId id)
    {
        if (!Eligible(id) || (IsWeapon(id) && WeaponRecipes.NeedsPart(templates.Items[id], []))) return [];
        return WithIntegralInserts([new(id, -1, null)]);
    }

    internal RecipePart[] WithIntegralInserts(RecipePart[] parts)
    {
        // Integral armor is specified by locked slots, including on modded armor without a preset.
        List<RecipePart>? inserts = null;
        for (var i = 0; i < parts.Length; i++)
            foreach (var slot in templates.Items[parts[i].Template].Properties?.Slots ?? [])
            {
                if (slot?.Name is not { } name) continue;
                var filter = slot.Properties?.Filters?.FirstOrDefault(f => f?.Locked == true);
                if (filter == null) continue;
                var insert = filter.Plate ?? filter.Filter?.FirstOrDefault();
                if (insert.HasValue && MatchesFilter(insert.Value, BaseClasses.BUILT_IN_INSERTS))
                    (inserts ??= []).Add(new(insert.Value, i, name));
            }
        return inserts == null ? parts : [.. parts, .. inserts];
    }

    public List<Item> Create(MongoId id, bool bareWeapon = false)
    {
        var tree = Create(bareWeapon ? WithIntegralInserts([new(id, -1, null)]) : Recipe(id));
        if (_boxRounds.ContainsKey(id)) itemHelper.AddCartridgesToAmmoBox(tree, templates.Items[id]);
        return tree;
    }

    internal List<Item> CreateEditorBuild(SpawnLine line, HashSet<string> unlocked)
    {
        var plan = line.BuildParts!;
        if (line.Quantity != 1 || line.BareWeapon || !IsWeapon(line.TemplateId) || plan.Length == 0 ||
            plan[0]?.TemplateId != line.TemplateId || plan[0].ParentIndex != -1 || plan[0].SlotId != null)
            throw new SpawnRejected("Invalid standalone weapon build.");
        var parts = new RecipePart[plan.Length];
        for (int i = 0; i < plan.Length; i++)
        {
            var part = plan[i];
            if (part == null || !MongoId.IsValidMongoId(part.TemplateId) || !CanIssue(part.TemplateId) ||
                (i != 0 && (part.ParentIndex < 0 || part.ParentIndex >= i || string.IsNullOrEmpty(part.SlotId))))
                throw new SpawnRejected("Invalid weapon build part.");
            parts[i] = new(part.TemplateId, part.ParentIndex, part.SlotId);
            if (!unlocked.Contains(part.TemplateId)) throw new SpawnRejected("This weapon build includes locked gear.");
        }
        var tree = Create(parts);
        if (!new WeaponRecipes(templates, this).ValidEditorBuild(tree))
            throw new SpawnRejected("This weapon build has incompatible parts.");
        // Only the explicit parts come from the client. Locked inserts belong to the validated templates.
        var complete = WithIntegralInserts(parts);
        AppendParts(tree, complete.AsSpan(parts.Length));
        return tree;
    }

    internal List<Item> Create(RecipePart[] parts)
    {
        var result = new List<Item>(parts.Length);
        AppendParts(result, parts);
        return result;
    }

    private void AppendParts(List<Item> result, ReadOnlySpan<RecipePart> parts)
    {
        foreach (var part in parts)
        {
            var props = templates.Items[part.Template].Properties;
            var upd = new Upd { StackObjectsCount = 1, SpawnedInSession = false };
            if (props?.MaxDurability is > 0 and var hp)
                upd.Repairable = new() { MaxDurability = hp, Durability = hp };
            if (props?.MaxHpResource is > 0 and var health)
                upd.MedKit = new() { HpResource = health };
            if (props?.MaxResource is > 0 and var portions && MatchesFilter(part.Template, BaseClasses.FOOD_DRINK))
                upd.FoodDrink = new() { HpPercent = portions };
            if (props?.Foldable == true) upd.Foldable = new() { Folded = false };
            if (props?.WeapFireType?.FirstOrDefault() is { } mode) upd.FireMode = new() { FireMode = mode };
            result.Add(new Item
            {
                Id = new MongoId(), Template = part.Template, SlotId = part.Slot,
                ParentId = part.ParentIndex < 0 ? null : result[part.ParentIndex].Id.ToString(), Upd = upd
            });
        }
    }
}

public sealed record RecipePart(MongoId Template, int ParentIndex, string? Slot);
