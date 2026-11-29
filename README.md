# Lootprint

*A seamlessly integrated gear spawner with unlock-based progression*

Buy eligible gear, bring it back to your PMC, or claim it from mail to unlock it permanently. Each unlock automatically examines the item for your PMC and Scav, including standard weapon parts earned with a receiver. Automatic examination grants no XP or Intellect points. You can make free copies even after you lose the original.

Claim mail gear individually or with **Receive All**. Its **NU** tag clears in place once the catalogue confirms the item and its eligible fitted parts are unlocked.

Use EFT’s equipment picker, modding, builds and presets views to create free copies of unlocked equipment. The table describes the default settings.

| In EFT | What you can do |
| --- | --- |
| Inventory and loot tiles | A gold **NU** tab midway down the left edge marks gear you can still unlock, including in PMC and Scav raids. Hover it for **This item or one of its attachments is not yet unlocked!** Fitted parts count, including nested optics and removable armor plates. Gear packed inside a backpack or rig has its own tile. |
| Main stash | Click the trash-can tab directly below Lock on the lower-left edge of the stash grid to **Discard unlocked gear**. It asks for confirmation, then removes gear you can spawn again. It also checks gear stored inside cases, rigs and backpacks. A chambered round goes with a discarded weapon. A loaded magazine, locked attachment or other non-replaceable content keeps its parent. |
| Equipment slot | Select a row tagged **Unlckd** to create and equip a compatible item. Weapons use their standard build. |
| Modding | Fit an owned part or choose **Unlckd** to create a copy. On weapons, armor, and other gear, swapping parts sends a loaded magazine to the stash with its rounds. Other replaced parts, including empty magazines, are discarded with their contents. Remove a part first to keep it. Hover over a blocked part to see the conflict. |
| Edit Build | Open an owned weapon and assemble a preset with your parts and free copies of missing unlocked parts. If you need a weapon, get its **Unlckd** copy from the equipment picker first. EFT stows unused parts and offers to buy any remaining locked shortages. |
| Weapon context menu | Right-click an owned weapon and choose **Spawn spare magazines** to add empty copies of its fitted magazine to your main stash. A 1×1 magazine gives **3** spares, a 1×2 or 1×3 gives **2**, and every other shape gives **1**. A notification confirms how many arrived. |
| Equipment presets | Equip reuses matching builds, down to the attachments, plates, and packed contents. Other builds stay intact. Missing unlocked gear is supplied automatically, and EFT offers to buy the remaining shortages. |
| Trader loyalty | Reach higher loyalty levels with stock and modded traders by meeting their PMC level and standing requirements, even with zero money traded. Trader access quests and offer prices still apply. |
| Trader Buy tab (except Fence) | Pay the usual price or barter cost for gear you haven’t unlocked. You can select and inspect an **Unlckd** offer. **Deal** stays disabled while that offer is selected. Unlocked gear can still serve as payment for other items. |
| PMC trader sales and flea listings | The client blocks selling gear you can spawn, including gear fitted to or packed inside another item. This applies to Fence and flea listings as well. Ammo, medicine and barter goods follow the usual sale rules. |
| Post-raid Scav Sell All | Sell your remaining Scav loadout to Fence at the normal price. Gear you transfer to your PMC follows the PMC sale rules. |

Stash cleanup respects EFT item locks. If a rig holds a loaded magazine, an empty unlocked magazine and an unlocked pistol, the rig and loaded magazine stay. The empty magazine and pistol are discarded. The notification reads **Discarded 2 items, skipped 2**. A whole build discarded together counts as one item. Equipped gear and the sorting table are outside the search.

The equipment picker hides the **Unlckd** option when the item already in that slot matches the catalogue build. An equipped headset hides its duplicate. A helmet with a fitted face shield still leaves the bare helmet available unless the picker offers a matching stash copy. In both the equipment picker and live Modding, an offered stash copy with matching parts and contents also hides the **Unlckd** option.

If an inventory update removes an item while its Modding dropdown is open, the old row shows **This item is no longer available.** Reopen the dropdown to see the current choices.

