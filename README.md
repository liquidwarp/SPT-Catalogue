# Catalogue

*A seamlessly integrated gear spawner with unlock-based progression*

Buy eligible gear, bring it back to your PMC, or claim it from mail to unlock it permanently. Each unlock automatically examines the item for your PMC and Scav, including standard weapon parts earned with a receiver. Automatic examination grants no XP or Intellect points. You can make free copies even after you lose the original.

Special weapons are excluded from Catalogue unlocks. In stock SPT this covers the ZiD SP-81 signal pistol, every RSP-30 and ROP-30 handheld flare, and the RShG-2 rocket launcher.

Claim mail gear individually or with **Receive All**. Its **+** tag clears in place once the catalogue confirms the item and its eligible fitted parts are unlocked.

Use EFT’s equipment picker, modding, builds and presets views to create free copies of unlocked equipment. The table describes the default settings.

| In EFT | What you can do |
| --- | --- |
| Inventory and loot tiles | Hover the gold **+** to see **Unlocked** or **Not yet unlocked** for the item. If any fitted attachments still need unlocking, their count appears below, for example **3 attachments not yet unlocked**. Nested optics and removable armor plates count. Gear packed inside a backpack or rig has its own tile. This also works in PMC and Scav raids. |
| Main stash | Click the white broom tab directly below Lock on the lower-left edge of the stash grid to **Discard unlocked gear**. It asks for confirmation, then removes gear you can spawn again. It also checks gear stored inside cases, rigs and backpacks. Built-in panels go with their armor, including the four soft panels in a PACA. A chambered round goes with a discarded weapon. A loaded magazine, attachment you have yet to unlock or other non-replaceable content keeps its parent. |
| Equipment slot | Select a row marked **Spawn** to create and equip a copy. In both list and tile views, the full-size tag appears in the upper-left corner behind the item name. If your gear blocks the item, the row is disabled and hovering shows the reason. For example, remove an armored rig that blocks body armor before spawning the armor. Weapons use their standard build. |
| Modding | Choose an attachment from the slot dropdown to fit it. If you select an unlocked part offered by the catalogue, it creates and fits a free copy. Replacing a part or choosing **NONE** discards the fitted part and its contents. A loaded magazine goes to storage with its rounds. Hover over a blocked part to see the conflict. |
| Edit Build | Open **Builds** from the bottom menu and click **Assemble** to add a new weapon to your main stash with fresh copies of its unlocked attachments already fitted. Your other weapons and loose parts stay where they are. Right-click a weapon and choose **Edit Build** to refit that copy using its attachments, loose stash parts and free copies of missing unlocked parts. A green card marks a missing part listed by a trader at your loyalty level. A red cart marks a missing part without such a listing. |
| Weapon context menu | Right-click an owned weapon and choose **Spawn spare magazines** to add empty copies of its fitted magazine to your main stash. A 1×1 magazine gives **3** spares, a 1×2 or 1×3 gives **2**, and every other shape gives **1**. A notification confirms how many arrived. |
| Equipment presets | Equip reuses matching builds, down to the attachments, plates, and packed contents. Other builds stay intact. Missing unlocked gear is supplied automatically, and EFT offers to buy the remaining shortages. |
| Trader loyalty | Reach higher loyalty levels with stock and modded traders by meeting their PMC level and standing requirements, even with zero money traded. Trader access quests and offer prices still apply. |
| Trader Buy tab (except Fence) | An offer shows **NLCKD** and disables **Deal** once you’ve unlocked the item and every eligible fitted part. Hover the blocked offer or **Deal** to see **Already unlocked** on the first line and **Spawn it from equipment or modding screens** on the second. With Mod Source installed, known item and offer origins appear above the hint. If only an optic on a rifle or a plate on a rig is new to you, you can buy the whole build for its full price or barter cost. You can inspect any offer and use unlocked gear as barter payment. |
| Flea purchases | Buy from simulated sellers and traders when the item or an eligible fitted part still needs unlocking. Once you can spawn the item and have all its fitted unlocks, the purchase button reads **NLCKD**. Hover it to see where to spawn the item. The offer and price stay visible. Loose ammo, meds and barter goods use the usual purchase rules. |
| PMC trader sales and flea listings | The client blocks selling gear you can spawn, including gear fitted to or packed inside another item. This applies to Fence and flea listings as well. Ammo, medicine and barter goods follow the usual sale rules. |
| Post-raid Scav Sell All | Sell your remaining Scav loadout to Fence at the normal price. Gear you transfer to your PMC follows the PMC sale rules. |
| Insurance | You can’t insure items, and raid preparation skips the insurance screen. SPT still handles returns for gear you insured earlier. |

Stash cleanup respects EFT item locks. If a rig holds a loaded magazine, an empty unlocked magazine and an unlocked pistol, the rig and loaded magazine stay. The empty magazine and pistol are discarded. The notification reads **Discarded 2 items, skipped 2**. A whole build discarded together counts as one item. Equipped gear and the sorting table are outside the search.

In the equipment picker, choose a stash weapon to equip that copy, or choose **Spawn** to equip a fresh standard build. To make several, move each equipped copy into the stash and select **Spawn** again. A matching item already equipped in the selected slot hides its duplicate row. Live Modding shows compatible stash copies of the fitted model, including copies with different attachments. If the fitted part or an offered stash copy matches the catalogue build, it covers the free option. For removable armor plates, only a fresh plate covers that option. You can spawn and fit the same unlocked model if yours is damaged or repaired to a reduced maximum. Magazines have their own rule. Each offered magazine keeps its own row, and an unlocked model also has a free empty copy.

