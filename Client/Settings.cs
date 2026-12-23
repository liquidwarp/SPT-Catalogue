using System;
using BepInEx.Configuration;
using EFT;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace Liquidwarp.Catalogue.Client;

internal static class Settings
{
    // Load binds all entries before patches can read them.
    internal static ConfigEntry<bool> ShowStashDiscard = null!;
    internal static ConfigEntry<bool> DiscardParts = null!;
    internal static ConfigEntry<bool> PreventBuying = null!;
    internal static ConfigEntry<bool> PreventFleaBuying = null!;
    internal static ConfigEntry<bool> PreventTraderSelling = null!;
    internal static ConfigEntry<bool> PreventFleaListing = null!;
    internal static ConfigEntry<bool> EarlyWorkbench = null!;
    internal static ConfigEntry<bool> ModifyEquippedGear = null!;
    internal static ConfigEntry<bool> DisableInsurance = null!;
    private static (ConfigEntryBase Entry, IEftSession Session, GUIContent Label)? _confirm;
    private static Il2CppReferenceArray<GUILayoutOption>? _noOptions;
    private static GUIContent? _cancel;

    internal static void Bind(ConfigFile config)
    {
        ShowStashDiscard = config.Bind("Stash", "Show stash cleanup button", true,
            "Show the broom button for decluterring your stash of unlocked items at the bottom-left of the grid.");
        DiscardParts = config.Bind("Modding", "Automatically discard replaced parts", true,
            "Discard the removed parts from modding or build. Loaded magazines are kept.");
        EarlyWorkbench = config.Bind("Modding", "Allow Modding and Build before constructing the Workbench", true,
            "Enable both screens before building the Workbench.");
        var previous = config.Bind("Modding", "Modify equipped weapons", true);
        config.Remove(previous.Definition);
        ModifyEquippedGear = config.Bind("Modding", "Modify equipped gear", previous.Value,
            "Modify equipped gear out of raid.");
        PreventBuying = config.Bind("Trading", "Prevent buying unlocked gear from traders", true,
            "Block purchase of gear from traders if every eligible part is unlocked.");
        PreventFleaBuying = config.Bind("Trading", "Prevent buying unlocked gear on the flea market", true,
            "Block purchase of gear from the flea if every eligible part is unlocked.");
        PreventTraderSelling = config.Bind("Trading", "Prevent selling gear you can spawn to traders", true,
            "Block sale of gear to traders if it contains any unlocked part.");
        PreventFleaListing = config.Bind("Trading", "Prevent listing gear you can spawn on the flea market", true,
            "Block sale of gear on the flea if it contains any unlocked part.");
        DisableInsurance = config.Bind("Insurance", "Disable insurance", true,
            "Prevent insuring any item and skip the pre-raid insurance screen.");

        Button(config, "Unlock all eligible gear", "Unlock every eligible piece gear currently loaded.", false);
        Button(config, "Reset catalogue to currently owned gear",
            "Forget past unlocks and rebuild the catalogue from gear you currently own.", true);
    }

    private static void Button(ConfigFile config, string name, string description, bool reset)
    {
        GUIContent? label = null, disabled = null, explanation = null;
        config.Bind("Debug", name, string.Empty, new ConfigDescription(description, null,
            new ConfigurationManagerAttributes { CustomDrawer = Draw }));

        void Draw(ConfigEntryBase entry)
        {
            // Bind also runs outside Unity. Create native objects on first draw and reuse them across GUI events.
            var options = _noOptions ??= new(0);
            var session = GearClient.DebugSession;
            if (session == null)
            {
                _confirm = null;
                var enabled = GUI.enabled;
                GUI.enabled = false;
                GUILayout.Button(disabled ??= new GUIContent(name, "Available with an active catalogue out of raid."), options);
                GUI.enabled = enabled;
                return;
            }
            if (_confirm is { } pending && !NativeIdentity.Same(session, pending.Session))
                _confirm = null;
            if (_confirm is { } confirm && entry == confirm.Entry)
            {
                GUILayout.BeginVertical(options);
                GUILayout.Label(explanation ??= new GUIContent(description), options);
                if (GUILayout.Button(confirm.Label, options))
                {
                    _confirm = null;
                    GearClient.ChangeCatalogue(session, reset);
                }
                if (GUILayout.Button(_cancel ??= new GUIContent("Cancel"), options))
                    _confirm = null;
                GUILayout.EndVertical();
            }
            else if (GUILayout.Button(label ??= new GUIContent(name), options))
            {
                _confirm = (entry, session, new GUIContent($"Confirm for {session.Profile.Nickname}"));
            }
        }
    }

    // Configuration Manager reads these fields by name from the entry's description tags.
    private sealed class ConfigurationManagerAttributes
    {
        public required Action<ConfigEntryBase> CustomDrawer;
        public bool? HideDefaultButton = true;
        public bool? HideSettingName = true;
    }
}