An empty chamber in the catalogue or an equipment preset accepts a chambered round in the owned weapon. Equip preserves that round. A round specified by the preset must match. Magazine loads, revolver cylinder contents and fitted attachments still distinguish builds. Durability and Found in Raid status do not affect the match.

The PMC sale restriction applies equally to looted, purchased and spawned copies of an unlocked, issuable model. Offers already on the flea can finish normally.

For Ragman’s **Circulate** quest, unlock **50 different backpack or tactical rig models** from his list. Backpacks and rigs count toward one total. Models you unlocked before accepting count, even if you lost the last copy. Duplicates and free copies add no progress. At 50, the quest screen offers turn-in with Ragman. SPT handles completion and awards the usual rewards. If you already started the sale objective, your catalogue supplies your progress. A quest already ready to turn in stays ready.

Weapons use their published default build when one is available and usable. Otherwise the mod chooses the complete offer from a trader other than Fence with the fewest fitted parts, then the lowest loyalty level. A weapon with no complete offer can be issued bare if it already has every vital part. Earning a weapon also earns its standard parts, including on existing profiles. A receiver the catalogue cannot issue keeps its **NU** tab even after you earn it.

In Edit Build, **Unlckd** marks parts that Assemble can supply for free. Choo² Trader Modding’s **Quick Buy Items** makes a paid trader purchase. With WeaponBuilderSearch, newly earned parts appear the next time the slot list opens after a catalogue refresh.

Modding and Edit Build are available from the stash before you construct the Workbench, including the Edit Build button on the bottom menu.

The catalogue picks up gear in your PMC’s equipment and stash, including Scav loot you transfer, collected crafts, and purchases from Fence or the flea. After a flea purchase, **NU** clears from matching offers as soon as the catalogue confirms the item and its eligible fitted parts are unlocked. You can stay on the flea screen. A customized weapon unlocks its standard factory parts alongside the parts you recovered. If another mod changes the stash only on the server while a menu is open, reopen the equipment picker, editor or trader to refresh those unlocks.

Each spawn request needs room in the main stash for the whole batch.

## Server settings

The server waives trader loyalty spending requirements by default. To use the spending thresholds supplied by SPT and your other mods, set `disableTraderCurrencyRequirements` to `false` in `SPT_Runtime/user/mods/Liquidwarp-Lootprint/settings.json` and restart the SPT server. This applies to every PMC on the server, including Fika players. SPT tracks actual turnover in both modes. A trader’s loyalty level can drop after a restart if the reinstated minimum exceeds your turnover. [Default settings file](Server/settings.json)

## F12 settings

Open **F12 → Lootprint** on the player client. All five switches start **on**. Each client installation saves its own choices for all profiles played there. The stash button shows or hides immediately. For other switches, reopen the affected view. EFT initializes the bottom-menu **Edit Build** button when it loads your profile, so reload the profile to refresh that shortcut.

| Turn this switch off | What changes |
| --- | --- |
| Show stash discard button | Hides **Discard unlocked gear** in the main stash and dismisses its open confirmation. Find this switch under **Stash**. |
| Automatically discard replaced parts | Live Modding stows the part you replace. You need room to keep it. |
| Prevent buying unlocked gear from traders | Buy freely issuable gear for the trader’s normal cash or barter price. |
| Prevent selling gear you can spawn | Sell and list gear through EFT’s ordinary trader and flea rules. The sale restriction is entirely local. Mods that submit trades directly to SPT follow SPT’s rules in either mode. |
| Allow Modding and Edit Build before constructing the Workbench | Both editors follow EFT’s Workbench requirement. |

Under **Debug**, confirm **Unlock all eligible gear** to unlock every eligible model, including modded gear, for the active PMC. **Reset catalogue to currently owned gear** forgets historical unlocks and rebuilds the catalogue from equipped gear, stash, sorting table, supported hideout displays and their contents. Both actions work out of raid and update Circulate progress. Reset preserves handbook examinations.

## Profile changes

Permanently unlocked gear is stored in your profile.

After uninstalling the mod, SPT can still load and save the profile with the unlocked catalogue present, and reinstalling the mod restores access to its unlocks.
