# Lootprint

This design gives each PMC in SPT 4.1 a permanent equipment catalogue. The first time the player acquires eligible gear, it unlocks for use in EFT’s equipment picker, Modding, and Edit Build. The unlock survives the loss of the last copy.

For example, extract with a customized rifle and the weapon-slot picker gains one **Unlocked** entry for its standard build. The parts fitted to that build unlock immediately, even if the recovered rifle used different parts. The recovered optic and mount also become individual choices in Modding and Edit Build, even after the player loses the rifle in another raid.

## F12 configuration

The player’s F12 menu exposes five switches, all **on** by default, and two one-shot Debug buttons. Feature descriptions below use the defaults. [Client settings](../Client/Settings.cs)

### Gameplay switches

| F12 setting | On | Off |
| --- | --- | --- |
| Show stash discard button | Display **Discard unlocked gear** in the PMC stash. | Hide the button immediately and dismiss an open confirmation. A confirmed cleanup can finish. |
| Automatically discard replaced parts | Live Modding discards displaced parts after a successful swap. Edit Build needs room to stow all removed parts before discarding unused ones. Both keep loaded magazines. Assemble can stow a cylinder’s rounds separately. | Store displaced parts from swaps and unused parts from assembly. A mount displaced in live Modding keeps its optic. If storage is full, report the placement failure. |
| Prevent buying unlocked gear from traders | Show **Unlocked** and block cash and barter deals for an offer whose root the PMC can issue. Fence uses its ordinary purchase rules. | Show the trader’s price or barter requirements and allow the paid deal. Eligible gear delivered by the deal still earns unlocks. |
| Prevent selling gear you can spawn | Block PMC trader sales, including Fence, and new flea listings when an offered item or any fitted or packed item is unlocked and issuable. Apply the same rule to every copy, regardless of Found in Raid status. | Use the trader’s or flea market’s ordinary sale rules. Post-raid Scav **Sell All** uses its normal payout in either mode. |
| Allow Modding and Edit Build before constructing the Workbench | Grant early access from the stash context menu and the bottom-menu Edit Build button. | Use EFT’s Workbench bonus for both entry points. |

All five switches live in the player’s BepInEx config. Their values apply to every PMC played from that client installation. Each Fika player can choose their own settings. [Plugin](../Client/Plugin.cs)

Stash button visibility updates on the config entry’s change event. Players reopen the affected view for other switches. EFT reads the current setting when binding trader offers, quoting a sale, or checking Workbench access. Deal and sale submission also read the switch at click time. A swap or assembly uses the discard choice made at its start through completion. [Stash button](../Client/StashDiscardButton.cs) · [Live swaps](../Client/Selectors.cs) · [Assembly cleanup](../Client/AssemblyDiscards.cs) · [Trader UI](../Client/TraderPurchases.cs) · [Workbench hooks](../Client/WorkbenchAccess.cs)

The local sale check uses the active PMC’s issuable catalogue. Opening a trader or the flea listing window refreshes that catalogue. While a read is pending, confirming a sale of eligible gear prompts the player to retry. Every submission checks the current setting and the entire offered item tree. [Client sale checks](../Client/GearSales.cs) · [Catalogue refresh](../Client/GearClient.cs)

Direct trader sales and flea listings follow SPT’s own rules. The server inventory hook tracks acquisitions and seeds the Circulate counter on acceptance. [Inventory action hook](../Server/Lifecycle.cs)

### Debug actions

Enable the buttons out of raid once the active PMC’s catalogue is available. Show a confirmation naming that PMC and explaining the effect. Each click sends a one-shot command to the SPT server, which resolves the PMC from the session and updates the profile’s unlock ledger.

- **Unlock all eligible gear** adds every eligible template in the loaded database, including modded gear, in one update. Use normal discovery and examination rules. The picker offers only issuable builds. The action creates zero inventory items. [Eligibility and recipes](../Server/GearDefinitions.cs)
- **Reset catalogue to currently owned gear** replaces the template set with one discovery pass over equipment, stash, sorting table and supported hideout displays, including nested contents and standard parts earned with a weapon. Historical unlocks outside that set are lost. Preserve handbook knowledge and the last spawn receipt so a retried grant cannot issue a duplicate. [Ownership roots](../Server/Discovery.cs) · [Unlock ledger](../Server/UnlockLedger.cs)

Each Debug command runs on EFT’s inventory queue and saves the profile before acknowledgement. The ledger’s revision starts at zero and advances once per change to the set of unlocked templates. A client holding that revision can reuse its cached templates and weapon builds. A reset that replaces one unlocked model with another advances the revision even when the total is the same. The client orders the command and its catalogue refresh after outstanding reads. Sending a reset invalidates the cached revision, so spawning resumes after a successful full read. [Server catalogue](../Server/GearService.cs) · [Client cache](../Client/GearClient.cs)

Both actions feed Ragman’s **Circulate** through its existing catalogue counter. Unlock All can make the quest ready to turn in. Reset recomputes an active catalogue objective from retained models. Preserve completed quests and the existing credit for a turn-in earned under the old sale objective. The sale switch has no bearing on the 50-model objective. [Quest progress](../Server/CirculateQuest.cs)

### F12 verification

