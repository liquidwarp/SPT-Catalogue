using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using NUnit.Framework;

namespace Liquidwarp.Catalogue.Tests;

public sealed class ClientPatchTests
{
    private const BindingFlags Methods = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;

    [Test]
    public void HooksBindToInstalledInteropMethods()
    {
        // The server test host uses its own Harmony. Resolve the client and its loader in isolation.
        var bep = Path.Combine(Environment.GetEnvironmentVariable("CATALOGUE_TEST_SPT_PATH")!, "BepInEx");
        var context = new AssemblyLoadContext("Catalogue client metadata", isCollectible: true);
        context.Resolving += (loader, name) =>
        {
            foreach (var directory in new[] { "core", "interop", Path.Combine("plugins", "sptushonka") })
            {
                var path = Path.Combine(bep, directory, name.Name + ".dll");
                if (File.Exists(path)) return loader.LoadFromAssemblyPath(path);
            }
            return null;
        };
        try
        {
            context.LoadFromAssemblyPath(Path.Combine(bep, "core", "0Harmony.dll"));
            var plugin = context.LoadFromAssemblyPath(Path.Combine(AppContext.BaseDirectory, "Liquidwarp-Catalogue.Client.dll"));
            var dependencies = plugin.GetType("Liquidwarp.Catalogue.Client.Plugin", true)!.CustomAttributes
                .Where(a => a.AttributeType.FullName == "BepInEx.BepInDependency" &&
                            a.ConstructorArguments[1].ArgumentType == typeof(string))
                .Select(a => (string)a.ConstructorArguments[0].Value!);
            Assert.That(dependencies, Does.Contain("com.sptushonka.core"),
                "SPT Core must install the Unity synchronization context before Catalogue loads.");
            var interop = context.LoadFromAssemblyPath(Path.Combine(bep, "core", "Il2CppInterop.Common.dll"));
            var nativeField = interop.GetType("Il2CppInterop.Common.Il2CppInteropUtils")!
                .GetMethod("GetIl2CppMethodInfoPointerFieldForGeneratedMethod", Methods)!;
            // Check each hook independently, even when two features share a target.
            var expectedTargets = new Dictionary<string, (string Type, string Method)>
            {
                ["EditBuildCarts.Draw"] = ("EFT.UI.WeaponModding.WeaponPreview+__c__DisplayClass23_0", "Method_Internal_Void_Token_IEasyBundle_0"),
                ["EditBuildTaskBarPatch"] = ("EFT.UI.MenuTaskBar", "InitBonusController"),
                ["EquippedGear.Inspect"] = ("EFT.UI.ItemSpecificationPanel", "GetModLockedState"),
                ["EquippedGear.Menu"] = ("EFT.UI.ItemContextInteractionsSwitcher", "IsInteractive"),
                ["EquippedGear.Modding"] = ("EFT.UI.WeaponModding.ModdingScreenSlotView", "Show"),
                ["InsuranceEligibilityPatch"] = ("EFT.UI.ItemContextInteractionsSwitcher", "IsInteractive"),
                ["SupplyMenu.GridMenu"] = ("EFT.UI.DragAndDrop.GridView", "Show"),
                ["SupplyMenu.Columns"] = ("EFT.UI.SimpleContextMenu", "CorrectPosition"),
                ["Ammunition.LoadMenu"] = ("EFT.UI.LoadMagContextInteractions", ".ctor"),
                ["MagazinePresets"] = ("EFT.UI.ItemUiContext", "ApplyMagPreset"),
                ["MagazinePresets.Shopping"] = ("EFT.Builds.MagPreset", "FindAmmo"),
                ["InventoryActions"] = ("EFT.UI.BaseInventoryItemContextInteractions", ".ctor")
            };
            var targets = new HashSet<MethodBase>();
            var errors = new List<string>();
            var patches = plugin.GetTypes().Where(t => t.BaseType?.FullName == "SPTushonka.Reflection.Patching.ModulePatch").ToArray();
            Assert.That(patches, Has.Length.EqualTo(55), "Some methods have separate patches for different features.");
            foreach (var patch in patches)
            {
                try
                {
                    if (patch.GetConstructor(Type.EmptyTypes) == null)
                        errors.Add($"{patch.FullName} needs a parameterless constructor for PatchManager.");
                    // Resolve the target without initializing Harmony or creating a live plugin.
                    var instance = RuntimeHelpers.GetUninitializedObject(patch);
                    var lookup = patch.GetMethod("GetTargetMethod", BindingFlags.Instance | BindingFlags.NonPublic)!;
                    var target = (MethodBase?)lookup.Invoke(instance, null) ?? throw new MissingMethodException("Target lookup returned null");
                    targets.Add(target);
                    var name = patch.DeclaringType is { } parent ? $"{parent.Name}.{patch.Name}" : patch.Name;
                    if (expectedTargets.Remove(name, out var expected))
                        Assert.That((target.DeclaringType?.FullName, target.Name), Is.EqualTo(expected), name);
                    if (target.ReflectedType != target.DeclaringType)
                        errors.Add($"{patch.FullName} resolves an inherited member. Harmony requires the declared method.");
                    if (target.CustomAttributes.Any(a => a.AttributeType.FullName == "Il2CppInterop.Common.Attributes.InlinedIntoAttribute"))
                        errors.Add($"{target.DeclaringType}.{target.Name} is inlined. Check its native callers.");
                    if (nativeField.Invoke(null, [target]) == null)
                        errors.Add($"{target.DeclaringType}.{target.Name} has no native method pointer field.");
                    var hooks = patch.GetMethods(Methods | BindingFlags.DeclaredOnly)
                        .Where(m => m.Name is "Prefix" or "Postfix" or "Finalizer").ToArray();
                    if (hooks.Length == 0)
                        errors.Add($"{patch.FullName} has no hooks.");
                    foreach (var hook in hooks)
                    {
                        var attribute = $"SPTushonka.Reflection.Patching.Patch{hook.Name}Attribute";
                        if (!hook.CustomAttributes.Any(a => a.AttributeType.FullName == attribute))
                            errors.Add($"{patch.FullName}.{hook.Name} is missing [Patch{hook.Name}].");
                        CheckBindings(target, hook, errors);
                    }
                }
                catch (Exception ex) { errors.Add($"{patch.FullName}: {ex.GetBaseException().Message}"); }
            }
            Assert.That(errors, Is.Empty, string.Join(Environment.NewLine, errors));
            Assert.That(expectedTargets.Keys, Is.Empty, "Expected patches were not discovered.");
            var genericTargets = targets.Where(m => m.IsGenericMethod || m.DeclaringType!.IsGenericType);
            Assert.That(genericTargets, Is.Empty, "Review shared IL2CPP bodies and sibling callers before patching a generic target.");
            var liveSelect = targets.SingleOrDefault(m => m.DeclaringType?.FullName == "EFT.InventoryLogic.WeaponModdingManipulation" &&
                m.Name == "Select");
            Assert.That(liveSelect?.GetParameters().Select(p => p.Name), Is.EqualTo(new[] { "item", "slot", "simulate", "error" }),
                "The Modding screen dispatches directly to the concrete selection override for hover and click.");
            Assert.That(targets, Has.Count.EqualTo(51), "Update the runtime patch inventory when the number of EFT targets changes.");
        }
        finally { context.Unload(); }
    }

    private static void CheckBindings(MethodBase target, MethodInfo hook, List<string> errors)
    {
        var args = target.GetParameters();
        foreach (var argument in hook.GetParameters())
        {
            var name = argument.Name!;
            if (name is "__state" or "__runOriginal") continue;
            Type? actual = name switch
            {
                "__instance" => target.DeclaringType,
                "__result" => (target as MethodInfo)?.ReturnType,
                _ when name.StartsWith("__") && int.TryParse(name.AsSpan(2), out int index) => args.ElementAtOrDefault(index)?.ParameterType,
                _ => args.FirstOrDefault(p => p.Name == name)?.ParameterType
            };
            var expected = argument.ParameterType;
            if (actual?.IsByRef == true) actual = actual.GetElementType();
            if (expected.IsByRef) expected = expected.GetElementType()!;
            if (actual == null || (argument.ParameterType.IsByRef ? expected != actual : !expected.IsAssignableFrom(actual)))
                errors.Add($"{hook.DeclaringType!.Name}.{hook.Name}({name}): expects {expected}, {target.Name} supplies {actual}.");
        }
    }
}
