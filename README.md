# Catalogue

**A seamlessly integrated gear spawner with unlock-based progression.**

*A note on balance: I prefer the customization and gunplay elements of the game. This is an attempt to streamline item management while still keeping interest in extracting alive and having new gear to look forward to. It does significantly alter the economy of the base game.*

- **Obtained gear and attachments are unlocked permanently**, whether extracted with or bought from a trader.
- **Unlock ammunition** by owning five full stacks worth of the same round at once. Unpack ammo boxes first.
- **Unlock consumables (medicine, food, drinks)** by owning five unused items at once.
- **Unlock grenades** by owning five at once.
- **Seamlessly spawn and equip any unlocked items** in the stash quick equip selector, modding, build and preset views.

... or go `F12 > Debug > Unlock all eligible` and play _Battlefield 2015: Tarkov_.

Supporting changes, individually configurable either in server's `settings.json` or the client F12 menu:

- Unlocked gear and consumables repair and refill automatically.
- Trading settings can block buying, selling and listing unlocked items, including ammo and consumables.
- Trader loyalty level currency requirements are disabled, so you level by reputation alone.
- Insurance is unavailable and its pre-raid screen skipped.
- Attachments replaced in modding and build are discarded rather than dropped into the stash.
- Modding and build can be used before constructing the hideout workbench.
- Mod equipped gear from the stash.
- Spawned gear is not marked as found in raid.

## UI

- Stash quick equip selector shows a `Spawn` label on items you have unlocked and can equip directly from there.
- Items that are not yet unlocked, including all their attachments, have a gold `+` on the left side of their icon. Hover it for details.
- The blue broom below Lock discards unlocked stash gear and supplies. Use Lock to keep specific items.
- Right-click a weapon and choose `Spawn ammunition` for three full stacks of a compatible round.
- Choose `Spawn spare magazines` on a weapon to copy its fitted magazine; skipping still locked rounds.
- Right-click a magazine and choose a `Spawn` entry under `Load ammo` to fill its remaining capacity.
- Right-click empty stash or equipment grid space to spawn supplies (consumables, grenades).

## Debug

The following options are available in the F12 menu for troubleshooting and fun:

- `Unlock all eligible` unlocks all eligible gear and supplies for your PMC, including modded items. Larp away!
- `Reset unlocks` rebuilds your catalogue from the gear and supplies you currently own.

## Profile changes

**The mod can be installed and removed without breaking your profile**.

Permanently unlocked gear is stored in your profile, and stays there even after uninstalling the mod.
SPT can still load and save the profile with the catalogue present, and reinstalling the mod restores access to its unlocks as they were.

## Quest notes

- Quests that require you to turn in multiple copies of spawned gear can be completed by repeatedly spawning and unequipping said gear, once it's been unlocked, assuming no FiR requirement.
- Ragman’s Circulate quest requires selling backpacks and tactical rigs. It can't be completed with this mod on its default settings. You can turn off trader sale protection to complete those sales. Or skip the objective with the awesome [Skipper mod](https://sp-mod.com/mod/1343/skipper).
