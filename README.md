# BottomlessRack

*A seamlessly integrated gear spawner with unlock-based progression*

Buy eligible gear, bring it back to your PMC, or claim it from mail to unlock it permanently. Each unlock automatically examines the item for your PMC and Scav, including standard weapon parts earned with a receiver. Automatic examination grants no XP or Intellect points. You can make free copies even after you lose the original.

Use EFT’s equipment picker, modding, builds and presets views to create free copies of unlocked equipment. The table describes the default settings.

| In EFT | What you can do |
| --- | --- |
| Inspect window | An unlocked item’s description starts with **UNLOCKED**, including when you inspect loot in a raid. |
| Equipment slot | Select a row tagged **Unlocked** to create and equip a compatible item. Weapons use their standard build. |
| Modding | Fit an owned part or choose **Unlocked** to create a copy. On weapons, armor, and other gear, swapping parts sends a loaded magazine to the stash with its rounds. Other replaced parts, including empty magazines, are discarded with their contents. Remove a part first to keep it. Hover over a blocked part to see the conflict. |
| Edit Build | Assemble a weapon preset using owned parts and free copies of missing unlocked parts. Assemble stows removed magazines that still contain ammo. Other unused parts it strips off are discarded with their contents after a successful assembly. Remove a part yourself before assembling if you want to keep it. An unlocked weapon body can also be supplied. EFT offers to buy any remaining locked parts. |
| Weapon context menu | Right-click an owned weapon and choose **Spawn spare magazines** to add empty copies of its fitted magazine to your main stash. A 1×1 magazine gives **3** spares, a 1×2 or 1×3 gives **2**, and every other shape gives **1**. A notification confirms how many arrived. |
| Equipment presets | Equip reuses matching builds, down to the attachments, plates, and packed contents. Other builds stay intact. Missing unlocked gear is supplied automatically, and EFT offers to buy the remaining shortages. |
| Trader loyalty | Reach higher loyalty levels with stock and modded traders by meeting their PMC level and standing requirements, even with zero money traded. Trader access quests and offer prices still apply. |
| Trader Buy tab (except Fence) | Pay the usual price or barter cost for gear you haven’t unlocked. Once you can make a free copy, the offer shows **Unlocked** and the trader disables the deal. You can still use unlocked gear as payment for other items. |
| PMC trader sales and flea listings | The client blocks selling gear you can spawn, including gear fitted to or packed inside another item. This applies to Fence and flea listings as well. Ammo, medicine and barter goods follow the usual sale rules. |
| Post-raid Scav Sell All | Sell your remaining Scav loadout to Fence at the normal price. Gear you transfer to your PMC follows the PMC sale rules. |

In the equipment window and live Modding, the **Unlocked** option is hidden when the picker offers a stash copy with the same parts and contents. For example, an empty magazine matches the empty catalogue magazine. A loaded one does not. A bare scope mount matches only if it has no optic attached. Durability and Found in Raid status do not affect the match.

The PMC sale restriction applies equally to looted, purchased and spawned copies of an unlocked, issuable model. Offers already on the flea can finish normally.

For Ragman’s **Circulate** quest, unlock **50 different backpack or tactical rig models** from his list. Backpacks and rigs count toward one total. Models you unlocked before accepting count, even if you lost the last copy. Duplicates and free copies add no progress. At 50, the quest screen offers turn-in with Ragman. SPT handles completion and awards the usual rewards. If you already started the sale objective, your catalogue supplies your progress. A quest already ready to turn in stays ready.

Weapons use their published default build when one is available and usable. Otherwise the mod chooses the complete trader offer with the fewest fitted parts, then the lowest loyalty level. A weapon with no complete offer can be issued bare if it already has every vital part. Earning a weapon also earns its standard parts, including on existing profiles.

In Edit Build, **Unlocked** marks parts that Assemble can supply for free. Choo² Trader Modding’s **Quick Buy Items** makes a paid trader purchase. With WeaponBuilderSearch, newly earned parts appear the next time the slot list opens after a catalogue refresh.

Modding and Edit Build are available from the stash before you construct the Workbench, including the Edit Build button on the bottom menu.

The catalogue picks up gear in your PMC’s equipment and stash, including Scav loot you transfer, collected crafts, and purchases from Fence or the flea. A customized weapon unlocks its standard factory parts alongside the parts you recovered.

Each spawn request needs room in the main stash for the whole batch.

## Server settings

The server waives trader loyalty spending requirements by default. To use the spending thresholds supplied by SPT and your other mods, set `disableTraderCurrencyRequirements` to `false` in `SPT_Runtime/user/mods/Liquidwarp-BottomlessRack/settings.json` and restart the SPT server. This applies to every PMC on the server, including Fika players. SPT tracks actual turnover in both modes. A trader’s loyalty level can drop after a restart if the reinstated minimum exceeds your turnover. [Default settings file](Server/settings.json)

## F12 settings

Open **F12 → BottomlessRack** on the player client. All four switches start **on**. Each client installation saves its own choices for all profiles played there. After changing a switch, reopen the affected view. EFT initializes the bottom-menu **Edit Build** button when it loads your profile, so reload the profile to refresh that shortcut.

| Turn this switch off | What changes |
| --- | --- |
| Automatically discard replaced parts | Modding and Assemble stow displaced parts. You need room to keep them. |
| Prevent buying unlocked gear from traders | Buy freely issuable gear for the trader’s normal cash or barter price. |
| Prevent selling gear you can spawn | Sell and list gear through EFT’s ordinary trader and flea rules. The sale restriction is entirely local. Mods that submit trades directly to SPT follow SPT’s rules in either mode. |
| Allow Modding and Edit Build before constructing the Workbench | Both editors follow EFT’s Workbench requirement. |

Under **Debug**, confirm **Unlock all eligible gear** to unlock every eligible model, including modded gear, for the active PMC. **Reset catalogue to currently owned gear** forgets historical unlocks and rebuilds the catalogue from equipped gear, stash, sorting table, supported hideout displays and their contents. Both actions work out of raid and update Circulate progress. Reset preserves handbook examinations.

## Profile changes

Permanently unlocked gear is stored in your profile.

After uninstalling the mod, SPT can still load and save the profile with the unlocked catalogue present, and reinstalling the mod restores access to its unlocks.