If an inventory update removes an item while its Modding dropdown is open, the old row shows **This item is no longer available.** Reopen the dropdown to see the current choices.

An empty chamber in the catalogue or an equipment preset accepts a chambered round in the owned weapon. Equip preserves that round. A round specified by the preset must match. Magazine loads, revolver cylinder contents and fitted attachments still distinguish builds. Equipment presets and the equipment picker ignore durability and Found in Raid status when matching builds.

Trader sales and flea listings have separate switches under **F12 → Catalogue → Trading**. Both apply equally to looted, purchased and spawned copies of a model you can spawn. Offers already on the flea can finish normally. Mods that submit trades directly to SPT follow SPT’s own rules.

Ragman’s **Circulate** requires selling backpacks and tactical rigs. You can turn off trader sale protection to complete those sales while keeping flea listings protected. To skip Circulate, use [Skipper for SPT](https://sp-mod.com/mod/1343/skipper).

Weapons use their published default build when one is available and usable. Otherwise the mod chooses the complete offer from a trader other than Fence with the fewest fitted parts, then the lowest loyalty level. A weapon with no complete offer can be issued bare if it already has every vital part. Earning a weapon also earns its standard parts, including on existing profiles. A receiver the catalogue cannot issue keeps its **+** tab even after you earn it.

In Edit Build, selecting a part previews it. **Assemble** supplies missing unlocked parts for free. Standalone Builds needs only enough stash space for the assembled weapon. If some attachments are locked, you can search for them or assemble with the parts available. When refitting an owned weapon, EFT needs space to put removed parts down. Reused attachments, locked items, and parts stripped from an incoming stash mount are kept. A magazine or cylinder that started loaded is kept even if EFT unloads it. With Choo² Trader Modding, unlocked parts have no price tag and add nothing to **Build Cost**. **Quick Buy Items** buys only the remaining parts on its shopping list. With WeaponBuilderSearch, newly earned parts appear the next time the slot list opens after a catalogue refresh.

Modding and Edit Build are available from the stash before you construct the Workbench, including the Edit Build button on the bottom menu.

The catalogue picks up gear in your PMC’s equipment and stash, including Scav loot you transfer, collected crafts, and purchases from Fence or the flea. After a flea purchase, **+** clears from matching offers as soon as the catalogue confirms the item and its eligible fitted parts are unlocked. You can stay on the flea screen. A customized weapon unlocks its standard factory parts alongside the parts you recovered. If another mod changes the stash only on the server while a menu is open, reopen the equipment picker, editor or trader to refresh those unlocks.

Each spawn request needs room in the main stash for the whole batch.

## Server settings

The SPT server stops during startup if Catalogue’s `settings.json` is missing, unreadable, or malformed. Restore the packaged file or correct the reported error, then restart. A valid empty object (`{}`) uses both defaults.

To mark newly spawned Catalogue gear as **Found in Raid**, set `spawnedGearFoundInRaid` to `true` in `SPT_Runtime/user/mods/Liquidwarp-Catalogue/settings.json` and restart the SPT server. It defaults to `false`. The setting covers all players and applies to each new copy, including fitted parts and spare magazines. Gear you already own keeps its status.

The server waives trader loyalty spending requirements by default. To use the spending thresholds supplied by SPT and your other mods, set `disableTraderCurrencyRequirements` to `false` in `SPT_Runtime/user/mods/Liquidwarp-Catalogue/settings.json` and restart the SPT server. This applies to every PMC on the server, including Fika players. SPT tracks actual turnover in both modes. A trader’s loyalty level can drop after a restart if the reinstated minimum exceeds your turnover. [Default settings file](Server/settings.json)

## F12 settings

Open **F12 → Catalogue** on the player client. All eight switches start **on**. Each client installation saves its own choices for all profiles played there. The stash button and flea purchase controls update immediately. For other switches, reopen the affected view. EFT initializes the bottom-menu **Edit Build** button when it loads your profile, so reload the profile to refresh that shortcut.

| Turn this switch off | What changes |
| --- | --- |
| Show stash discard button | Hides **Discard unlocked gear** in the main stash and dismisses its open confirmation. Find this switch under **Stash**. |
| Automatically discard replaced parts | Live Modding stows the fitted part when you replace it or choose **NONE**. Edit Build keeps all parts EFT stows during assembly. |
| Prevent buying unlocked gear from traders | Buy freely issuable gear for the trader’s normal cash or barter price. |
| Prevent buying unlocked gear on the flea market | Buy unlocked gear from any flea seller at the listed price. The **+** badge still marks missing unlocks. |
| Prevent selling gear you can spawn to traders | Sell spawnable gear to traders who buy it, including Fence. |
| Prevent listing gear you can spawn on the flea market | List spawnable gear that meets the flea market’s ordinary requirements. |
| Allow Modding and Edit Build before constructing the Workbench | Both editors follow EFT’s Workbench requirement. |
| Disable insurance | Under **Insurance**, turn this off to insure eligible gear and use the pre-raid insurance screen. If you also use FeatureTweaks, turn off its insurance restriction too. |

Under **Debug**, confirm **Unlock all eligible gear** to unlock every eligible model, including modded gear, for the active PMC. **Reset catalogue to currently owned gear** forgets historical unlocks and rebuilds the catalogue from equipped gear, stash, sorting table, supported hideout displays and their contents. Both actions work out of raid. Reset preserves handbook examinations.

## Profile changes

Permanently unlocked gear is stored in your profile.

After uninstalling the mod, SPT can still load and save the profile with the unlocked catalogue present, and reinstalling the mod restores access to its unlocks.
