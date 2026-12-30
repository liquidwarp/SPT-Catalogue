using EFT.InventoryLogic;

namespace Liquidwarp.Catalogue.Client;

internal static partial class SupplyMenu
{
    internal static int ManualQuantity(ItemTemplate template) =>
        template is AmmoTemplate ? checked(template.StackMaxSize * 3) : 1;

    internal static string? CategoryFor(ItemTemplate template) => template switch
    {
        MedKitTemplate => "First aid",
        MedicalTemplate medical => MedicalCategory(medical),
        DrugsTemplate => "Painkillers",
        StimulatorTemplate => "Injectors",
        MedsTemplate => "Other medicine",
        FoodDrinkTemplate => "Provisions",
        ThrowWeapTemplate => "Throwables",
        _ => null
    };

    private static string MedicalCategory(MedicalTemplate template)
    {
        var effects = template.DamageEffects;
        if (effects == null) return "Medical supplies";
        if (effects.ContainsKey(EDamageEffectType.DestroyedPart)) return "Surgery";
        if (effects.ContainsKey(EDamageEffectType.Fracture)) return "Fractures";
        if (effects.ContainsKey(EDamageEffectType.LightBleeding) || effects.ContainsKey(EDamageEffectType.HeavyBleeding))
            return "Bleeding";
        return "Medical supplies";
    }
}
