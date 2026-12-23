using System;
using BepInEx.Configuration;
using EFT;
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
    private static ConfigEntryBase? _confirm;
    private static IEftSession? _profileSession;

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
        config.Bind("Debug", name, string.Empty, new ConfigDescription(description, null,
            new ConfigurationManagerAttributes { CustomDrawer = entry => Draw(entry, reset) }));
    }

    private static void Draw(ConfigEntryBase entry, bool reset)
    {
        var session = GearClient.DebugSession;
        if (session == null)
        {
            _confirm = null;
            _profileSession = null;
            var enabled = GUI.enabled;
            GUI.enabled = false;
            GUILayout.Button(new GUIContent(entry.Definition.Key, "Available with an active catalogue out of raid."));
            GUI.enabled = enabled;
            return;
        }
        if (entry == _confirm && NativeIdentity.Same(session, _profileSession))
        {
            GUILayout.BeginVertical();
            GUILayout.Label(entry.Description.Description);
            if (GUILayout.Button($"Confirm for {session.Profile.Nickname}"))
            {
                _confirm = null;
                _profileSession = null;
                GearClient.ChangeCatalogue(session, reset);
            }
            if (GUILayout.Button("Cancel"))
            {
                _confirm = null;
                _profileSession = null;
            }
            GUILayout.EndVertical();
        }
        else if (GUILayout.Button(entry.Definition.Key))
        {
            _confirm = entry;
            _profileSession = session;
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
