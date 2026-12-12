using System.Reflection;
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
            var harmony = context.LoadFromAssemblyPath(Path.Combine(bep, "core", "0Harmony.dll"));
            var plugin = context.LoadFromAssemblyPath(Path.Combine(AppContext.BaseDirectory, "Liquidwarp-Catalogue.Client.dll"));
            var merged = harmony.GetType("HarmonyLib.HarmonyMethodExtensions")!.GetMethod("GetMergedFromType", Methods)!;
            var lookup = harmony.GetType("HarmonyLib.PatchTools")!.GetMethod("GetOriginalMethod", Methods)!;
            var interop = context.LoadFromAssemblyPath(Path.Combine(bep, "core", "Il2CppInterop.Common.dll"));
            var nativeField = interop.GetType("Il2CppInterop.Common.Il2CppInteropUtils")!
                .GetMethod("GetIl2CppMethodInfoPointerFieldForGeneratedMethod", Methods)!;
            var targets = new HashSet<MethodBase>();
            var errors = new List<string>();
            foreach (var patch in plugin.GetTypes().Where(t => t.CustomAttributes.Any(a => a.AttributeType.FullName == "HarmonyLib.HarmonyPatch")))
            {
                try
                {
                    var originals = patch.GetMethod("TargetMethods", Methods)?.Invoke(null, null) as IEnumerable<MethodBase>;
                    if (originals == null)
                    {
                        var annotation = merged.Invoke(null, [patch])!;
                        var methodType = annotation.GetType().GetField("methodType")!;
                        if (methodType.GetValue(annotation) == null)
                            methodType.SetValue(annotation, Enum.Parse(Nullable.GetUnderlyingType(methodType.FieldType)!, "Normal"));
                        var target = patch.GetMethod("TargetMethod", Methods)?.Invoke(null, null) ?? lookup.Invoke(null, [annotation]);
                        originals = [(MethodBase?)target ?? throw new MissingMethodException("Target lookup returned null")];
                    }
                    foreach (var target in originals)
                    {
                        targets.Add(target);
                        if (nativeField.Invoke(null, [target]) == null)
                            errors.Add($"{target.DeclaringType}.{target.Name} has no native method pointer field.");
                        foreach (var hook in patch.GetMethods(Methods | BindingFlags.DeclaredOnly)
                                     .Where(m => m.Name is "Prefix" or "Postfix" or "Finalizer"))
                            CheckBindings(target, hook, errors);
                    }
                }
                catch (Exception ex) { errors.Add($"{patch.FullName}: {ex.GetBaseException().Message}"); }
            }
            Assert.That(errors, Is.Empty, string.Join(Environment.NewLine, errors));
            var editor = context.LoadFromAssemblyName(new AssemblyName("Assembly-CSharp")).GetType("EFT.UI.EditBuildScreen", true)!;
            var genericTargets = targets.Where(m => m.IsGenericMethod || m.DeclaringType!.IsGenericType);
            Assert.That(genericTargets.Select(m => (m.DeclaringType, m.Name)),
                Is.EqualTo(new[] { (editor.BaseType, "CreateModSlotViews") }),
                "Review shared IL2CPP bodies and sibling callers before patching another generic target.");
            Assert.That(targets.Any(m => m.IsConstructor && m.DeclaringType?.FullName == "EFT.UI.BaseInventoryItemContextInteractions"),
                Is.True, "The inventory context menu calls the base constructor directly when creating its interactions.");
            var liveSelect = targets.SingleOrDefault(m => m.DeclaringType?.FullName == "EFT.InventoryLogic.WeaponModdingManipulation" &&
                m.Name == "Select");
            Assert.That(liveSelect?.GetParameters().Select(p => p.Name), Is.EqualTo(new[] { "item", "slot", "simulate", "error" }),
                "The Modding screen dispatches directly to the concrete selection override for hover and click.");
            Assert.That(targets, Has.Count.EqualTo(45), "Update the runtime patch inventory when the number of EFT targets changes.");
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
