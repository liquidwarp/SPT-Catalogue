# Catalogue

**A seamlessly integrated gear spawner with unlock-based progression.**

*I prefer the sandbox and gunplay elements of the game, but was not satisfied with existing softcore options. This is an attempt to simplify gear management while still keeping interest in extracting alive and having new gear to look forward to.*

- **Obtained gear is unlocked permanently.**
- **Freely spawn and equip any unlocked wearables (armor, weapons etc) in the stash quick equip selector, and any unlocked mod in the modding and edit build views.**
- **Standalone build spawn and presets are seamlessly covered.**

## UI changes

- Unlockable items that are not yet unlocked have a gold `+` on the left side of their icon. Hover it for details on the status of the item and its attachments (for example "3 attachments not yet unlocked").
- "Discard unlocked gear" button at the lower-left of the stash grid UI cleans up your stash of items you have unlocked and can freely spawn anew.
- Right-click weapon and select "Spawn spare magazines" to spawn a few copies of the magazine currently fitted to the weapon.

## Gameplay changes and configuration

- Disallow sale and further purchase of unlocked gear (client F12, enabled by default, economy).
- Remove attachments replaced in modding and edit build views (client F12, enabled by default, keep stash clutter down).
- Allow use of modding and edit build without a workbench (client F12, enabled by default, core interface of this mod).
- Disable insurance and skip its pre-raid screen (client F12, enabled by default, useless with this mod).
- Mark spawned gear as found in raid (server JSON, disabled by default).
- Disable trader loyalty level currency requirements (server JSON, unlocked gear can't be sold anymore, enabled by default).

The following options are available in the F12 menu for troubleshooting and fun:
- Unlock all eligible gear will unlock everything loaded to your profile, including from mods. Battlefield 2015: Tarkov.
- Reset catalogue to currently owned gear resets your unlocks to what's currently on your PMC and in your stash and nothing else.

## Profile changes

The mod can be installed and removed without breaking your profile.

Permanently unlocked gear is stored in your profile. After uninstalling the mod, SPT can still load and save the profile with the unlocked catalogue present, and reinstalling the mod restores access to its unlocks.

## Compatibility

- **Choo² Trader Modding 2.1.2**: explicit compatibility patches for unlocked parts to have no price tag and to be excluded from Build Cost and Quick Buy.
- **UI Fixes**: compatible.
- **Equip From Weapon Rack**: compatible.
- **Mod Source**: compatible.
- **Mods adding gear and traders**: compatible.

##  Notes

- Ragman’s **Circulate** quest requires selling backpacks and tactical rigs. You can turn off trader sale protection to complete those sales. Or skip the objective with the awesome [Skipper mod](https://sp-mod.com/mod/1343/skipper).