- Toggle **Show stash discard button** with the stash open, including while its confirmation is visible. Check that hiding dismisses the prompt without a deletion, showing restores one button, and the saved preference applies on reopening the stash.
- Exercise both discard settings with an owned and a catalogue replacement, a mount with an optic, a loaded magazine, a loaded cylinder, and a full stash. Check live swaps and Assemble, including failed operations and switching F12 during an assembly.
- Change the buy switch, reopen the trader and check pricing, selection, barter payment, Fence and post-purchase discovery. Check the stash context menu after reopening it and the taskbar shortcut after reloading the profile at Workbench levels zero and one.
- Use two clients with opposite sale settings. Check a nested free copy, newly acquired gear, an unissuable receiver, a mixed sale and Scav **Sell All**. Toggle with a sale staged and check that a direct server submission follows ordinary SPT rules. Switch profiles on one installation and verify the switch follows the client while the unlocks follow the PMC.
- Unlock all, then reset a PMC with nested gear and a rack weapon. Check the resulting catalogue, Circulate counter, handbook and last spawn receipt after reload. Test a late poll and a catalogue count returning to its previous value. Run the existing build and test suite, then exercise the F12 buttons in the player client. [Automated test suite](#automated-test-suite)

## Trader loyalty progression

By default, every trader loyalty level has a minimum trade turnover of zero. Lootprint limits repeat gear purchases and PMC sales, both of which normally build turnover. A PMC can reach Prapor LL2 at level 15 and 0.20 standing with ₽0 traded. Trader access quests, PMC level and standing still govern progression. Offers at a newly earned tier carry their own price, barter, quest and purchase-limit rules. Buying eligible gear earns the usual catalogue unlock.

### Server and client behavior

The server reads `disableTraderCurrencyRequirements` from `settings.json` beside the mod’s server DLL at startup. A missing file or omitted key uses the shipped default of `true`. Setting it to `false` skips the edit. If the file is malformed or unreadable, the server logs a warning and uses the loaded trader requirements for that run. [Server settings loader](../Server/ServerSettings.cs) · [Default settings](../Server/settings.json)

The `IOnLoad` callback runs at `TypePriority = int.MaxValue`, after ordinary trader registration and post-load edits. It visits every trader in `TradersTable` and sets `MinSalesSum` to zero on each existing `Base.LoyaltyLevels` row. This covers custom IDs, currencies and tier counts. A mod that replaces a trader’s base after this pass supplies new thresholds. [SPT startup order](https://github.com/SP-Tushonka/server-csharp/blob/4.1.6/Libraries/SPTushonka.Server.Core/DI/OnLoadOrder.cs) · [Startup callback execution](https://github.com/SP-Tushonka/server-csharp/blob/4.1.6/Libraries/SPTushonka.Server.Core/Services/Hosted/SPTStartupHostedService.cs#L40-L58) · [Loyalty row fields](https://github.com/SP-Tushonka/server-csharp/blob/4.1.6/Libraries/SPTushonka.Server.Core/Models/Eft/Common/Tables/Trader.cs#L180-L209)

SPT’s trader-settings request reads these same bases and calls `TraderHelper.LevelUp` for each trader. A returning PMC who already qualifies can therefore advance on the next login, before making a deal. SPT keeps recording actual turnover in `TradersInfo[traderId].SalesSum`. After removing the feature and restarting, SPT uses the thresholds supplied by the remaining mods. A reinstated minimum can lower the tier on recalculation if actual turnover falls short. The design needs no profile migration. [Trader settings and recalculation](https://github.com/SP-Tushonka/server-csharp/blob/4.1.6/Libraries/SPTushonka.Server.Core/Helpers/Traders/TraderHelper.cs#L92-L109) · [Level calculation](https://github.com/SP-Tushonka/server-csharp/blob/4.1.6/Libraries/SPTushonka.Server.Core/Helpers/Traders/TraderHelper.cs#L331-L359) · [Payment accounting](https://github.com/SP-Tushonka/server-csharp/blob/4.1.6/Libraries/SPTushonka.Server.Core/Services/Commerce/PaymentService.cs)

The installed 4.1.6 EFT client compares the received threshold in `TraderLoyaltyLevel.MeetsRequirements`. For the next tier, `TradingPlayerPanel.UpdateStats` clears the money target when it is zero, and `TraderTooltip.Show` can display zero as satisfied. The server supplies the rule to every Fika player through the existing trader-settings response. The implementation fits entirely in the SPT server component.

### Server Value Modifier compatibility

The installed SVM 2.2.3 `main` preset has its Traders section and **Disable trader currency requirement** (`TradersCurrency`) enabled. Its separate level and standing switches are off. SVM iterates the whole `TradersTable` available at that moment and sets `MinSalesSum = 0` on each loyalty row. The player’s recorded turnover plays no part in that edit. [SVM setting](https://github.com/GhostFenixx/svm-csharp/blob/2.2.3/Greed/UserControls/Traders.xaml#L70-L75) · [SVM loyalty loop](https://github.com/GhostFenixx/svm-csharp/blob/2.2.3/ServerValueModifier/Sections/Traders.cs#L138-L158)

SVM 2.2.3 runs that loop once at `OnLoadOrder.Preload + 5`. The reviewed development revision uses the same loop at `Preload + 10`. Scorpion registers later at `OnLoadOrder.TraderRegistration`, so its ₽500,000 LL2 threshold misses either pass. Keep Lootprint’s end-of-startup pass independent of SVM. Writing zero again has the same result for Prapor, while the later pass also reaches Scorpion and other newly registered traders. [SVM 2.2.3 startup](https://github.com/GhostFenixx/svm-csharp/blob/2.2.3/ServerValueModifier/MainClass.cs#L38-L78) · [Development revision](https://github.com/GhostFenixx/svm-csharp/blob/10957bc849dc6be7b4a3de60f63331e954401fbf/ServerValueModifier/MainClass.cs#L19-L20) · [Scorpion registration](https://github.com/acidphantasm/scorpion-csharp/blob/7d1bed766f859f227680377acc1e20c8f97b09bf/Server/Scorpion.cs#L19-L20)

### Installed trader examples

These are the shipped definitions under `SPT_Runtime/user/mods` in the 4.1.6 Fika installation. Use them as test cases. The implementation reads each mod’s effective in-memory definition.

| Installed trader | Expected behavior |
| --- | --- |
| Scorpion 1.1.1 (`acidphantasm-scorpion/data/base.json`) | LL2 requires PMC level 15 and 0.30 standing. Waive its ₽500,000 turnover and the ₽1.5m and ₽3m thresholds at LL3 and LL4. Scorpion’s separate `RemoveLoyaltyRestriction` option sets offer tiers to LL1 and is off in the installation. Preserve its chosen offer tiers. [Scorpion’s offer settings](https://github.com/acidphantasm/scorpion-csharp/blob/7d1bed766f859f227680377acc1e20c8f97b09bf/Server/Scorpion.cs#L136-L142) |
| Badger, Epic’s All In One 5.0.4 (`EpicRangeTime-Epic's All In One/db/TraderBadger/Base.json`) | Mechanic’s **Stranded** quest still unlocks Badger. After that, a level 28 PMC at 0.13 standing qualifies for LL2 with $0 traded. The original LL2–LL4 thresholds are $2,500, $7,500 and $22,500. |
| Hideout Harry 3.1.2 (`acidphantasm-harryhideout/data/base.json`) | His only tier already requires ₽0. He keeps one tier. Stock Fence provides a second zero-turnover case with a real promotion at 6.00 standing. |

### Loyalty verification

The packaged server callback was checked against in-memory copies of all 15 installed trader definitions on SPT 4.1.6, including Scorpion, Badger and Harry. With the setting on, all 46 tiers required zero turnover and every other trader field matched its input. With the setting off, all 15 definitions matched their inputs. SPT’s loyalty calculation promoted Prapor, Scorpion and Badger from LL1 to LL2 at zero turnover. Each stayed at LL1 when the PMC fell one level or 0.01 standing short.

The regression suite covers the startup setting, absent and empty tier lists, custom trader IDs, and SPT’s trader-settings and assortment checks at the level and standing boundaries. The Scorpion and Badger cases use their installed definitions when available. [Trader loyalty tests](../Tests/TraderLoyaltyTests.cs)

- Load the stock and installed example definitions into a test table. Add a trader under a fresh ID during post-load and include an empty tier list. Compare the result with the originals. Every `MinSalesSum` must be zero, every other field must match, and a second pass must give the same result.
- Exercise SPT’s trader-settings and assort requests with fresh and existing PMCs. For Prapor and Scorpion, test zero turnover exactly at the level and standing boundaries, then one level or 0.01 standing below. Check that an ordinary LL2 offer appears only for qualifying PMCs and that a quest-locked offer still needs its quest. Repeat with Badger before and after his unlock and Fence on either side of 6.00 standing. [SPT assort filtering](https://github.com/SP-Tushonka/server-csharp/blob/4.1.6/Libraries/SPTushonka.Server.Core/Helpers/Traders/TraderAssortHelper.cs#L42-L104)
- In the player client, compare the dealer panel and tooltip with the returned tier on first login. Start with recorded turnover below the old minimum, make an allowed trade and check its normal price and turnover credit. Reconnect and verify the total, acquired gear and catalogue unlocks.
- With SVM’s currency switch alone, check that Prapor’s LL2 turnover target is ₽0 and Scorpion’s is ₽500,000. Lootprint alone or together with SVM should give both traders a ₽0 target. Restart with both features disabled and verify their shipped targets of ₽750,000 and ₽500,000 against the same recorded turnover.

## Discard unlocked gear

The PMC’s main stash has a trash-can tab directly below Lock on the lower-left edge of the grid. Hovering shows **Discard unlocked gear**. Clicking opens EFT’s confirmation window.

> This will discard all gear that you have unlocked and can spawn again for free on the equipment, modding and preset views. Are you sure?

Cancel, Escape, or closing the window leaves the stash intact. Confirm runs the action once. When the server confirms the result, show one EFT notification in the form `Discarded x items, skipped y`, including when both counts are zero.

### Which items count

Start in the main stash grid. A piece of gear stored in a grid is a candidate for removal with its entire tree. When a candidate must stay, continue searching its inventory grids. A rig holding a loaded magazine can still yield an empty unlocked magazine or pistol. Fitted attachments stay with their parent. Any item template can supply a storage grid, including modded items and nested cases. An EFT inventory lock protects the item and all its contents. Worn equipment, the sorting table, hideout displays, mail and Scav inventory are outside the search. [Stash traversal](../Server/StashCleanup.cs)

The candidate, its fitted parts and its packed contents must all be in the PMC’s freely issuable catalogue, with one exception for this stash action. **A chambered round can be discarded with the weapon.** Exempt only the ammunition item occupying a slot declared in its parent template’s `Chambers`. Continue checking the rest of the tree. A single round in a fitted or packed magazine protects the whole candidate. This includes revolver cylinders, which EFT models as magazines with individual round slots. [Weapon slot definitions](../Server/WeaponRecipes.cs) · [Magazine and cylinder fixtures](../Tests/Test-Contracts.ps1)

The server builds the issuable catalogue from earned template IDs filtered through `GearDefinitions.CanIssue`. Medicine keeps its enclosing rig, a locked optic keeps its mount, and a built-in insert keeps its armor. Built-in inserts are supplied with armor but excluded from individual unlocks. [Catalogue filter](../Server/GearService.cs) · [Gear families and exclusions](../Shared/GearCategories.cs) · [Issuance recipes](../Server/GearDefinitions.cs)

Each discarded tree counts once, regardless of attachment count, packed gear or stack size. Each gear item examined separately in a grid and retained adds one skip. A rig kept because of a loaded magazine in its grid contributes two skips, one for each. An earned receiver without a usable recipe counts as skipped. Storage cases and loose non-gear such as cash or ammo contribute to neither count. Looted, bought and spawned copies use the same rule. Discarding the last physical copy preserves the unlock.

### Implementation

- The existing `InventoryScreen.Show` postfix binds the tab for the screen’s lifetime. EFT hides the stash heading when search is available. The tab uses the Lock control’s normal button face and sits immediately after Lock in the shared vertical layout. Unload All Magazines inserts its own button immediately before Sort. Either insertion order gives Lock, discard, unload, Sort. Each mod changes visibility and click handlers on its own tab. Confirmation rechecks the active controller and PMC. [Stash hook](../Client/Selectors.cs) · [Discard tab](../Client/StashDiscardButton.cs) · [Unload All Magazines v2.2.1 placement](https://github.com/maschine34675/UnloadAllMagazines/blob/v2.2.1/Patches/UnloadAllMagazinesButtonPatch.cs#L35-L94)
- SPT 4.1.6 registers the trash-can sprite under `modding screen icons/icon_trash`. The earlier `Icons/icon_trash` lookup left the cloned tab showing a solid square. Check the silhouette before hovering and again after reopening Gear. [Discard tab](../Client/StashDiscardButton.cs)
- One item event runs under the session’s inventory lock after earlier queued operations. The server indexes items by parent, plans disjoint roots, then calls SPT’s removal helper against staged inventory and insurance lists. [Item-event routing](../Server/Routers.cs) · [Cleanup plan](../Server/StashCleanup.cs)
- The profile save publishes those lists with the last cleanup sequence, request ID, deleted root IDs and skipped count. The client reads the matching receipt after EFT applies the item delta. Replaying that request sends the original deletion IDs to repair a missed response. Stale or conflicting requests produce an error. [Persistence](../Server/GearService.cs) · [Client acknowledgement](../Client/GearClient.cs)

### Acceptance checks

- Open the PMC stash with search available. With Unload All Magazines enabled, check the order from top to bottom is Lock, trash can, unload, Sort. With it absent, Sort follows the trash can. Hover the trash can, click it and cancel. Check that Lock mode keeps its prior state. Toggle the F12 setting and reopen the Gear tab to check spacing and that only one trash can appears.
- Put an empty unlocked magazine inside a storage case. Beside the case place an unlocked mount with an unlocked optic, a fully unlocked rifle with only a chambered round, an unlocked rig holding a magazine with one round, and loose cash. Expect `Discarded 3 items, skipped 2`. After reopening the profile, verify that the rifle and its chambered round are gone and the rig still holds the same magazine and round. Add an empty unlocked magazine and pistol to the retained rig and repeat. Expect `Discarded 2 items, skipped 2`. [Cleanup tests](../Tests/StashCleanupTests.cs)
- Repeat with the same rifle holding both a chambered round and a round in its fitted magazine. The entire rifle and both rounds must survive. Empty the magazine and fit a locked optic. The optic must still protect the rifle and its chambered round.
- Repeat with a deeply nested locked attachment, medicine in a backpack, a loaded cylinder, armor with an integral insert, an unissuable receiver and an item protected by EFT’s lock. Check that each protected item stays in place and that safe gear in the backpack’s other cells can still be removed. Unload the cylinder and confirm it can now be discarded if otherwise eligible.
- Cancel and press Escape on separate attempts. Reopen the stash, double-click Confirm, and test an empty stash. Queue a move to the sorting table or load a round before confirmation. Check equipped gear and hideout displays, recover a lost reply after acquiring another eligible item, and spawn a fresh copy of a discarded model from its usual menu.

### Chamber handling in gear comparisons

The equipment picker and live Modding use `PresetItems.SameBuild(plan, owned)` to decide whether a stash copy covers an **Unlocked** row. The equipment picker also checks the item in the selected slot. Equipment preset preview and Equip use the same matcher to find and move a complete owned item. Edit Build’s dropdown groups entries by template ID. [Selector rows](../Client/Selectors.cs) · [Preset matching and transfer](../Client/PresetItems.cs)

For these comparisons, treat an empty chamber in the catalogue preview or saved preset as allowing either an empty chamber or a chambered round in the owned item. If a preset specifies a round, require that ammunition type in that chamber for a complete match. Apply the rule per declared `IWeapon.Chambers` slot, including on a fitted launcher. Keep comparing attachments, packed items, magazine load order and quantity, and revolver cylinder contents. Matching reads the items. Equipping a match moves the physical copy with its round still in place.

**Verification.** With a standard rifle whose only difference from the catalogue is its chambered round, expect the equipment picker to show the owned rifle once and suppress the free row. Repeat in live Modding with a chambered launcher. Equip an otherwise identical empty-chamber preset twice and verify the same rifle and round IDs survive both times without a grant. Save a preset with a specific round and test a matching round, an empty chamber and a different round. Only the matching round satisfies that chamber. Repeat with an extra round in a magazine or cylinder to verify it still prevents a complete match. [Equipment preset fixtures](../Tests/Test-EquipmentPresets.ps1)

## Inventory tabs for gear still to unlock

A small gold **NU** tab midway down an inventory tile’s left edge means an eligible item or one of its eligible fitted attachments is missing from the PMC’s spawnable catalogue. This applies to loot in PMC and Scav raids regardless of Found in Raid status. The **Unlocked** labels in equipment pickers, Modding, Edit Build and trader offers describe what the PMC can obtain for free. [Unlock rules](#what-earns-an-unlock)

| Item on the tile | Show NU? |
| --- | --- |
| Eligible loose item or bare receiver | Yes until the template appears in the PMC’s spawnable catalogue. |
| Unlocked rifle with an unlocked mount and a still-locked optic fitted to the mount | Yes. Removing the optic clears the rifle’s badge if every other fitted part is earned. A fitted magazine counts, including when empty. |
| Armor or armored rig with a still-locked removable plate | Yes. An integral soft-armor insert or a spare plate carried in the rig’s grid cannot trigger it. |
| Unlocked backpack or rig holding a still-locked scope | The bag or rig stays unmarked. The scope gets its own badge when its tile is visible. |
| Build whose eligible templates are all spawnable, loose ammunition or quest-only item | No. |

### Placement and hover

Center the tab vertically on the left edge of the tile’s info panel, two UI units inside the tile. Use gold **NU** lettering on a compact dark backing, about the size of EFT’s Found in Raid checkmark. Keep the lettering upright when the item rotates. This leaves the corners available for names, hotkeys, wishlist and Found in Raid indicators, and the perimeter for EFT’s insurance, wishlist and trader selection borders.

The SPT 4.1.6 equipment-slot prefab includes a weapon mastery bar (`slot_layout`, `MasteringContainer/MasteringSlider`). If the visible bar overlaps the tab, place the tab two UI units to the right of the bar at the same height. Use the bar’s bounds after layout and restore the usual inset when it clears. Reserve the same space for the tab’s hover target as for its backing.

Hovering the tab shows exactly **This item or one of its attachments is not yet unlocked!** Moving back onto the item restores its usual tooltip. Clicks, context menus and drags started on the tab go to the item as usual.

### Implementation

- Test the displayed instance, starting at its own template and recursively following occupied attachment slots. Stop at the first eligible template missing from `GearClient.Unlocked`. Visit fitted parts even on an earned parent. Skip grids, cartridge stacks and chambered rounds. Use the actual build the player sees, including nested mounts and plates. [Client eligibility](../Client/GearSales.cs) · [Gear categories](../Shared/GearCategories.cs) · [EFT slot and grid handling](../Client/PresetItems.cs)
- The tab waits for the first catalogue snapshot, including a valid empty one. The server lists only issuable unlocks in `Templates`, so an earned receiver with no usable build still shows **NU**. The client uses `Examined` for handbook synchronization. [Response filter](../Server/GearService.cs) · [Client cache](../Client/GearClient.cs)
- `GridItemView.UpdateInfo` binds the indicator to the native info panel. EFT calls it from `CheckSlot` after fitted parts change. Visible panels refresh on catalogue changes and drop their subscription when pooled or hidden. The main menu preloads the PMC snapshot for raids. Outside raids, opening inventory and receiving gear can refresh it. Tile draws and hovers use only cached data. [Unlock tab and preload](../Client/ItemUnlockTab.cs) · [Inventory refresh](../Client/Selectors.cs)
- Mail claims use EFT’s separate transfer screen. Both individual moves and **Receive All** raise successful add events on the destination inventory before EFT enqueues the moves for the server. For additions that could earn gear, yield past the event, flush the inventory queue, then read the catalogue. Its revision update repaints visible tiles while the transfer screen is still open. [Transfer hook](../Client/Selectors.cs) · [Catalogue read](../Client/GearClient.cs)
- EFT calls `RagfairScreen.PerformPurchaseCallback` after a successful flea purchase. If any purchased item tree could earn an unlock, request one catalogue read after any earlier read finishes. The new revision updates all visible offer tiles, including other sellers’ copies. [Flea purchase hook](../Client/TraderPurchases.cs) · [Visible tabs](../Client/ItemUnlockTab.cs)

### Acceptance checks

- Exercise the table above, then fit and remove the last missing part while the parent tile is visible. Compare two rifles of the same model with different optics. Check an earned, unissuable receiver, an eligible modded part, and a loaded magazine whose rounds are the only unearned contents.
- Claim one marked attachment by mail and leave a different unearned model in the message. Keep the transfer screen open and the stash item stationary. Its tab should clear while the unclaimed model stays marked. Use **Receive All** for the rest and repeat with a nearly full stash so only some transfers succeed.
- Buy one marked attachment from a flea offer with stock remaining. Keep the results open and check that its tab and the tabs on identical offers clear. A rifle fitted with that attachment and another locked part should stay marked. Repeat with a rejected purchase and verify its tab stays visible.
- Exercise the cached PMC catalogue and fitted-versus-packed items in the raid fixture. For live UI automation, use mail or flea items to observe the badge clear on a catalogue update. Rebind a pooled tile, switch PMCs, and test a delayed first reply. An unknown catalogue must never mark the whole inventory. [Test plan](TESTING.md) · [Client contracts](../Tests/Test-Contracts.ps1)
- Check a 1×1 attachment with its mod-type and Found in Raid icons. Toggle wishlist and insurance and verify the gold **NU** tab stays at mid-left while each native indicator remains legible. Rotate a rifle, then compare its stash tile with its equipment slot while the mastery bar is visible. The tab should stay upright and move inward only where the bar overlaps. Check a selected trader offer and an out-of-stock offer at supported UI scales.
- Hover the tab, move to the item art, then hover the Found in Raid checkmark. Verify each shows its own tooltip, including the exact unlock message on the tab. Drag and right-click from the tab and check that both act on the item.
- Inspect locked and earned items with localized descriptions and Item Valuation active. EFT and Item Valuation supply the description text. [Contract tests](../Tests/Test-Contracts.ps1) · [Patch inventory](PATCHES.md)

## What earns an unlock

Unlocks use EFT template IDs. The first version covers weapons, attachments, magazines, armor, removable plates, and wearable equipment such as rigs, backpacks, helmets, headsets, face covers, eyewear, and armbands. Use the loaded template hierarchy so modded gear in these families participates. Ammo, grenades, consumables, currency, loose barter goods, and quest-only objects follow ordinary acquisition rules.

| Source | When the catalogue gains the gear |
| --- | --- |
| Trader or flea purchase | Credit eligible items when the deal delivers them into PMC ownership, including fitted parts and gear packed in a bundle. The first purchase uses EFT’s usual price or barter cost, stock, loyalty, quest gates, and personal limits. This includes Fence and modded traders. |
| Raid loot | An ordinary ownership scan credits gear present in the PMC inventory, including gear carried between maps if a scan occurs during transit. Scav loot qualifies when transferred to the PMC. |
| PMC ownership | Credit gear that reaches the PMC’s stash, equipment, or owned storage by any route, including a purchase, collected craft, reward, Scav transfer, or direct grant from another mod. Scan nested items. On death, only gear actually retained by the PMC qualifies through this rule. |
| Mail | Credit each item tree when its transfer into PMC ownership succeeds. Insurance, quest rewards, gifts, and mod mail use the same rule. With a partial claim, the remaining attachments qualify when collected. |
| Existing profile | On first use, seed from current holdings, including worn gear, items inside cases, and gear on owned racks. An upgrade preserves every previously recorded unlock, including earlier trader-stock unlocks. A profile wipe starts a new catalogue. |

For ownership checks, start at the PMC’s stash, equipment, sorting table, and player-owned displays such as the weapon rack. Follow the item tree through cases and secure containers to find eligible contents. Trader listings, handbook entries, build previews, and pending mail live outside those roots.

Each newly earned template that requires examination gets an unread entry in the PMC and Scav encyclopedias. This includes eligible standard parts credited with a weapon and receivers the catalogue cannot issue. Existing handbook entries keep their read status. The server records examination with the unlock under the profile save lock. A full catalogue reply carries the earned encyclopedia entries so the client can call EFT’s `Profile.LearnInEncyclopedia` for missing entries before refreshing menus. Automatic examination grants no XP or Intellect points. [Unlock handling](../Server/GearService.cs) · [Client catalogue](../Client/GearClient.cs)

**Verification.** Recover a customized weapon whose standard build includes an unfamiliar part. Open the equipment picker, Modding, and Edit Build after the catalogue refresh. Both the recovered attachment and the earned standard part should be identified. Check the handbook after a profile reload and confirm an unrelated unfamiliar item still requires examination.

## Using unlocked gear in EFT’s menus

| Where | Player interaction |
| --- | --- |
| Inventory and loot tiles | A gold **NU** tab marks an eligible missing unlock on the item or its fitted parts. [Visibility and examples](#inventory-tabs-for-gear-still-to-unlock) |
| Equipment slot | Keep the existing choices for owned items. Show an **Unlocked** row for a compatible catalogue build unless the item in that slot or an offered stash copy matches. Selecting the row creates and equips the item. Weapons use their standard build. |
| Modding | Choose an owned part or select **Unlocked** to create a copy. Replacing a loaded magazine returns it to the main stash with its rounds. Other replaced parts are discarded with their contents. Removing the part on its own returns it to storage. A blocked row shows EFT’s conflict on hover. Clicking it creates nothing. |
| Edit Build | Editing, previewing, and saving a weapon preset only change the plan. Assemble uses the selected weapon and available parts first. It can issue the standard build of an unlocked weapon when a body is missing, then creates missing unlocked parts and runs the native assembler. EFT stows removed parts before cleanup. A previously loaded magazine is kept even when EFT stows its cylinder rounds separately. Only remaining locked shortages reach the purchase window. |
| Weapon context menu | Right-click an owned weapon and choose **Spawn spare magazines** to add empty copies of its fitted magazine to the main stash. |
| Equipment presets | Standard and custom presets show unlocked gear as available. Equip reuses complete matching items, including their contents. It assembles missing builds from new unlocked bodies and available loose supplies. EFT offers to buy outstanding shortages. |

Modding and Edit Build are available out of raid at every Workbench level, including level zero. The client enables the weapon modification bonus for the item context menu and the Edit Build taskbar button. Building and upgrading the Workbench still governs its crafts.

Copies are free, start at factory condition, and are issued with the Found in Raid flag cleared. The server prefers a usable SPT default preset, then a complete trader build for the same receiver, then a bare receiver if it has all vital parts. Each weapon has one standard build, and its eligible fitted parts unlock with the weapon. Magazines and chambers start empty. Packs and rigs start with empty grids. Armor gets its integral inserts, and removable plates unlock individually.

Every new copy first enters the main stash, so even a one-click equip needs free stash space. If there is too little room for the request, show **Not enough stash space** and create zero items. If the item is created but the subsequent equip or install fails, leave the copy in the stash and tell the player where it is. A later equipment preset can reuse a copy that matches its entry.

The equipment window and live Modding compare offered stash items with the catalogue preview using the equipment preset matcher. In the equipment window, the current slot occupant counts even when EFT omits it from the choices. The matcher compares templates, quantities, fitted slots, grid contents and magazine loads recursively. An owned round may occupy an empty preview chamber. Condition and Found in Raid status do not affect the match. All owned rows keep their place, including rows supplied by other mods. A match on a weapon rack or sorting table does not hide a catalogue row. Edit Build checks only whether the template is already listed. [Selector rows](../Client/Selectors.cs) · [Item tree comparison](../Client/PresetItems.cs)

EFT 4.1.6 uses the picker's tag panel for an item's named, colored tag. Equip From Weapon Rack 1.6.0 also uses this panel to show **Stash** or **Rack** on owned items. Lootprint writes **Unlocked** there for catalogue previews and keeps the prefab's positioning. The grid draws item art over the panel, and the list starts the item name at the same left edge. Either layout can partially cover a label. This overlap is accepted. [Equipment picker patch](../Client/Selectors.cs) · [Equip From Weapon Rack tag patch](https://github.com/DrakiaXYZ/SPT-EquipFromWeaponRack/blob/1.6.0/Patches/TagWeaponRackPatch.cs#L39-L61)

**Verification.** Equip an unlocked headset with no spare in the stash. Its equipment picker should omit the duplicate **Unlocked** row. With no matching stash copy, a helmet with an added face shield should still offer the bare catalogue helmet. In an empty slot, open the picker with a loaded magazine or a mount carrying an optic in the stash. Confirm the empty magazine or bare mount is still offered. Add an exact stash copy and reopen the picker. Both owned copies should appear and the catalogue row should disappear. Remove the exact copy and reopen to see the catalogue row again.

### Switching equipment presets

If the PMC has unlocked the Mosin Infantry, **Sharpshooter** shows the rifle as available even with no copy in the stash. Missing ammunition still shows its outstanding quantity. The item tooltips, Equipment and Containers tabs, and Equip icon all reflect the shortages the PMC must acquire. The preview updates when the catalogue arrives. Only clicking **Equip** can issue gear. Mannequin storage presets continue to show what the mannequin can transfer.

The Unheard USEC starting Mossberg 590A1 has a SpeedFeed short handguard and a polymer stock. **Shotgunner** calls for a Magpul MOE forestock and an SGA stock. EFT ordinarily refits the starting gun and leaves its original parts loose. With Lootprint, both factory parts stay on the starting gun. If the PMC owns a complete Shotgunner Mossberg, Equip moves it as one item. Otherwise, Equip requests an unlocked bare receiver and builds a separate shotgun.

The same rule applies to helmets, armored rigs, backpacks, magazines, and their contents. Compare template IDs in fitted slots, grid positions and rotations, and the order and quantity of magazine rounds. An empty preset chamber accepts an owned round. A preset specifying ammunition requires that type in the chamber. Durability, remaining uses, and Found in Raid status stay with the physical copy. A matching item moves intact. Gear with a different configuration keeps its parts and contents. Loose items in the stash and storage cases can supply a new build, including ammunition from a larger stack.

Preview and Equip use the same item search. When supplies are missing, Equip groups the unlocked shortages into one stash grant. Each new body goes to its corresponding preset entry, including when two entries use the same template. Unavailable ammunition, consumables, and locked gear go through EFT’s missing-items window before issuance. If the player chooses to equip what is available, only builds with a complete set of supplies receive new items.

**Round-trip check.** Start with one factory Mossberg and enough loose shells for Shotgunner. Equip Shotgunner, switch to the factory loadout, and switch back. The two receiver IDs and their fitted parts should survive every switch, with zero loose factory parts or additional grants on the return trip. Repeat with two rigs of the same model carrying different plates or magazines. Each rig should keep its original contents.

### Inspect descriptions

Inspect displays EFT’s localized description and additions from other mods. The catalogue indicator lives on the inventory tile. [Unlock tab](../Client/ItemUnlockTab.cs)


### Spawn spare magazines

Offer **Spawn spare magazines** out of raid on a PMC-owned weapon with an unlocked, detachable magazine fitted. A 1×1 magazine gives three empty copies, a 1×2 or 1×3 gives two, and any other shape, including 2×2, gives one. Rotation preserves the count. All copies go into the main stash whether the weapon is equipped or stored.

On click, the client rechecks the fitted model and requests the batch through the usual stash grant. Once it finds the issued items in the stash, it shows the confirmed count in an EFT message such as **Spawned 2 spare magazines in your stash.**

## Trader purchase controls

On the **Buy** tab of any trader other than Fence, including modded traders, apply the same rule to every cash and barter offer. Once the PMC’s catalogue is ready, look up the template ID of the item **the trader gives the player** with `GearClient.Unlocked.Contains(item.TemplateId)`. A match replaces the cash price or barter requirement with **Unlocked** and disables selection for a deal. The player can still examine the item and use its context menu. Fence uses EFT’s prices and purchase controls for every offer, including gear the PMC has already unlocked.

Buying a scoped rifle credits the delivered receiver, its eligible fitted parts, and the eligible parts of its standard build. A separate offer for just that receiver also shows **Unlocked** if the PMC can spawn the weapon’s standard build. When the chosen build is a functional bare weapon, the grant delivers the bare receiver. An earned receiver classed as an attachment can be issued as a loose part and gets the same label.

A weapon body that lacks a vital part when bare needs a usable default preset or a complete trader build to spawn. If neither exists, the profile still records the unlock. The server omits the body from the issuable catalogue, so the Buy tab offers it on ordinary terms.

| Trader gives you | You give the trader | Buy tab |
| --- | --- | --- |
| An unlocked rig | Roubles | **Unlocked**. Deal disabled. |
| The same unlocked rig | Two medkits | **Unlocked**. Deal disabled. |
| A medkit | An unlocked rig | Shows the rig requirement. The player can hand it over to receive the medkit. |

An unlocked magazine sold with rounds also shows **Unlocked**. Its free copy comes empty. Loose ammunition remains purchasable.

The trader tooltip shows **Free in Modding** for an attachment and **Free from inventory** for other gear. The client replaces the tooltip’s price after EFT displays it, preserving the item name and the source tab added by HJ’s Mod Source. [HJ’s trader tooltip patch](https://github.com/hjal-dev/Mod-Source/blob/9e9f185d39735092d0735a80a98e19e450d39340/ModSource4.1/Client/ItemTooltipPatch.cs)

### Client integration on SPT 4.1.6

1. At `TraderDealScreen.Show`, bind the inventory and watch catalogue updates for all traders, including Fence. Scope purchase guards to non-Fence traders with buy protection enabled. Allow browsing during the first read and wait for it before accepting a deal. If it fails, allow a fresh purchase at the displayed price. A later refresh failure can use this PMC’s last successful catalogue.
2. Use the same lookup in `TradingItemView.SetPrice` and `TradingItemView.ShowTooltip` for trader stock in Buy mode. On `GearClient.Updated`, repaint the visible stock. Restore the native price and hover behavior whenever EFT rebinds a cell, including when switching to Fence or the Sell tab.
3. For the active non-Fence assortment, guard `Assortment.SelectItem` with the same lookup. If the item is unlocked, clear the selection with `SelectItem(null)`. This covers both EFT’s click and UI Fixes’ buy-tab shortcut. Also clear a staged item if a catalogue update marks it unlocked. Recheck the current selection at Deal, when the screen’s `AutoExchange.ExchangeCurrency` starts, and when its assortment starts a purchase. Each check requires a selected, priced offer and a completed catalogue read.
4. At `Assortment.Purchase`, capture whether the selected item or its contents include gear. When EFT returns a successful transaction result, request the catalogue again, even if a poll started before delivery. The Buy tab waits for this read before accepting another deal and repaints newly unlocked offers.

EFT handles approval, repeated clicks, and completion. A refused conversion ends the click before purchase. A refused purchase skips the wishlist notification. If the player switches to another eligible offer or quantity during approval, EFT can use the original conversion quote and purchase the new selection. A purchase refused after conversion leaves the currency already exchanged. Closing the screen or leaving Buy mode ends the mod’s purchase restrictions for that screen.

### Trader acceptance checks

- Buy a previously unowned item for its listed price. Its offer and other offers for the same template should show **Unlocked** before another deal can go through. Repeat with a barter and a bundle. A failed deal that delivers nothing leaves the item at its usual price.
- Check assembled and stripped offers for the same spawnable weapon, a functional bare weapon and a receiver attachment. Each should show **Unlocked**. Verify EFT’s usual purchase flow for a weapon body without a usable build.
- Exercise both directions of the rig barter above. A blocked rig offer consumes zero medkits. Buying the medkit with a rig consumes the payment and delivers the medkit. Repeat the unlocked-offer check with armor and a loaded magazine.
- Stage a priced item, click an unlocked item and try **Deal**. Check the label and tooltip, verify that inspection works, and expect zero purchase, exchange or spawn commands. Repeat when the staged item unlocks during currency-exchange approval.
- Switch from a regular trader to Fence and buy an already-unlocked item at Fence’s price. Switch back, check the label after a restock, and sell loose ammunition to a trader who buys it at the quoted price.

## PMC sale restrictions

With **Prevent selling gear you can spawn** enabled, the local PMC sale checks cover every template in the issuable catalogue. Every physical copy receives the same treatment, including Found in Raid gear. A receiver without an issuable build can be sold when its fitted parts and contents also pass. [Client sale checks](../Client/GearSales.cs)

This covers firearms, melee weapons, attachments, magazines, armor, removable plates and wearable equipment, including modded items in those families. The existing exclusions for ammunition, grenades, built-in inserts and quest-only items still apply. Loose rounds, medicine and barter goods use each market’s ordinary sale rules.

| Where the player sells | Sale behavior |
| --- | --- |
| Trader **Sell** tab | All traders, including Fence and modded traders, decline covered gear. A blocked item has no sell quote and cannot be staged through drag, quick-sell or multiselect. |
| Flea **Add Offer** | Prevent selecting covered gear for a player listing, whether it is offered singly, in a batch or as a pack, for currency or barter. Players can still browse and buy gear offered by traders and simulated sellers. |
| Post-raid Scav **Sell All** | Fence buys the remaining Scav loadout at the normal quote, including weapons and equipment. Gear transferred to the PMC stash follows the PMC sale rule if the player later tries to sell it. |

For a PMC sale, check each offered item and everything that would go with it, including fitted parts and nested cargo. A magazine inside an otherwise saleable case blocks the sale until the PMC removes it. Reject a mixed submission as one sale so the player can remove the restricted item and retry. On the **Buy** tab an unlocked rig can still pay for a medkit. Quest hand-ins can also accept covered gear.

Ragman’s *Circulate* counts qualifying catalogue unlocks independently of the local sale preference. [Quest progress](../Server/CirculateQuest.cs)

### Enforcement on SPT 4.1.6

- **Client checks.** The client returns an empty trader quote for a restricted tree. The flea checks selection eligibility and the final offer. A catalogue read supplies which models the PMC can issue. [Client sale checks](../Client/GearSales.cs)
- **Direct submissions.** SPT handles requests that reach the server, including submissions from other mods. The player’s local sale preference applies in EFT’s trader and flea screens.
- **Scav payout.** The transfer screen uses `Trader.GetItemPriceOnScavSell` and can also call `Assortment.PrepareToSell` while submitting the loadout. Allow this path for the whole loadout. SPT already routes `SellAllFromSavage` to its separate Fence payout handler. [Fence payout](https://github.com/SP-Tushonka/server-csharp/blob/4.1.6/Libraries/SPTushonka.Server.Core/Controllers/TradeController.cs#L232-L245)
- **Existing flea offers.** Apply the restriction when adding a new offer. SPT handles pending listings, including purchases, renewals, cancellation and expiry.

### Sale acceptance checks

- Try a free magazine and a looted Found in Raid magazine at a regular trader, Fence, a modded trader and the flea, including with the flea’s Found in Raid requirement disabled. Repeat with a locked modded attachment and an unissuable receiver. Check an allowed ammunition sale and a medkit listing at their normal price and fee.
- Stage a mixed trader batch or flea pack with an unlocked magazine inside a case. Confirmation must preserve the items and cash. Unpack the case and retry. Submit the same gear directly to SPT and verify its native handlers receive the request.
- After a successful Scav run, sell a rifle and its attachments with **Sell All** and verify Fence mails the full normal payout. Repeat with a partial transfer. Gear kept by the PMC must be refused at Fence’s regular Sell tab and on the flea. Only gear transferred to the PMC earns unlocks.

## Ragman’s Circulate

**Unlock 50 different backpack or tactical rig models in your catalogue.** Backpacks and rigs count toward one total. The stock SPT 4.1.6 quest asks for 250 sales and names 95 distinct templates. The catalogue objective asks the player to collect just over half of Ragman’s list. [SPT quest definition](https://github.com/SP-Tushonka/server-csharp/blob/4.1.6/Libraries/SPTushonka.Server.Assets/SPT_Data/database/templates/quests.json#L116418-L116550)

Count the template IDs shared by the quest’s target list and the PMC’s permanent unlock ledger. Any acquisition that earns an unlock qualifies, including purchases and Scav transfers. A rig unlocked before accepting the quest still counts after the player loses it. Finding a duplicate or spawning copies adds zero. At 50 the player can complete the quest with Ragman and collect its usual rewards. The F12 sale preference is independent of quest progression. [Unlock ledger](../Server/UnlockLedger.cs)

**Implementation design**

- During SPT post-load, the server reads the qualifying templates from the original objective, assigns the replacement its own condition ID and sets its wording in the locale tables. EFT uses its existing numeric quest counter with an empty sale-target list. If another mod has removed the original objective or left fewer than 50 distinct targets, Lootprint skips the replacement. [Quest definition and progress](../Server/CirculateQuest.cs) · [SPT counter creation](https://github.com/SP-Tushonka/server-csharp/blob/4.1.6/Libraries/SPTushonka.Server.Core/Controllers/QuestController.cs#L121-L149)
- For an active quest, set the counter to the qualifying unlock count, capped at 50. Derive it on acceptance, on loading an active profile and when the ledger gains a qualifying model. An older active quest starts at the catalogue count, independently of its earlier sales. Honor quests already ready to turn in or completed. EFT uses the counter for the turn-in UI. A submitted completion goes directly to SPT’s standard quest and reward handlers. [Catalogue discovery](../Server/GearService.cs) · [Inventory action hook](../Server/Lifecycle.cs)
- Showing the replacement objective triggers an out-of-raid catalogue read. Each catalogue reply carries the current count, including when the catalogue revision is unchanged. The client assigns the count to the PMC’s existing `TaskConditionCounter.Value`, which EFT’s quest display observes. [Quest objective](../Client/CirculateObjective.cs) · [Client catalogue refresh](../Client/GearClient.cs)

**Acceptance checks**

- Accept with 12 qualifying models already unlocked and verify 12/50 immediately. Lose the last copy of one, spawn it again, and acquire a duplicate from Fence. The counter should still read 12/50.
- From 49, unlock a new qualifying rig and verify the live objective reaches 50/50. Turn it in with Ragman and verify one reward. Repeat acceptance with 50 models already unlocked.
- Reload an older active profile with partial sales and a completed profile. Verify the first shows its catalogue count and the second retains its completion. Check that a covered Found in Raid backpack is still refused for a PMC sale and another trader’s sale objective still advances normally.

## Server and client design

The SPT server owns unlocks and item creation. The BepInEx plugin adds unlocked choices to EFT’s existing menus on each participating player’s client. Fika headless handles ordinary EFT items during raids. Use the `Client/` and `Server/` solution layout from `SPT-HideLockedFlea` and the `SPT-Infil` build conventions. Build with `./build.ps1` and package the player plugin under `BepInEx/plugins` and the server mod under `SPT_Runtime/user/mods`. [SPT 4.1 server mod guide](https://github.com/sp-tarkov/wiki/blob/main/SPT_41/Server_40_to_41.md)

### Why the catalogue lives in the profile

A PMC can claim an optic by mail and lose their only copy in a raid. Saving the unlock in the PMC’s profile keeps the optic available after it disappears from inventory. Restoring a backup brings back the matching inventory and unlocks, a wipe starts a fresh catalogue, and each Fika player keeps their own progression.

Store a single `net.liquidwarp.lootprint` entry in `SptProfile.SptData` extension data with a schema version, the set of earned template IDs, its revision, and separate receipts for the latest spawn and stash cleanup. Each template is recorded once. Saving the receipts alongside inventory makes the two actions recoverable after a lost reply. Keep the selector cache and its revision in memory and fetch a fresh catalogue on reconnect. Keep missing mod templates dormant so reinstalling an item mod restores its entries.

A separate file keyed to the character would also work. It would need to be backed up, restored, and reset together with the profile, even when a wipe reuses the same account. Using SPT’s existing save path keeps those operations together.

### Discovering and issuing gear

Resolve standard weapon builds from presets and baseline non-Fence trader assortments after item mods have initialized. A trader restock or a change in trader access earns zero unlocks.

Observe completed inventory actions individually, including actions in the same request. Follow new or transferred roots into the PMC’s inventory. Mail claims can move an existing tree without emitting new item IDs. Reconcile owned roots on login and stash entry. To catch a direct grant from another mod that is immediately discarded, also inspect the owned tree just before it leaves the profile. Update the catalogue cache when its revision changes. The equipment picker can refresh its rows in place. An open attachment dropdown picks up new choices the next time EFT builds its list. [SPT inventory controller](https://github.com/SP-Tushonka/server-csharp/blob/4.1x-dev/Libraries/SPTushonka.Server.Core/Controllers/InventoryController.cs)

A reconnect loads the full catalogue and latest spawn receipt. On later screen entries the client sends its cached revision. The server scans owned gear and returns the earned, issuable templates and weapon builds when the client needs a new snapshot. Out of raid, the client checks every requested template against that snapshot immediately before submission. If a reset removed a selected model, the whole selection stays unsent. The client groups copies into one line per template in template ID order. [Client submission](../Shared/SpawnSession.cs) · [Batch construction](../Shared/GearProtocol.cs)

The spawn handler trusts the client’s unlock decision. A direct caller can request a model the PMC has yet to earn. The server resolves the PMC from the session, checks the requested build is available and creates fresh item trees with unique IDs and remapped parent links. It stages each tree in a copy of the main stash so a placement failure leaves the whole batch unissued. The receipt records the lines in the order received. [Spawn handler](../Server/GearService.cs) · [Batch placement](../Server/SpawnBatch.cs)

Serialize the grant with the PMC’s inventory changes. Save the receipt and inventory together, then return SPT’s `ProfileChanges` item delta and the issued root IDs. A repeat of the same sequence and payload resolves to the original IDs. For equipment presets, the weapon line carries `bareWeapon` so a receiver and a standard weapon have distinct receipts. Older receipts use the standard build. An older sequence or a reused sequence with different contents triggers a refresh. After a lost reply, reconcile those IDs with the profile before applying any delta again. Only pass acknowledged items into EFT’s equip, install, or assemble action.

**Client integration points.** The 4.1.6 client exposes `EquipItemWindow.GetAvailableItems` and `ItemSelectedHandler` for equipment. `WeaponModdingManipulation` and `EditBuildManipulation` expose `GetItemCollections` and `Select` for attachment dropdowns. `EditBuildScreen.GetMissingBuildItems` and `TryToAssembleBuild` provide the assembly boundary. The client sends grants through `SendOperationRightNow` on EFT’s inventory queue. EFT applies `ProfileChanges` before invoking its immediate callback. The mod then reads the server receipt and looks up the issued IDs in the main stash. The ordinary queued callback can fire before a request is sent. Preview items have a detached client-side owner and use EFT’s compatibility filters. The picker preserves existing owned-item choices, including entries supplied by other mods. [Equip From Weapon Rack](https://forge.sp-tarkov.com/mod/1136/equip-from-weapon-rack)

## Installed mod compatibility

The compatibility changes target EFT and SPT. The server reads loaded items and trader offers. The player plugin adds choices to EFT's selectors and hands acknowledged stash items to EFT for equip, swap, or assembly. Each plugin owns its labels, controls, and purchases. The five versions below were reviewed against the SPT 4.1.6 Fika installation. The client changes run on the player machine.

### Make Shotguns Great Again 1.20.0

Jaeger sells the MP-700 with its required barrel and stock at LL2, and the Shorty with its required barrel at LL3. Both receivers lack a global default. Their Jaeger offers now supply their standard builds. [MP-700 offer](https://github.com/viniHNS/Make-Shotguns-Great-Again/blob/d66370bba72aeaa6a64398a69601d033688f0fc1/Server/db/weaponPresets/Assorts/Nitro.json) · [Shorty offer](https://github.com/viniHNS/Make-Shotguns-Great-Again/blob/d66370bba72aeaa6a64398a69601d033688f0fc1/Server/db/weaponPresets/Assorts/MP700_SHORTY.json)

For any weapon missing a usable default, use the simplest complete build a non-Fence trader sells. Consider cash and barter offers in the baseline trader assortments after content mods load. Match the offer's root to the exact receiver template and follow its fitted slots. Keep eligible mounted attachments, including an empty magazine if one is fitted. Omit ammunition, loose contents, barter ingredients, and merchant stock or condition data. Reject a candidate if the resulting tree is malformed, incompatible, or missing a vital part.

Rank the valid builds by **fewest fitted parts**, then **lowest listed trader loyalty level** (unspecified levels sort last). Break any remaining tie by comparing the sorted pairs of full slot path and template ID in ordinal order. This gives identical builds the same result even if a mod regenerates offer IDs or loads its offers in a different order. Cache the winner for the loaded content set so a restock or price change does not reroll it. If neither a complete offer nor a functional bare receiver exists, keep the receiver unlock and omit the standard-copy option.

Before the first restock, the server puts the selected weapon builds in one in-memory recipe cache shared by all PMCs. The full catalogue carries each earned, issuable weapon's template IDs, parent indices, and slots. The picker creates detached EFT items from that tree. The grant uses the same recipe with fresh inventory IDs. This also covers usable bare weapons and published defaults. A player who acquires the receiver by any qualifying route earns the standard build and its eligible fitted parts immediately. The full catalogue read credits missing standard parts for previously earned receivers, including receivers the player no longer owns.

The installed-data regression compares the catalogue tree with the actual stash grant for both MP-700s. Omitting the MP-12's global default puts Jaeger's two LL1 offers in competition. Both have three fitted parts. The wood build wins the slot-path comparison even with reversed rows and regenerated offer IDs. The stock-data regression compares fitted parts at every slot path in the 148 published weapon defaults.

### Choo² Trader Modding 2.1.2

Choo² builds its shopping list as it draws the slots in Edit Build. Its cost panel totals that list and **Quick Buy Items** uses it to submit real trader purchases. Our **Unlocked** label can therefore appear on a part that still contributes to the quote. [Slot classification](https://github.com/Soulztorm/ChooChoo-TraderModding/blob/ee0c5c2c930df9eb868e44c7fb6a18810730a14c/ChooChoo-TraderModding_Client/Client/Patches/DropDownPatch.cs#L184) · [Quick Buy](https://github.com/Soulztorm/ChooChoo-TraderModding/blob/ee0c5c2c930df9eb868e44c7fb6a18810730a14c/ChooChoo-TraderModding_Client/Client/TraderModding/TraderModdingScript.cs#L272)

An earned Edit Build row shows **Unlocked** in the price position at the bottom of the icon. The selector appends a compatible earned choice when the template is absent, including after its last trader offer expires.

Choo²’s **Quick Buy Items** calls `ITradingSession.ConfirmPurchase` directly from Edit Build. That button can spend currency on an unlocked part. Assemble supplies the missing unlocked part for free. [Quick Buy submission](https://github.com/Soulztorm/ChooChoo-TraderModding/blob/ee0c5c2c930df9eb868e44c7fb6a18810730a14c/ChooChoo-TraderModding_Client/Client/TraderModding/TraderModdingScript.cs#L280-L296)

On November 28, Choo²’s postfix reported an exception while awaiting EFT’s assembly task. An isolated check with the installed Unity Mono runtime and BepInEx HarmonyX 2.9 reproduced the missing move list. Passing the planner through even an identity transpiler returned a null list for a valid build. Lootprint now reads the native move list in a postfix. EFT handles placement and rollback. [Assembly hook](../Client/AssemblyDiscards.cs) · [Choo² assembly callback](https://github.com/Soulztorm/ChooChoo-TraderModding/blob/ee0c5c2c930df9eb868e44c7fb6a18810730a14c/ChooChoo-TraderModding_Client/Client/Patches/EditBuildScreenPatch.cs)

**Check** the same all-earned plan from the same starting inventory twice. Assemble must issue just the missing quantities with zero trader purchases. Explicit Quick Buy must behave as it does with Choo² alone. In a mixed plan, only locked shortages reach Assemble's purchase window. Check that an unlocked row shows a single bottom label and that a pooled row regains its price when rebound to a locked part. Repeat with price tags toggled and with Choo² absent.

### UI Fixes 6.0.4

On SPT 4.1.6, `EditBuildScreen.UpdateItem` filters stash items through `IsAcceptableItem` when building the weapon-body picker. With no body selected, that filter requires a `Mod` root and rejects loose weapons. UI Fixes’ `FindItemBodyPatch` admits eligible weapons, so Lootprint defers to EFT’s populated picker. If the picker is empty for an unlocked weapon, Lootprint scans the stash. It reuses a single eligible match, opens the picker for multiple matches, and requests the standard build only when it finds none. [Assembly patch](../Client/BuildAssembly.cs) · [UI Fixes body filter](https://github.com/tyfon7/UIFixes/blob/v6.0.4/src/Patches/WeaponModdingPatches.cs#L893-L933)

UI Fixes attempts a swap in the four-argument `WeaponModdingManipulation.Select` when a slot is occupied. HarmonyX can run both prefixes on that method even when one has already handled the swap. Lootprint handles live replacements in the dropdown’s availability check and click handler, before they call that method. Empty-slot installs and explicit removal still use EFT’s selector. If either item has lost its inventory address, hover and click report the stale row before EFT reads its parent. The November 28 client log recorded this case for an AKS-74U DC and a Pilgrim during row refresh. [Live Modding patches](../Client/Selectors.cs) · [UI Fixes swap](https://github.com/tyfon7/UIFixes/blob/v6.0.4/src/Patches/WeaponModdingPatches.cs#L324)

In live Modding, catalogue previews run EFT’s move or swap simulation for both hover and click. A failed simulation returns the same error as an owned attachment. Only a successful click requests a part. After acknowledgement the client verifies the screen’s selector, displayed item, slot parent, and previous occupant. It calls the three-argument `Select` with the issued stash item to perform the install and play the native selection sound.

For a loaded magazine, live Modding simulates a swap directly into the main stash. It can use the cell freed by the incoming part. If the magazine cannot fit, the swap fails and the original stays fitted. For other occupied slots, the client simulates a swap using the sorting table to hold the displaced part. If the table has no usable space, it tries a stash cell or the incoming part’s grid position. Once EFT completes the swap locally, the client queues a normal discard of the displaced tree if it is still at that address. Locked contents block the replacement. An explicit removal uses EFT’s ordinary move to storage.

Edit Build’s assembler can temporarily detach an optic to reuse it on a different mount. For each live assembly, Lootprint tracks parts that EFT plans to move from a slot to the sorting table and then into storage. This also covers parts stripped from an incoming mount. EFT needs room in storage for the entire plan. On SPT 4.1.6 a missing stash destination can produce a generic null-reference message. Lootprint adds a stash-space hint and preserves the original error. After all moves succeed, cleanup checks each part’s stowed address, lock state and magazine load. Reused parts, unrelated table items, loose rounds and magazines that started loaded are kept. A removed cylinder can arrive empty with its rounds loose. [Assembly discard logic](../Client/AssemblyDiscards.cs)

**Check** an owned and an unlocked replacement on a weapon, helmet, and plate carrier with UI Fixes enabled and disabled. Hovering and blocked clicks preserve both items. Swap out a magazine with one round and confirm that the same magazine and round are in the stash after reopening the profile. Repeat with an empty magazine and a mount with an optic and confirm that both displaced trees are gone. Explicitly remove a part and confirm it survives. Try an owned replacement with a full stash. A catalogue grant still needs stash space for the new part. Closing the screen before acknowledgement leaves any issued part in the stash.

**Check Assemble** with a build that drops a mount and refits its optic. Verify that only the old mount disappears, a loose copy of the same model survives, and an unrelated item on the sorting table returns to storage. Repeat with unused parts on an incoming mount. Fill the stash, verify the space hint and the original build, then free space and retry. Remove a loaded box magazine and a loaded cylinder. The box magazine keeps its rounds. The cylinder and each loose round survive with their original item IDs. An initially empty magazine follows the discard setting. Cancelling the build or failing an assembly move must issue zero discards.

### Modding Stats Helper 1.2.0

The 2026-11-26 EFT log records two null-reference exceptions in `ShowMeTheStats.ShowTooltipPatch.Prefix` from `HoverTooltipArea.Show`. The helper remembers the last item hovered in a grid and reads its attributes in a general tooltip handler. A control can request a tooltip before an item supplies that context. The stacks identify the handler but leave the hovered control and the null value unknown. [Tagged tooltip source](https://github.com/Soulztorm/Wara-ModdingStatsHelper/blob/84ae5472cb397ae1f38d378987e39c447f6c68a4/Wara-ModdingStatsHelper/Client/ShowMeTheStatsPatches.cs#L25-L63)

Each catalogue preview has a detached EFT item controller and address. EFT binds that owner to the native item view. The badge stays on the pooled row. Disposing the current item binding hides the badge, and its background and caption pass pointer events through. The native view handles hover and Ctrl comparison. The generic tooltip exception still needs a comparison with Stats Helper alone.

**Check** Stats Helper alone and then with our mod. Hover a generic control before the first item, then compare owned and unlocked parts over empty and occupied slots. Repeat after closing and reopening Modding and Edit Build. Check that stats follow the current item and that catalogue rows introduce no additional exceptions or spawn requests.

### WeaponBuilderSearch 2.0.0

WeaponBuilderSearch indexes item views when the attachment dropdown opens and clears its TextMeshPro search field. Reopening the dropdown on a catalogue update used to reset a query in progress. [Search field and row indexing](https://github.com/maschine34675/WeaponBuilderSearch/blob/103db3c63b6e924098e0d9a12a8346b12f1b8c67/UI/AttachmentSearchController.cs#L17)

Modding and Edit Build request the catalogue on entry and poll its revision while active. A refresh updates the cache. The current dropdown keeps its search text, focus, caret, and scroll position. EFT receives the updated rows when it next builds the list.

**Check** a zero-result query while a matching part unlocks. The active query and focus should survive the update. Reopen the slot, search again, and verify the new part appears once. Also check an idle poll, switching slots, a list below the six-row search threshold, and the plugin disabled or absent. Typing and filtering must issue zero items.

### Other installed overlaps

Equip From Weapon Rack contributes owned choices and writes their location tags. Catalogue choices are appended after its enumeration. When a catalogue row is the only choice, the final picker refresh hides EFT's empty-list message and labels the row **Unlocked**. Foldables 1.1.1 unfolds worn gear after EFT applies or swaps an equipment build. Completed equipment presets still reach the native apply action. Fika uses ordinary issued items during raids. The installation review found no further confirmed conflict. The visual checks above and a rack-only or catalogue-only picker still need a player-client run. [Weapon Rack enumeration](https://github.com/DrakiaXYZ/SPT-EquipFromWeaponRack/blob/master/Patches/EquipItemWindowListPatch.cs) · [Foldables preset callbacks](https://github.com/ozen-m/SPT-Foldables/blob/f560b24b9880c317621c6e7c46d6ac21c060d483/Foldables/Patches/Operations/EquipBuildPatch.cs#L9-L49)

## Automated test suite

Run `./build.ps1 -Test -SPTPath $sptPath` in PowerShell 7.6 or later with `$sptPath` pointing to an SPT 4.1.6 installation. To run the DLL compatibility checks alone, use `pwsh -NoProfile -File ./Tests/Test-Contracts.ps1 -SPTPath $sptPath`. The script round-trips a profile with SPT’s serializer and checks EFT’s selector signatures, private field bindings, and callback order using Mono.Cecil.

The NUnit suite under `Tests/` drives the stock inventory queue, placement, trader assort, sale, and save handlers with read-only SPT data and temporary profiles. Client tests record submitted commands and supply delayed, lost, or rejected acknowledgements. The coverage below describes the behavior each layer is responsible for.

| Coverage | Assertions |
| --- | --- |
| Trader purchases | Regular and Fence offers stay locked in the catalogue across stock and loyalty changes. A failed purchase earns nothing. Buying a rig credits the rig and its packed magazine, charges the price once, and leaves other stock unearned. After the purchase, an open Buy tab waits for a fresh catalogue before accepting another deal. |
| Acquisition | Check ownership scans of retained PMC equipment, Scav gear before and after transfer, nested gear, collected crafts, partial mail claims, and a claim followed immediately by a discard in one request. |
| Persistence | Seed an older profile, discard the last copy of a previously earned item, serialize, and reload. Its unlock survives. Restore an earlier snapshot and start a fresh character. Verify inventory and unlocks follow each snapshot and two PMCs stay independent. |
| Spawn and sale policy | A customized weapon yields one factory build plus its earned parts. Check fresh IDs, empty magazines, and cleared Found in Raid flags. Direct trader sales pay the quoted price and direct flea listings reach SPT. |
| Circulate | Drive SPT’s quest acceptance and completion handlers with prior unlocks, duplicate models and a final qualifying model. Check the 32,000 XP reward, direct completion below the goal, old partial sales and previously earned completion. Exercise the EFT counter at an unchanged catalogue revision. [Quest tests](../Tests/CirculateTests.cs) · [Client checks](../Tests/Test-Contracts.ps1) |
| Placement and retries | A reset during receipt recovery cancels a stale client selection before submission. A direct request for an unearned model with a usable build succeeds. A missing build or a full stash leaves the entire batch unissued. Replaying the same request after profile reload creates zero additional copies. A deliberate second request creates a distinct copy. |
| Equipment preset switches | Run EFT’s loadout planner with the client patches. Alternate the stock and Magpul Mossbergs three times and verify both receivers and their fitted part IDs. Check reversed plates, backpack grid positions and rotations, and mixed magazines, including equivalent runs split into separate stacks. An incomplete rig receives zero parts. Providing loose ammunition allows a second rig to be assembled and reused. |
| Inventory unlock tabs | Check spawnable templates, fitted grandchildren, packed gear, an examined receiver missing from the catalogue, conditional replies, an unknown catalogue, and a cached raid snapshot. Verify the mod leaves the inspect description hook free. |
| Spare magazines | Try equipped and stashed weapons with loaded, unlocked magazines. For each footprint, verify the empty copies in the main stash, the count in the success notification, and the original rounds in the fitted magazine. With room in worn gear but too little stash space, verify that only the stash-space warning appears. Check dismissal, a model swap before clicking, and eligibility with a fixed, missing, or locked magazine. |
| Equipment, Modding, and Edit Build | Check both equipment picker factories and the final location-tag hook. Attachment dropdowns mark catalogue parts **Unlocked**. Check vital-slot hover on equipped weapons and weapons in the stash. Check access to both editing menus with the Workbench bonus active and inactive, including raid and Hideout contexts. Previewing, saving, cancelling, and clicking a conflicting attachment send zero spawn requests. A build needing two identical parts with one already owned requests exactly one. After acknowledgement, equip uses the returned ID. Closing the screen after a valid request leaves the issued item in the stash. |

The client tests cover selection decisions, queue messages, and method signatures. Actual Unity rendering and mouse interaction are outside their coverage.
