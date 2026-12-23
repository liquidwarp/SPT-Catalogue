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
- The blue broom button below Lock at the lower-left of the stash grid discards gear you have already unlocked.
- Right-click weapon and select `Spawn spare magazines` to create a few copies of the magazine currently fitted to the weapon.

## Debug

The following options are available in the F12 menu for troubleshooting and fun:

- `Unlock all eligible gear` unlocks every eligible gear template for your PMC, including modded items. Larp away!
- `Reset catalogue to currently owned gear` resets your unlocks to what you currently own and nothing else.

## Profile changes

**The mod can be installed and removed without breaking your profile**.

Uninstalling Catalogue leaves your unlocks in the profile. SPT can still load and save it. Reinstall Catalogue to use your unlocks again.

**Enabling `purgeDisabledModdedContent` in the server’s `core.json` permanently deletes unlocks for gear provided by uninstalled mods that is still missing when Catalogue runs.** The F12 catalogue reset also clears unlocks set aside for missing gear.

## Quest notes

- Quests that require you to turn in multiple copies of spawned gear can be completed by repeatedly spawning and unequipping said gear, once it's been unlocked, assuming no FiR requirement.
- Ragman’s Circulate quest requires selling backpacks and tactical rigs. It can't be completed with this mod on its default settings. You can turn off trader sale protection to complete those sales. Or skip the objective with the awesome [Skipper mod](https://sp-mod.com/mod/1343/skipper).
