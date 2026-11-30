using System;
using BepInEx.Configuration;
using EFT;
using UnityEngine;

namespace Liquidwarp.Catalogue.Client;

internal static class Settings
{
    internal static ConfigEntry<bool> ShowStashDiscard;
    internal static ConfigEntry<bool> DiscardParts;
    internal static ConfigEntry<bool> PreventBuying;
    internal static ConfigEntry<bool> PreventFleaBuying;
    internal static ConfigEntry<bool> PreventTraderSelling;
    internal static ConfigEntry<bool> PreventFleaListing;
    internal static ConfigEntry<bool> EarlyWorkbench;
    internal static ConfigEntry<bool> DisableInsurance;
    private static ConfigEntryBase _confirm;
    private static IEftSession _profileSession;

    internal static void Bind(ConfigFile config)
    {
        ShowStashDiscard = config.Bind("Stash", "Show stash discard button", true,
            "Show the Discard unlocked gear button in the PMC’s main stash.");
        DiscardParts = config.Bind("Modding", "Automatically discard replaced parts", true,
            "Discard the fitted part and its contents when you replace it or select NONE in live Modding. After Edit Build assembly, discard parts from the original weapon left loose in the main stash. Loaded magazines and cylinders are kept.");
        EarlyWorkbench = config.Bind("Modding", "Allow Modding and Edit Build before constructing the Workbench", true,
            "Open both editors from the stash before building the Workbench.");
        PreventBuying = config.Bind("Trading", "Prevent buying unlocked gear from traders", true,
            "Block paid Buy-tab deals when the item and every eligible fitted part are unlocked. Fence uses normal prices.");
        PreventFleaBuying = config.Bind("Trading", "Prevent buying unlocked gear on the flea market", true,
            "Block flea purchases from any seller when you can spawn the item and have unlocked all its eligible fitted parts.");
        PreventTraderSelling = config.Bind("Trading", "Prevent selling gear you can spawn to traders", true,
            "Block PMC sales to traders, including Fence, if the sale contains gear you can spawn.");
        PreventFleaListing = config.Bind("Trading", "Prevent listing gear you can spawn on the flea market", true,
            "Block new flea listings if the offer contains gear you can spawn.");
        DisableInsurance = config.Bind("Insurance", "Disable insurance", true,
            "Prevent insuring any item and skip the pre-raid insurance screen.");

        Button(config, "Unlock all eligible gear", "Unlock every eligible gear model, including modded gear.", false);
        Button(config, "Reset catalogue to currently owned gear",
            "Forget past unlocks and rebuild the catalogue from current PMC holdings and their standard weapon parts.", true);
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
        if (entry == _confirm && ReferenceEquals(session, _profileSession))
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
        public Action<ConfigEntryBase> CustomDrawer;
        public bool? HideDefaultButton = true;
        public bool? HideSettingName = true;
    }
}
