# Catalogue

**A seamlessly integrated gear spawner with unlock-based progression.**

*A note on balance: I prefer the customization and gunplay elements of the game. This is an attempt to streamline item management while still keeping interest in extracting alive and having new gear to look forward to. It does significantly alter the economy of the base game.*

- **Obtained gear and attachments are unlocked permanently**, whether extracted with or bought from a trader.
- **Seamlessly spawn and equip any unlocked items** in the stash quick equip selector, modding, build and preset views.

... or go `F12 > Debug > Unlock all eligible gear` and play _Battlefield 2015: Tarkov_.

Supporting changes, individually configurable:

- Sale and further purchase of unlocked gear is disallowed.
- Trader loyalty level currency requirements are disabled, so you level by reputation alone.
- Insurance is unavailable and its pre-raid screen skipped.
- Attachments replaced in modding and build are discarded rather than dropped into the stash.
- Modding and build can be used before constructing the hideout workbench.
- Spawned gear is not marked as found in raid.

## UI

- Stash quick equip selector shows a `Spawn` label on items you have unlocked and can equip directly from there.
- Items that are not yet unlocked, including all their attachments, have a gold `+` on the left side of their icon. Hover it for details.
- Button with a broom icon at the lower-left of the stash grid UI discards items you have already unlocked from your stash to declutter.
- Right-click weapon and select `Spawn spare magazines` to create a few copies of the magazine currently fitted to the weapon.

## Debug

The following options are available in the F12 menu for troubleshooting and fun:

- `Unlock all eligible gear` will unlock everything that can to your profile, including from mods. Larp away!
- `Reset catalogue to currently owned gear` resets your unlocks to what you currently own and nothing else.

## Profile changes

**The mod can be installed and removed without breaking your profile**.

Permanently unlocked gear is stored in your profile, and stays there even after uninstalling the mod.
SPT can still load and save the profile with the catalogue present, and reinstalling the mod restores access to its unlocks as they were.

## Compatibility

The following mods have explicit compatibility built into Catalogue:

- **Choo² Trader Modding 2.1.2**: explicit compatibility patches for unlocked parts to have no price tag and to be excluded from Build Cost and Quick Buy.

The following mods have been tested to be compatible on their default settings:

- **UI Fixes**
- **Equip From Weapon Rack**
- **Mod Source**
- **Mods adding gear and traders**
- **Unload All Magazines**

## Quest notes

- Quests that require you to turn in multiple copies of spawned gear can be completed by repeatedly spawning and unequipping said gear, once it's been unlocked, assuming no FiR requirement.
- Ragman’s Circulate quest requires selling backpacks and tactical rigs. It can't be completed with this mod on its default settings. You can turn off trader sale protection to complete those sales. Or skip the objective with the awesome [Skipper mod](https://sp-mod.com/mod/1343/skipper).