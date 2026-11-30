# Catalogue

This design gives each PMC in SPT 4 a permanent equipment catalogue. The first time the player acquires eligible gear, it unlocks for use in EFT’s equipment picker, Modding, and Edit Build. The unlock survives the loss of the last copy.

For example, extract with a customized rifle and the weapon-slot picker gains one **SPAWN** entry for its standard build. The parts fitted to that build unlock immediately, even if the recovered rifle used different parts. The recovered optic and mount also become individual choices in Modding and Edit Build, even after the player loses the rifle in another raid.

## F12 configuration

The player’s F12 menu exposes eight switches, all **on** by default, and two one-shot Debug buttons. Feature descriptions below use the defaults. [Client settings](../Client/Settings.cs)

### Gameplay switches

| F12 setting | On | Off |
| --- | --- | --- |
| Show stash discard button | Display **Discard unlocked gear** in the PMC stash. | Hide the button immediately and dismiss an open confirmation. A confirmed cleanup can finish. |
| Automatically discard replaced parts | Replacing a part or choosing **NONE** discards the fitted tree. Loaded magazines go to storage with their rounds. Edit Build discards original attachments left loose in the main stash after success. | Stow the part and its contents in live Modding. Keep all Edit Build leftovers. If storage is full, report the placement failure. |
| Prevent buying unlocked gear from traders | Show **NLCKD** and block cash and barter deals when the offered item and every eligible fitted part are in the PMC’s spawnable catalogue. Fence uses its ordinary purchase rules. | Show the trader’s price or barter requirements and allow the paid deal. Eligible gear delivered by the deal still earns unlocks. |
| Prevent buying unlocked gear on the flea market | Apply the same item and fitted-part check to simulated sellers and traders on the flea. | Use EFT’s native flea purchase controls. |
| Prevent selling gear you can spawn to traders | Block PMC sales to any trader, including Fence, when the item or any fitted or packed item is issuable. | Use the trader’s ordinary sale rules. |
| Prevent listing gear you can spawn on the flea market | Block new flea listings containing any issuable gear, including fitted or packed items. | Use the flea market’s ordinary listing rules. |
| Allow Modding and Edit Build before constructing the Workbench | Grant early access from the stash context menu and the bottom-menu Edit Build button. | Use EFT’s Workbench bonus for both entry points. |
| Disable insurance | Treat every item as ineligible for new insurance and advance past the pre-raid insurance screen. | Use the usual eligibility checks and raid preparation flow. |

All switches live in the player’s BepInEx config. Their values apply to every PMC played from that client installation. Each Fika player can choose their own settings. [Plugin](../Client/Plugin.cs)

Insurance follows FeatureTweaks’ client hooks. Both item eligibility overloads read the F12 setting on each call. The pre-raid prefix checks the controller type because EFT shares the inherited screen method. For the insurance controller, it calls `ShowNextScreen()` once and skips the original display when the switch is on. SPT processes existing policies and returns as usual. [Insurance patches](../Client/Insurance.cs)

Stash button visibility and flea purchase controls update on their config entries’ change events. Players reopen the affected view for other switches. EFT reads the current setting when binding trader offers, quoting a sale, or checking Workbench access. Deal and sale submission also read the switch at click time. A live Modding swap and an Edit Build assembly each use the discard choice made at the start of the operation. [Stash button](../Client/StashDiscardButton.cs) · [Live swaps](../Client/Selectors.cs) · [Trader UI](../Client/TraderPurchases.cs) · [Workbench hooks](../Client/WorkbenchAccess.cs)

Opening a trader or the flea listing window refreshes the active PMC’s issuable catalogue. Each market reads its own switch at selection and again at confirmation. With protection enabled for that market, confirmation checks every offered item tree and asks the player to retry if a catalogue read is pending for eligible gear. With protection disabled, EFT can proceed immediately. [Client sale checks](../Client/GearSales.cs) · [Catalogue refresh](../Client/GearClient.cs)

Direct trader sales and flea listings follow SPT’s own rules. The server inventory hook tracks acquisitions. [Inventory action hook](../Server/Lifecycle.cs)

### Debug actions

Enable the buttons out of raid once the active PMC’s catalogue is available. Show a confirmation naming that PMC and explaining the effect. Each click sends a one-shot command to the SPT server, which resolves the PMC from the session and updates the profile’s unlock ledger.

- **Unlock all eligible gear** adds every eligible template in the loaded database, including modded gear, in one update. Use normal discovery and examination rules. The picker offers only issuable builds. The action creates zero inventory items. [Eligibility and recipes](../Server/GearDefinitions.cs)
- **Reset catalogue to currently owned gear** replaces the template set with one discovery pass over equipment, stash, sorting table and supported hideout displays, including nested contents and standard parts earned with a weapon. Historical unlocks outside that set are lost. Preserve handbook knowledge and the last spawn receipt so a retried grant cannot issue a duplicate. [Ownership roots](../Server/Discovery.cs) · [Unlock ledger](../Server/UnlockLedger.cs)

Each Debug command runs on EFT’s inventory queue and saves the profile before acknowledgement. The ledger’s revision starts at zero and advances once per change to the set of unlocked templates. A client holding that revision can reuse its cached templates and weapon builds. A reset that replaces one unlocked model with another advances the revision even when the total is the same. The client orders the command and its catalogue refresh after outstanding reads. Sending a reset invalidates the cached revision, so spawning resumes after a successful full read. [Server catalogue](../Server/GearService.cs) · [Client cache](../Client/GearClient.cs)

### F12 verification

- Use UI-16 to check an uninsured item’s **Insure** action and the pre-raid insurance quote with Catalogue’s restriction off. With the restriction on, the action is unavailable and raid preparation goes directly to the same screen that followed insurance in the first pass. [Focused insurance UI test](TESTING.md#ui-16--insurance)
- Toggle **Show stash discard button** with the stash open, including while its confirmation is visible. Check that hiding dismisses the prompt without a deletion, showing restores one button, and the saved preference applies on reopening the stash.
- Exercise both discard settings in live Modding by choosing **NONE** and by selecting owned and catalogue replacements. Include a mount with an optic, a loaded magazine, a loaded cylinder, and a full stash. Assemble a preset under each setting. An empty magazine removed from the weapon is discarded with the switch on and stowed with it off.
- Change the buy switch, reopen the trader and check pricing, selection, barter payment, Fence and post-purchase discovery. Check the stash context menu after reopening it and the taskbar shortcut after reloading the profile at Workbench levels zero and one.
- Check a nested free copy, newly acquired gear, an unissuable receiver and a mixed sale. The post-raid Scav **Sell All** check is **Skipped** in automated UI runs and requires a human tester. Toggle each market’s protection with a sale staged and check that a direct server submission follows ordinary SPT rules. Switch profiles on one installation and verify both settings follow the client while the unlocks follow the PMC. **Optional if Fika is installed.** Repeat with two players using opposite client settings.
- Unlock all, then reset a PMC with nested gear and a rack weapon. Check the resulting catalogue, handbook and last spawn receipt after reload. Test a delayed catalogue reply and a catalogue count returning to its previous value. Run the existing build and test suite, then exercise the F12 buttons in the player client. [Automated test suite](#automated-test-suite)

## Trader loyalty progression

By default, every trader loyalty level has a minimum trade turnover of zero. Catalogue limits repeat gear purchases and PMC sales, both of which normally build turnover. A PMC can reach Prapor LL2 at level 15 and 0.20 standing with ₽0 traded. Trader access quests, PMC level and standing still govern progression. Offers at a newly earned tier carry their own price, barter, quest and purchase-limit rules. Buying eligible gear earns the usual catalogue unlock.

### Server and client behavior

The server reads `settings.json` beside the mod’s server DLL at startup. A missing file, read error, or invalid settings object stops startup before Catalogue applies either setting. In a valid object, omitting `disableTraderCurrencyRequirements` uses its default of `true`. Setting it to `false` preserves the loaded trader requirements. [Server settings loader](../Server/ServerSettings.cs) · [Default settings](../Server/settings.json)

The `IOnLoad` callback runs at `TypePriority = int.MaxValue`, after ordinary trader registration and post-load edits. It visits every trader in `TradersTable` and sets `MinSalesSum` to zero on each existing `Base.LoyaltyLevels` row. This covers custom IDs, currencies and tier counts. A mod that replaces a trader’s base after this pass supplies new thresholds. [SPT startup order](https://github.com/SP-Tushonka/server-csharp/blob/4.1.6/Libraries/SPTushonka.Server.Core/DI/OnLoadOrder.cs) · [Startup callback execution](https://github.com/SP-Tushonka/server-csharp/blob/4.1.6/Libraries/SPTushonka.Server.Core/Services/Hosted/SPTStartupHostedService.cs#L40-L58) · [Loyalty row fields](https://github.com/SP-Tushonka/server-csharp/blob/4.1.6/Libraries/SPTushonka.Server.Core/Models/Eft/Common/Tables/Trader.cs#L180-L209)

SPT’s trader-settings request reads these same bases and calls `TraderHelper.LevelUp` for each trader. A returning PMC who already qualifies can therefore advance on the next login, before making a deal. SPT keeps recording actual turnover in `TradersInfo[traderId].SalesSum`. After removing the feature and restarting, SPT uses the thresholds supplied by the remaining mods. A reinstated minimum can lower the tier on recalculation if actual turnover falls short. The design needs no profile migration. [Trader settings and recalculation](https://github.com/SP-Tushonka/server-csharp/blob/4.1.6/Libraries/SPTushonka.Server.Core/Helpers/Traders/TraderHelper.cs#L92-L109) · [Level calculation](https://github.com/SP-Tushonka/server-csharp/blob/4.1.6/Libraries/SPTushonka.Server.Core/Helpers/Traders/TraderHelper.cs#L331-L359) · [Payment accounting](https://github.com/SP-Tushonka/server-csharp/blob/4.1.6/Libraries/SPTushonka.Server.Core/Services/Commerce/PaymentService.cs)

EFT compares the received threshold in `TraderLoyaltyLevel.MeetsRequirements`. For the next tier, `TradingPlayerPanel.UpdateStats` clears the money target when it is zero, and `TraderTooltip.Show` can display zero as satisfied. The server supplies the rule to every Fika player through the existing trader-settings response. The implementation fits entirely in the SPT server component.

### Server Value Modifier compatibility

The installed SVM 2.2.3 `main` preset has its Traders section and **Disable trader currency requirement** (`TradersCurrency`) enabled. Its separate level and standing switches are off. SVM iterates the whole `TradersTable` available at that moment and sets `MinSalesSum = 0` on each loyalty row. The player’s recorded turnover plays no part in that edit. [SVM setting](https://github.com/GhostFenixx/svm-csharp/blob/2.2.3/Greed/UserControls/Traders.xaml#L70-L75) · [SVM loyalty loop](https://github.com/GhostFenixx/svm-csharp/blob/2.2.3/ServerValueModifier/Sections/Traders.cs#L138-L158)

SVM 2.2.3 runs that loop once at `OnLoadOrder.Preload + 5`. The reviewed development revision uses the same loop at `Preload + 10`. Scorpion registers later at `OnLoadOrder.TraderRegistration`, so its ₽500,000 LL2 threshold misses either pass. Keep Catalogue’s end-of-startup pass independent of SVM. Writing zero again has the same result for Prapor, while the later pass also reaches Scorpion and other newly registered traders. [SVM 2.2.3 startup](https://github.com/GhostFenixx/svm-csharp/blob/2.2.3/ServerValueModifier/MainClass.cs#L38-L78) · [Development revision](https://github.com/GhostFenixx/svm-csharp/blob/10957bc849dc6be7b4a3de60f63331e954401fbf/ServerValueModifier/MainClass.cs#L19-L20) · [Scorpion registration](https://github.com/acidphantasm/scorpion-csharp/blob/7d1bed766f859f227680377acc1e20c8f97b09bf/Server/Scorpion.cs#L19-L20)

### Installed trader examples

These are the shipped definitions under `SPT_Runtime/user/mods` in the reviewed 4.1.6 installation. Each example is optional when its named trader mod is installed. Stock Prapor and Fence supply the baseline loyalty cases. [Interactive compatibility checks](TESTING.md#optional-mod-checks)

| Installed trader | Expected behavior |
| --- | --- |
| Scorpion 1.1.1 (`acidphantasm-scorpion/data/base.json`) | LL2 requires PMC level 15 and 0.30 standing. Waive its ₽500,000 turnover and the ₽1.5m and ₽3m thresholds at LL3 and LL4. Scorpion’s separate `RemoveLoyaltyRestriction` option sets offer tiers to LL1 and is off in the installation. Preserve its chosen offer tiers. [Scorpion’s offer settings](https://github.com/acidphantasm/scorpion-csharp/blob/7d1bed766f859f227680377acc1e20c8f97b09bf/Server/Scorpion.cs#L136-L142) |
| Badger, Epic’s All In One 5.0.4 (`EpicRangeTime-Epic's All In One/db/TraderBadger/Base.json`) | Mechanic’s **Stranded** quest still unlocks Badger. After that, a level 28 PMC at 0.13 standing qualifies for LL2 with $0 traded. The original LL2–LL4 thresholds are $2,500, $7,500 and $22,500. |
| Hideout Harry 3.1.2 (`acidphantasm-harryhideout/data/base.json`) | His only tier already requires ₽0. He keeps one tier. Stock Fence provides a second zero-turnover case with a real promotion at 6.00 standing. |

### Loyalty verification

The packaged server callback was checked against in-memory copies of all 15 installed trader definitions on SPT 4.1.6, including Scorpion, Badger and Harry. With the setting on, all 46 tiers required zero turnover and every other trader field matched its input. With the setting off, all 15 definitions matched their inputs. SPT’s loyalty calculation promoted Prapor, Scorpion and Badger from LL1 to LL2 at zero turnover. Each stayed at LL1 when the PMC fell one level or 0.01 standing short.

The regression suite covers the startup setting, absent and empty tier lists, custom trader IDs, and SPT’s trader-settings and assortment checks at the level and standing boundaries. The Scorpion and Badger cases use their installed definitions when available. [Trader loyalty tests](../Tests/TraderLoyaltyTests.cs)

- Load the stock and installed example definitions into a test table. Add a trader under a fresh ID during post-load and include an empty tier list. Compare the result with the originals. Every `MinSalesSum` must be zero, every other field must match, and a second pass must give the same result.
- Exercise SPT’s trader-settings and assort requests with fresh and existing PMCs. For Prapor, test zero turnover exactly at the level and standing boundaries, then one level or 0.01 standing below. Check that an ordinary LL2 offer appears only for qualifying PMCs and that a quest-locked offer still needs its quest. Check Fence on either side of 6.00 standing. The optional Scorpion and Badger variants use their own tier and access requirements. [SPT assort filtering](https://github.com/SP-Tushonka/server-csharp/blob/4.1.6/Libraries/SPTushonka.Server.Core/Helpers/Traders/TraderAssortHelper.cs#L42-L104) · [Optional mod checks](TESTING.md#optional-mod-checks)
- In the player client, compare the dealer panel and tooltip with the returned tier on first login. Start with recorded turnover below the old minimum, make an allowed trade and check its normal price and turnover credit. Reconnect and verify the total, acquired gear and catalogue unlocks.
- **Optional if SVM and Scorpion are installed.** With SVM’s currency switch alone, check that Prapor’s LL2 turnover target is ₽0 and Scorpion’s is ₽500,000. Catalogue’s waiver should give both traders a ₽0 target. Restart with both features disabled and verify their shipped targets of ₽750,000 and ₽500,000 against the same recorded turnover.

## Discard unlocked gear

The PMC’s main stash has a white broom tab directly below Lock on the lower-left edge of the grid. Hovering shows **Discard unlocked gear**. Clicking opens EFT’s confirmation window.

> This will discard all gear that you have unlocked and can spawn again for free on the equipment, modding and preset views. Are you sure?

Cancel, Escape, or closing the window leaves the stash intact. Confirm runs the action once. When the server confirms the result, show one EFT notification in the form `Discarded x items, skipped y`, including when both counts are zero.

### Which items count

Start in the main stash grid. A piece of gear stored in a grid is a candidate for removal with its entire tree. When a candidate must stay, continue searching its inventory grids. A rig holding a loaded magazine can still yield an empty unlocked magazine or pistol. Fitted attachments stay with their parent. Any item template can supply a storage grid, including modded items and nested cases. An EFT inventory lock protects the item and all its contents. Worn equipment, the sorting table, hideout displays, mail and Scav inventory are outside the search. [Stash traversal](../Server/StashCleanup.cs)

The candidate, its fitted parts and its packed contents must all be in the PMC’s freely issuable catalogue, except for matching built-in armor panels and chambered rounds. **A chambered round can be discarded with the weapon.** For ammunition, exempt only the item occupying a slot declared in its parent template’s `Chambers`. Continue checking the rest of the tree. A single round in a fitted or packed magazine protects the whole candidate. This includes revolver cylinders, which EFT models as magazines with individual round slots. [Weapon slot definitions](../Server/WeaponRecipes.cs) · [Magazine and cylinder fixtures](../Tests/Test-Contracts.ps1)

The server builds the issuable catalogue from earned template IDs filtered through `GearDefinitions.CanIssue`. Built-in armor panels go with their parent when its issuance recipe supplies that panel model in that slot. All four PACA soft panels qualify. Removable plates require their own unlock. A player-locked panel protects its armor, just as medicine protects its enclosing rig or a locked optic protects its mount. [Catalogue filter](../Server/GearService.cs) · [Gear families and exclusions](../Shared/GearCategories.cs) · [Issuance recipes](../Server/GearDefinitions.cs)

Each discarded tree counts once, regardless of attachment count, packed gear or stack size. Each gear item examined separately in a grid and retained adds one skip. A rig kept because of a loaded magazine in its grid contributes two skips, one for each. An earned receiver without a usable recipe counts as skipped. Storage cases and loose non-gear such as cash or ammo contribute to neither count. Looted, bought and spawned copies use the same rule. Discarding the last physical copy preserves the unlock.

### Implementation

- The existing `InventoryScreen.Show` postfix binds the tab for the screen’s lifetime. EFT hides the stash heading when search is available. The tab uses the Lock control’s normal button face and sits immediately after Lock in the shared vertical layout. Unload All Magazines inserts its own button immediately before Sort. Either insertion order gives Lock, discard, unload, Sort. Each mod changes visibility and click handlers on its own tab. Confirmation rechecks the active controller and PMC. [Stash hook](../Client/Selectors.cs) · [Discard tab](../Client/StashDiscardButton.cs) · [Unload All Magazines v2.2.1 placement](https://github.com/maschine34675/UnloadAllMagazines/blob/v2.2.1/Patches/UnloadAllMagazinesButtonPatch.cs#L35-L94)
- The stash tab displays a white broom with a transparent background. The client embeds the icon and reuses the sprite when Gear reopens. [Discard tab](../Client/StashDiscardButton.cs)
- One item event runs under the session’s inventory lock after earlier queued operations. The server indexes items by parent, plans disjoint roots, then calls SPT’s removal helper against staged inventory and insurance lists. [Item-event routing](../Server/Routers.cs) · [Cleanup plan](../Server/StashCleanup.cs)
- The profile save publishes those lists with the last cleanup sequence, request ID, deleted root IDs and skipped count. The client reads the matching receipt after EFT applies the item delta. Replaying that request sends the original deletion IDs to repair a missed response. Stale or conflicting requests produce an error. [Persistence](../Server/GearService.cs) · [Client acknowledgement](../Client/GearClient.cs)

### Acceptance checks

- Open the PMC stash and check the stock order of Lock, broom, Sort. Check that the broom appears white beside Lock before hovering. Hover the broom, click it and cancel. Check that Lock mode keeps its prior state. Toggle the F12 setting and reopen the Gear tab to check spacing and that only one broom appears. **Optional if Unload All Magazines is installed.** Its unload control appears between the broom and Sort.
- Put an empty unlocked magazine inside a storage case. Beside the case place an unlocked mount with an unlocked optic, a fully unlocked rifle with only a chambered round, an unlocked rig holding a magazine with one round, and loose cash. Expect `Discarded 3 items, skipped 2`. After reopening the profile, verify that the rifle and its chambered round are gone and the rig still holds the same magazine and round. Add an empty unlocked magazine and pistol to the retained rig and repeat. Expect `Discarded 2 items, skipped 2`. [Cleanup tests](../Tests/StashCleanupTests.cs)
- Repeat with the same rifle holding both a chambered round and a round in its fitted magazine. The entire rifle and both rounds must survive. Empty the magazine and fit a locked optic. The optic must still protect the rifle and its chambered round.
- Repeat with a deeply nested locked attachment, medicine in a backpack, a loaded cylinder, armor with an unearned removable plate, an unissuable receiver and an item protected by EFT’s lock. Check that each protected item stays in place and that safe gear in the backpack’s other cells can still be removed. Unload the cylinder and confirm it can now be discarded if otherwise eligible. An unlocked PACA with its stock panels should count as one discard.
- Cancel and press Escape on separate attempts. Reopen the stash, double-click Confirm, and test an empty stash. Queue a move to the sorting table or load a round before confirmation. Check equipped gear and hideout displays, recover a lost reply after acquiring another eligible item, and spawn a fresh copy of a discarded model from its usual menu.

### Chamber handling in gear comparisons

The equipment picker uses `PresetItems.SameBuild(plan, owned)` to compare the preview with the item in the selected slot. Live Modding also compares the fitted attachment and offered stash copies with the catalogue build. Unlocked magazines always have an empty catalogue choice. Equipment preset preview and Equip use the same matcher to find and move a complete owned item. Edit Build’s dropdown groups entries by template ID. [Selector rows](../Client/Selectors.cs) · [Preset matching and transfer](../Client/PresetItems.cs)

For these comparisons, treat an empty chamber in the catalogue preview or saved preset as allowing either an empty chamber or a chambered round in the owned item. If a preset specifies a round, require that ammunition type in that chamber for a complete match. Apply the rule per declared `IWeapon.Chambers` slot, including on a fitted launcher. Keep comparing attachments, packed items, magazine load order and quantity, and revolver cylinder contents. Matching reads the items. Equipping a match moves the physical copy with its round still in place.

**Verification.** Put a chambered standard rifle in the stash and open an empty weapon slot. Expect both the owned rifle and its **SPAWN** standard build. Equip the owned rifle and reopen that slot to check that the chambered round still allows the equipped build to hide its preview. In live Modding, a chambered stash launcher covers its empty-chamber preview. Equip an otherwise identical empty-chamber preset twice and verify the same rifle and round IDs survive both times without a grant. Save a preset with a specific round and test a matching round, an empty chamber and a different round. Only the matching round satisfies that chamber. Repeat with an extra round in a magazine or cylinder to verify it still prevents a complete match. [Equipment preset fixtures](../Tests/Test-EquipmentPresets.ps1)

## Inventory tabs for gear still to unlock

A small gold **+** tab midway down an inventory tile’s left edge means an eligible item or one of its eligible fitted attachments is missing from the PMC’s spawnable catalogue. This applies to loot in PMC and Scav raids regardless of Found in Raid status. The equipment picker marks free copies **SPAWN**. Protected trader offers show **NLCKD**. [Unlock rules](#what-earns-an-unlock)

| Item on the tile | Show **+**? |
| --- | --- |
| Eligible loose item or bare receiver | Yes until the template appears in the PMC’s spawnable catalogue. |
| Unlocked rifle with an unlocked mount and a fitted optic the PMC has yet to unlock | Yes. Removing the optic clears the rifle’s badge if every other fitted part is earned. A fitted magazine counts, including when empty. |
| Armor or armored rig with a removable plate not yet unlocked | Yes. An integral soft-armor insert or a spare plate carried in the rig’s grid cannot trigger it. |
| Unlocked backpack or rig holding a scope not yet unlocked | The bag or rig stays unmarked. The scope gets its own badge when its tile is visible. |
| Build whose eligible templates are all spawnable, loose ammunition or quest-only item | No. |

### Placement and hover

Center the tab vertically on the left edge of the tile’s info panel, two UI units inside the tile. Use a gold plus sign on a compact dark backing, about the size of EFT’s Found in Raid checkmark. Keep the symbol upright when the item rotates. This leaves the corners available for names, hotkeys, wishlist and Found in Raid indicators, and the perimeter for EFT’s insurance, wishlist and trader selection borders.

The equipment-slot prefab includes a weapon mastery bar (`slot_layout`, `MasteringContainer/MasteringSlider`). If the visible bar overlaps the tab, place the tab two UI units to the right of the bar at the same height. Use the bar’s bounds after layout and restore the usual inset when it clears. Reserve the same space for the tab’s hover target as for its backing.

Hovering the tab shows **Unlocked** if the item is in the catalogue, or **Not yet unlocked** otherwise. A second line appears only for eligible fitted parts the PMC has yet to unlock, for example **1 attachment not yet unlocked** or **3 attachments not yet unlocked**. Count each fitted copy separately and exclude the base. Moving back onto the item restores its usual tooltip. Clicks, context menus and drags started on the tab go to the item as usual.

### Implementation

- Test the displayed instance, starting at its own template and recursively following occupied attachment slots. Tab visibility can stop at the first missing eligible template. Hover counts every missing eligible fitted part, including those nested under a parent the PMC has yet to unlock. Skip packed contents, ammunition and integral inserts. [Slot traversal](../Client/GearClient.cs) · [Client eligibility](../Client/GearSales.cs) · [Gear categories](../Shared/GearCategories.cs)
- The tab waits for the first catalogue snapshot, including a valid empty one. The server lists only issuable unlocks in `Templates`, so an earned receiver with no usable build still shows **+**. The client uses `Examined` for handbook synchronization. [Response filter](../Server/GearService.cs) · [Client cache](../Client/GearClient.cs)
- `GridItemView.UpdateInfo` binds the indicator to the native info panel. EFT calls it from `CheckSlot` after fitted parts change. Visible panels refresh on catalogue changes and drop their subscription when pooled or hidden. The main menu preloads the PMC snapshot for raids. Outside raids, opening inventory and receiving gear can refresh it. Tile draws and hovers use only cached data. [Unlock tab and preload](../Client/ItemUnlockTab.cs) · [Inventory refresh](../Client/Selectors.cs)
- The client subscribes to successful inventory additions when the main menu supplies the PMC’s controller. Opening the mail transfer screen refreshes the catalogue so a server-side grant can be visible before the first claim. Individual mail claims and **Receive All** raise the add event before EFT queues the transfer. The listener defers the read, flushes queued mail moves, then requests the catalogue so stationary tiles can clear **+** while the transfer screen is open. [Menu binding](../Client/ItemUnlockTab.cs) · [Catalogue refresh](../Client/GearClient.cs)
- Trader and flea purchases deliver item trees through EFT’s profile update handler. The same inventory subscription groups eligible additions from a delivery into one read after any earlier read finishes. It holds the open trader’s next Deal as soon as the items arrive, before EFT completes the purchase callback. A fresh catalogue updates all visible offers for that model, including other sellers’ copies. [Catalogue refresh](../Client/GearClient.cs) · [Visible tabs](../Client/ItemUnlockTab.cs)

### Acceptance checks

- Exercise the table above, then fit and remove the last missing part while the parent tile is visible. Compare two rifles of the same model with different optics. Check an earned, unissuable receiver in the controlled fixture and a loaded magazine whose rounds are its only unearned contents. **Optional if WTT-Armory is installed.** Repeat with its eligible C-9 magazine.
- Open mail after a server-side grant and verify its catalogue change is visible before claiming. Claim one marked attachment by mail and leave a different unearned model in the message. Keep the transfer screen open and the stash item stationary. Its tab should clear while the unclaimed model stays marked. Use **Receive All** for the rest and repeat with a nearly full stash so only some transfers succeed.
- Buy one marked attachment from a flea offer with stock remaining. Keep the results open and check that its tab and the tabs on identical offers clear. A rifle fitted with that attachment and another part the PMC has yet to unlock should stay marked. Repeat with a rejected purchase and verify its tab stays visible.
- The stock UI run checks that a claimed mail item's badge clears while the transfer stays open. A flea refresh change warrants the same observation on surviving offers. The client fixtures exercise delayed catalogue reads. An unknown catalogue must never mark the whole inventory. A human tester runs UI-14 for the cached PMC catalogue and fitted-versus-packed raid loot. [Test plan](TESTING.md) · [Client contracts](../Tests/Test-Contracts.ps1)
- Check a 1×1 attachment with its mod-type and Found in Raid icons. Turn off **Disable insurance**, toggle wishlist and insurance on the item and verify the gold **+** tab stays at mid-left while each native indicator remains legible. Rotate a rifle, then compare its stash tile with its equipment slot while the mastery bar is visible. The tab should stay upright and move inward only where the bar overlaps. Check a selected trader offer and an out-of-stock offer at supported UI scales.
- Hover the tab, move to the item art, then hover the Found in Raid checkmark. Verify each shows its own tooltip, including the exact unlock message on the tab. Drag and right-click from the tab and check that both act on the item.
- Inspect items before and after unlocking them with localized EFT descriptions. **Optional if Item Valuation is installed.** Its addition to the description remains visible. [Contract tests](../Tests/Test-Contracts.ps1) · [Patch inventory](PATCHES.md)

## What earns an unlock

Unlocks use EFT template IDs. The first version covers weapons, attachments, magazines, armor, removable plates, and wearable equipment such as rigs, backpacks, helmets, headsets, face covers, eyewear, and armbands. Use the loaded template hierarchy so modded gear in these families participates. Ammo, grenades, consumables, currency, loose barter goods, and quest-only objects follow ordinary acquisition rules.

Both client and server exclude weapon templates with `weapClass` set to `specialWeapon`. In stock SPT 4.1 this covers the SP-81, all seven handheld flares (including Special Yellow), and the RShG-2. These templates use grenade-launcher and rocket-launcher parents, and the handbook files Special Yellow outside its Special weapons category. Checking the weapon class also covers modded variants and keeps ordinary grenade launchers eligible. [Client eligibility](../Client/GearSales.cs) · [Server eligibility](../Server/GearDefinitions.cs)

| Source | When the catalogue gains the gear |
| --- | --- |
| Trader or flea purchase | Credit eligible items when the deal delivers them into PMC ownership, including fitted parts and gear packed in a bundle. The first purchase uses EFT’s usual price or barter cost, stock, loyalty, quest gates, and personal limits. This includes Fence and modded traders. |
| Raid loot | An ordinary ownership scan credits gear present in the PMC inventory, including gear carried between maps if a scan occurs during transit. Scav loot qualifies when transferred to the PMC. |
| PMC ownership | Credit gear that reaches the PMC’s stash, equipment, or owned storage by any route, including a purchase, collected craft, reward, Scav transfer, or direct grant from another mod. Scan nested items. On death, only gear actually retained by the PMC qualifies through this rule. |
| Mail | Credit each item tree when its transfer into PMC ownership succeeds. Insurance, quest rewards, gifts, and mod mail use the same rule. With a partial claim, the remaining attachments qualify when collected. |
| Existing profile | On first use, seed from eligible items the PMC owns, including worn gear, items inside cases, and gear on owned racks. A profile wipe starts a new catalogue. |

For ownership checks, start at the PMC’s stash, equipment, sorting table, and player-owned displays such as the weapon rack. Follow the item tree through cases and secure containers to find eligible contents. Trader listings, handbook entries, build previews, and pending mail live outside those roots.

Each newly earned template that requires examination gets an unread entry in the PMC and Scav encyclopedias. This includes eligible standard parts credited with a weapon and receivers the catalogue cannot issue. Existing handbook entries keep their read status. The server records examination with the unlock under the profile save lock. A full catalogue reply carries the earned encyclopedia entries so the client can call EFT’s `Profile.LearnInEncyclopedia` for missing entries before refreshing menus. Automatic examination grants no XP or Intellect points. [Unlock handling](../Server/GearService.cs) · [Client catalogue](../Client/GearClient.cs)

**Verification.** Recover a customized weapon whose standard build includes an unfamiliar part. Open the equipment picker, Modding, and Edit Build after the catalogue refresh. Both the recovered attachment and the earned standard part should be identified. Check the handbook after a profile reload and confirm an unrelated unfamiliar item still requires examination.

## Using unlocked gear in EFT’s menus

| Where | Player interaction |
| --- | --- |
| Inventory and loot tiles | A gold **+** tab marks an eligible missing unlock on the item or its fitted parts. [Visibility and examples](#inventory-tabs-for-gear-still-to-unlock) |
| Equipment slot | Keep all owned choices. Append a **SPAWN** row for each compatible catalogue build unless the item in that slot matches. The tag identifies the preview without a spawn tooltip. Selecting the row creates and equips the item. Weapons use their standard build. |
| Modding | Choose an owned part or select an unlocked attachment from the same dropdown to create and fit a free copy. Replacing the fitted part or choosing **NONE** discards it with its contents. A loaded magazine goes to storage with its rounds. A blocked row shows EFT’s conflict on hover. Clicking it creates nothing. |
| Edit Build | Editing, previewing, and saving a weapon preset only change the plan. Assemble requires a physical weapon body. With a body selected, it reuses available parts, requests missing unlocked parts, and offers to buy the remaining locked shortages. EFT fits the build and stows unused parts. Automatic discard then cleans up loose attachments from the original weapon in the main stash. |
| Weapon context menu | Right-click an owned weapon and choose **Spawn spare magazines** to add empty copies of its fitted magazine to the main stash. |
| Equipment presets | Standard and custom presets show unlocked gear as available. Equip reuses complete matching items, including their contents. It assembles missing builds from new unlocked bodies and available loose supplies. EFT offers to buy outstanding shortages. |

Modding and Edit Build are available out of raid at every Workbench level, including level zero. The client enables the weapon modification bonus for the item context menu and the Edit Build taskbar button. Building and upgrading the Workbench still governs its crafts.

Copies are free and start at factory condition. The server reads `spawnedGearFoundInRaid` at startup (default `false`) and passes it to SPT’s stash placement helper for every spawned tree. SPT sets the flag on the new root and each fitted part. Gear reused from inventory retains its status. [Server settings](../Server/settings.json) · [Batch placement](../Server/SpawnBatch.cs)

The server prefers a usable SPT default preset, then a complete trader build for the same receiver, then a bare receiver if it has all vital parts. Each weapon has one standard build, and its eligible fitted parts unlock with the weapon. Magazines and chambers start empty. Packs and rigs start with empty grids. Armor gets its integral inserts, and removable plates unlock individually.

Every new copy first enters the main stash, so even a one-click equip needs free stash space. If there is too little room for the request, show **Not enough stash space** and create zero items. If the item is created but the subsequent equip or install fails, leave the copy in the stash and tell the player where it is. A later equipment preset can reuse a copy that matches its entry.

The equipment window lists owned choices first, including rows supplied by other mods. Players can equip a fresh copy while keeping the matching gear in their stash for a hand-in. The equipment window compares the current slot occupant with the preview even when EFT omits it from the choices. Live Modding keeps EFT’s owned rows and appends the catalogue preview when the fitted build and the offered stash builds differ from it. Magazines, including revolver cylinders, bypass this comparison. Every magazine EFT offers keeps its own row and an unlocked model gets one empty catalogue row. The matcher compares templates, quantities, fitted slots, grid contents and magazine loads recursively. An owned round may occupy an empty preview chamber. Condition and Found in Raid status do not affect the match. Edit Build counts the fitted template and the templates already listed in the plan dropdown. [Selector rows](../Client/Selectors.cs) · [Item tree comparison](../Client/PresetItems.cs)

EFT uses the picker's tag panel for an item's named, colored tag. Equip From Weapon Rack 1.6.0 also uses this panel to show **Stash** or **Rack** on owned items. In both grid and list views, Catalogue places the **SPAWN** panel one pixel inside the preview's bottom-left corner and draws it over the item art. When EFT releases the row, Catalogue restores the panel's original parent, sibling order and layout so the next item's tag uses its normal position. [Equipment picker patch](../Client/Selectors.cs) · [Equip From Weapon Rack tag patch](https://github.com/DrakiaXYZ/SPT-EquipFromWeaponRack/blob/1.6.0/Patches/TagWeaponRackPatch.cs#L39-L61)

**Verification.** Equip an unlocked headset, move it to the stash, and use **SPAWN** in the empty slot to equip another. Repeat with both headsets in the stash and verify that selecting an owned row moves that physical headset. The equipped headset still hides its duplicate while it occupies the slot. In live Modding, fit an M4A1 upper with attachments and open its receiver slot with bare copies available. Verify that the bare stash uppers appear. With those spares removed from the stash, verify that the bare catalogue upper appears. Fit it and confirm that it covers the identical catalogue choice. For an empty mount slot, an offered stash mount carrying an optic leaves the bare catalogue mount available. Adding a bare stash copy hides the catalogue mount. For a magazine slot, check that identical loaded spares and empty spares remain available alongside one unlocked catalogue magazine, including when the fitted magazine is empty.

Edit Build uses EFT’s trader list to distinguish a green card from a red cart once Catalogue finds a shortage. EFT checks trader listings before ownership, so its green card can appear on a loose stash part. Catalogue counts the selected receiver’s fitted parts and usable loose stash copies in assembly order. Each physical copy covers one occurrence. A dropdown alternative replaces the current slot and its children for this count, reserving copies needed elsewhere in the proposed build. An unlock covers any remaining copies. The row sets its icons before Choo² applies price tags. [Row binding](../Client/EditBuildCarts.cs) · [Assembly supply count](../Client/BuildSupplies.cs)

### Switching equipment presets

If the PMC has unlocked the Mosin Infantry, **Sharpshooter** shows the rifle as available even with no copy in the stash. Missing ammunition still shows its outstanding quantity. The item tooltips, Equipment and Containers tabs, and Equip icon all reflect the shortages the PMC must acquire. The first non-storage preview binds catalogue updates for that visit. A revision change redraws the visible preset, including newly available gear and shortages exposed by a reset, and restores the selected tab. During Equip, EFT locks input until it finishes the moves, empties the sorting table and closes the screen. A catalogue reply during that interval updates the cache and leaves the running loadout alone. Only clicking **Equip** can issue gear. Mannequin storage presets continue to show what the mannequin can transfer.

The Unheard USEC starting Mossberg 590A1 has a SpeedFeed short handguard and a polymer stock. **Shotgunner** calls for a Magpul MOE forestock and an SGA stock. EFT ordinarily refits the starting gun and leaves its original parts loose. With Catalogue, both factory parts stay on the starting gun. If the PMC owns a complete Shotgunner Mossberg, Equip moves it as one item. Otherwise, Equip requests an unlocked bare receiver and builds a separate shotgun.

The same rule applies to helmets, armored rigs, backpacks, magazines, and their contents. Compare template IDs in fitted slots, grid positions and rotations, and the order and quantity of magazine rounds. An empty preset chamber accepts an owned round. A preset specifying ammunition requires that type in the chamber. Durability, remaining uses, and Found in Raid status stay with the physical copy. A matching item moves intact. Gear with a different configuration keeps its parts and contents. Loose items in the stash and storage cases can supply a new build, including ammunition from a larger stack.

Preview and Equip use the same item search. When supplies are missing, Equip groups the unlocked shortages into one stash grant. Each new body goes to its corresponding preset entry, including when two entries use the same template. Unavailable ammunition, consumables, and locked gear go through EFT’s missing-items window before issuance. If the player chooses to equip what is available, only builds with a complete set of supplies receive new items.

**Round-trip check.** Start with one factory Mossberg and enough loose shells for Shotgunner. Equip Shotgunner, switch to the factory loadout, and switch back. The two receiver IDs and their fitted parts should survive every switch, with zero loose factory parts or additional grants on the return trip. Repeat with two rigs of the same model carrying different plates or magazines. Each rig should keep its original contents.

### Inspect descriptions

Inspect displays EFT’s localized description and additions from other mods. The catalogue indicator lives on the inventory tile. [Unlock tab](../Client/ItemUnlockTab.cs)


### Spawn spare magazines

Offer **Spawn spare magazines** out of raid on a PMC-owned weapon with an unlocked, detachable magazine fitted. A 1×1 magazine gives three empty copies, a 1×2 or 1×3 gives two, and any other shape, including 2×2, gives one. Rotation preserves the count. All copies go into the main stash whether the weapon is equipped or stored.

On click, the client rechecks the fitted model and requests the batch through the usual stash grant. Once it finds the issued items in the stash, it shows the confirmed count in an EFT message such as **Spawned 2 spare magazines in your stash.**

## Trader purchase controls

On the **Buy** tab of any trader other than Fence, including modded traders, check the actual item the trader delivers for each cash or barter offer. Show **NLCKD** and disable **Deal** only when the root is in the PMC’s spawnable catalogue and every eligible fitted part is individually unlocked. Use the same occupied slots and eligibility rules as the **+** tab. A nested optic or removable plate can keep an offer purchasable. Packed cargo, ammunition, integral inserts and barter payment do not affect this check. The player can select and inspect any offer. Fence uses EFT’s prices and purchase controls.

If the optic is the only missing unlock on a scoped rifle, the player pays the full listed price or barter cost for the build. Buying it credits the delivered receiver, its eligible fitted parts, and the eligible parts of its standard build. A separate offer for just that receiver also shows **NLCKD** if the PMC can spawn the weapon’s standard build. When the chosen build is a functional bare weapon, the grant delivers the bare receiver. An earned receiver classed as an attachment can be issued as a loose part and gets the same label.

A weapon body that lacks a vital part when bare needs a usable default preset or a complete trader build to spawn. If neither exists, the profile still records the unlock. The server omits the body from the issuable catalogue, so the Buy tab offers it on ordinary terms.

| Trader gives you | You give the trader | Buy tab |
| --- | --- | --- |
| An unlocked rig | Roubles | **NLCKD**. Deal disabled. |
| The same unlocked rig | Two medkits | **NLCKD**. Deal disabled. |
| A medkit | An unlocked rig | Shows the rig requirement. The player can hand it over to receive the medkit. |

An unlocked magazine sold with rounds also shows **NLCKD**. Its free copy comes empty. Loose ammunition remains purchasable.

### Trader purchase hooks

1. At `TraderDealScreen.Show`, bind the inventory and watch catalogue updates for all traders, including Fence. Scope purchase guards to non-Fence traders with buy protection enabled. Allow browsing during the first read and wait for it before accepting a deal. If it fails, allow a fresh purchase at the displayed price. A later refresh failure can use this PMC’s last successful catalogue.
2. Apply the **NLCKD** label in `TradingItemView.SetPrice` for trader stock in Buy mode. On `GearClient.Updated`, repaint the visible stock. Restore the native price whenever EFT rebinds a cell, including when switching to Fence or the Sell tab. Hovering a marked offer shows **Already unlocked** on the first line and **Spawn it from equipment or modding screens** on the second. EFT opens the tooltip first. Mod Source identifies the examined item and offer when EFT builds the item name and attaches its origin tab when the tooltip opens. Catalogue then edits the visible tooltip text and clears the blocked price. Other offers use their usual hover text. [Mod Source 4.1 tooltip hooks](https://github.com/hjal-dev/Mod-Source/blob/9e9f185d39735092d0735a80a98e19e450d39340/ModSource4.1/Client/ItemTooltipPatch.cs)
3. EFT and UI Fixes can select any offer, including one marked **NLCKD**. A catalogue update leaves the selected offer in place. When EFT updates **Deal** for a marked selection, the disabled button shows the same hover text as the offer. Recheck the offer at Deal validation, at the start of the screen’s currency exchange, and immediately before the active assortment submits a purchase. Each guard requires a selected, purchasable offer and a completed catalogue read.
4. A successful inventory addition that could earn gear starts a fresh catalogue read, even if an earlier read began before delivery. The Buy tab waits for that read before accepting another deal and repaints newly unlocked offers. [Catalogue refresh](../Client/GearClient.cs) · [Purchase guards](../Client/TraderPurchases.cs)

EFT handles approval, repeated clicks, and completion. A refused conversion ends the click before purchase. A refused purchase skips the wishlist notification. If the player switches to another eligible offer or quantity during approval, EFT can use the original conversion quote and purchase the new selection. A purchase refused after conversion leaves the currency already exchanged. Closing the screen or leaving Buy mode ends the mod’s purchase restrictions for that screen.

### Trader acceptance checks

- Compare three offers for one earned receiver. Its standard build and an alternate build with every part unlocked show **NLCKD**. A third build with a mounted optic the PMC has yet to unlock keeps its listed price. Buy it and check that offers whose last missing part was that optic now show **NLCKD**. Repeat with a barter for an armored rig with a plate the PMC has yet to unlock. A failed deal that delivers nothing leaves the item at its usual price.
- Check a stripped offer for a spawnable weapon, a functional bare weapon and an unlocked receiver attachment. Each should show **NLCKD** when all its eligible fitted parts are unlocked. Verify EFT’s usual purchase flow for a weapon body without a usable build.
- Exercise both directions of the rig barter above. A blocked rig offer consumes zero medkits. Buying the medkit with a rig consumes the payment and delivers the medkit. Repeat the unlocked-offer check with armor and a loaded magazine.
- Select a priced item and then an unlocked item. The unlocked offer stays selected, inspection works, and **Deal** is disabled. If the selected item unlocks during currency approval, accepting the dialog should spend nothing. **Optional if UI Fixes is installed.** Repeat selection with its Buy-tab shortcut.
- Switch from a regular trader to Fence and buy an already-unlocked item at Fence’s price. Switch back, check the label after a restock, and sell loose ammunition to a trader who buys it at the quoted price.

## Flea purchase controls

**Prevent buying unlocked gear on the flea market** is on by default under **F12 → Trading**. The flea switch covers every offer bought through the flea, including offers from SPT’s simulated sellers and offers listed by traders. A Fence listing also uses the flea switch if one is available. Buying directly from a trader uses the existing trader switch and its Fence exception. With the flea switch off, EFT handles flea purchases normally and the **+** badge still shows available unlocks. [Existing settings](../Client/Settings.cs)

Use the trader’s purchase rule on the actual item offered. Block a paid purchase only when the active PMC can already spawn the base item and has unlocked every eligible part fitted to that copy, including nested attachments. Both cash and barter deals use this rule. Packed cargo, loaded rounds and items given as payment do not affect it. Both screens use the same offer check. [Flea purchase guards](../Client/FleaPurchases.cs) · [Trader purchase guards](../Client/TraderPurchases.cs) · [Fitted-part traversal](../Client/GearClient.cs)

| Flea offer | Result |
| --- | --- |
| A rifle the PMC cannot yet spawn, with familiar parts | Allow at the listed price. |
| A spawnable rifle with a still-locked optic on an unlocked mount | Allow the whole rifle at the listed price. |
| The same rifle with an already-unlocked optic | Block purchase and show **NLCKD**. |
| A spawnable rig with a still-locked magazine packed inside | Block purchase. A still-locked plate fitted to the rig would allow it. |
| Loose ammo or a medkit, including a barter paid with unlocked gear | Allow under EFT’s usual rules. These items can lack a **+** badge and still be purchasable. |

Keep restricted offers visible and inspectable, with their price or barter requirements visible. Disable the purchase control and label it **NLCKD**. On hover, show **Already unlocked** on the first line and **Spawn it from equipment or modding screens** on the second. Preserve EFT’s existing availability checks for permitted offers. Refresh visible rows on catalogue changes and clear any old restriction when EFT reuses a row for another offer.

Enforce the setting locally. Recheck the current setting and the exact offers at final confirmation, before spending currency or handing over barter items. For a multi-offer purchase, identify any blocked offer and decline the whole confirmation so the player can revise it. EFT’s normal quantities and pack sizes apply to allowed offers. SPT continues to process direct submissions and record gear delivered to the PMC.

Reuse the active PMC’s catalogue. Allow browsing during the initial read and hold purchase confirmation until it completes. If the first read fails, allow the normal deal. If a later read fails, use the last successful snapshot for that PMC. After a delivery that can earn an unlock, hold the next confirmation until the acquisition refresh completes. Then update matching offers across sellers while the results stay open. [Catalogue refresh](../Client/GearClient.cs)

### Flea purchase acceptance checks

- Find the same spawnable rifle with the same still-locked optic listed by a simulated seller and a trader on the flea. Both offers should allow purchase. Buy from the simulated seller and verify one charge and one delivery. Once the catalogue refreshes, matching offers from both seller types should be restricted. A rifle with another missing part stays purchasable. A failed purchase earns nothing.
- Exercise the cases in the table for cash and barter. Try a mixed multi-offer confirmation and verify that it consumes no payment and delivers no items. Retry with only permitted offers.
- Set the trader and flea switches to opposite values in both combinations and check the same trader item through both screens. Check direct Fence purchases separately. Toggle the flea setting or unlock the item while confirmation is open and verify the final decision uses the current state.
- Check an initial read failure, a delayed post-purchase refresh, and a switch to another PMC. Scroll a blocked row offscreen and reuse it for ammo to verify EFT restores the purchase control. Verify direct SPT purchases still follow native rules.

## PMC sale restrictions

Trader sales and flea listings have independent F12 switches under **Trading**. Each enabled switch covers every template in the PMC’s issuable catalogue. Every physical copy receives the same treatment, including Found in Raid gear. A receiver without an issuable build can be sold when its fitted parts and contents also pass. [Client sale checks](../Client/GearSales.cs)

This covers firearms, melee weapons, attachments, magazines, armor, removable plates and wearable equipment, including modded items in those families. The exclusions for special weapons, ammunition, grenades, built-in inserts and quest-only items apply to sales too. Loose rounds, medicine and barter goods use each market’s ordinary sale rules.

| Where the player sells | Default sale behavior |
| --- | --- |
| Trader **Sell** tab | All traders, including Fence and modded traders, decline covered gear. A blocked item has no sell quote and cannot be staged through drag, quick-sell or multiselect. |
| Flea **Add Offer** | Prevent selecting covered gear for a player listing, whether it is offered singly, in a batch or as a pack, for currency or barter. Purchases from traders and simulated sellers follow the separate flea purchase setting. |
| Post-raid Scav **Sell All** | Fence buys the remaining Scav loadout at the normal quote, including weapons and equipment. Gear transferred to the PMC stash follows the PMC sale rule if the player later tries to sell it. |

For a PMC sale, check each offered item and everything that would go with it, including fitted parts and nested cargo. A magazine inside an otherwise saleable case blocks the sale until the PMC removes it. Reject a mixed submission as one sale so the player can remove the restricted item and retry. On the **Buy** tab an unlocked rig can still pay for a medkit. Quest hand-ins can also accept covered gear.

### Sale enforcement

- **Client checks.** The client returns an empty trader quote for a restricted tree. The flea checks selection eligibility and the final offer. A catalogue read supplies which models the PMC can issue. [Client sale checks](../Client/GearSales.cs)
- **Direct submissions.** SPT handles requests that reach the server, including submissions from other mods. Each local sale preference applies in its respective EFT screen.
- **Scav payout.** The transfer screen uses `Trader.GetItemPriceOnScavSell` and can also call `Assortment.PrepareToSell` while submitting the loadout. Allow this path for the whole loadout. SPT already routes `SellAllFromSavage` to its separate Fence payout handler. [Fence payout](https://github.com/SP-Tushonka/server-csharp/blob/4.1.6/Libraries/SPTushonka.Server.Core/Controllers/TradeController.cs#L232-L245)
- **Existing flea offers.** Apply the restriction when adding a new offer. SPT handles pending listings, including purchases, renewals, cancellation and expiry.

### Sale acceptance checks

- With trader protection on and flea listing protection off, a spawnable magazine gets no trader quote and can be selected for an otherwise valid listing. Reverse the switches and verify the opposite result. Enable the corresponding protection after staging and check that confirmation rejects the sale. [UI-09 and managed fixtures](TESTING.md#focused-menu-checks)

- Try a free magazine and a looted Found in Raid magazine at a regular trader, Fence and the flea, including with the flea’s Found in Raid requirement disabled. Check an unissuable receiver in the controlled fixture. Check an allowed ammunition sale and a medkit listing at their normal price and fee. **Optional if Scorpion is installed.** Repeat the quotes at Scorpion. **Optional if WTT-Armory is installed.** Include an unearned attachment from its catalogue.
- Stage a mixed trader batch or flea pack with an unlocked magazine inside a case. Confirmation must preserve the items and cash. Unpack the case and retry. Submit the same gear directly to SPT and verify its native handlers receive the request.
- **Skipped in automated UI runs. A human tester runs UI-15.** After a successful Scav run, sell a rifle and its attachments with **Sell All** and verify Fence mails the full normal payout. Repeat with a partial transfer. Gear kept by the PMC must be refused at Fence’s regular Sell tab and on the flea. Only gear transferred to the PMC earns unlocks.

## Server and client design

The SPT server owns unlocks and item creation. The BepInEx plugin adds unlocked choices to EFT’s existing menus on each participating player’s client. Fika headless handles ordinary EFT items during raids. Use the `Client/` and `Server/` solution layout from `SPT-HideLockedFlea` and the `SPT-Infil` build conventions. Build with `./build.ps1` and package the player plugin under `BepInEx/plugins` and the server mod under `SPT_Runtime/user/mods`. [SPT 4.1 server mod guide](https://github.com/sp-tarkov/wiki/blob/main/SPT_41/Server_40_to_41.md)

### Why the catalogue lives in the profile

A PMC can claim an optic by mail and lose their only copy in a raid. Saving the unlock in the PMC’s profile keeps the optic available after it disappears from inventory. Restoring a backup brings back the matching inventory and unlocks, a wipe starts a fresh catalogue, and each Fika player keeps their own progression.

Store a single `net.liquidwarp.catalogue` entry in `SptProfile.SptData` extension data with a schema version, the set of earned template IDs, its revision, and separate receipts for the latest spawn and stash cleanup. Each template is recorded once. Saving the receipts alongside inventory makes the two actions recoverable after a lost reply. Keep the selector cache and its revision in memory and fetch a fresh catalogue on reconnect. Keep missing mod templates dormant so reinstalling an item mod restores its entries.

A separate file keyed to the character would also work. It would need to be backed up, restored, and reset together with the profile, even when a wipe reuses the same account. Using SPT’s existing save path keeps those operations together.

### Discovering and issuing gear

Resolve standard weapon builds from presets and baseline non-Fence trader assortments after item mods have initialized. A trader restock or a change in trader access earns zero unlocks.

Observe completed inventory actions individually, including actions in the same request. Follow new or transferred roots into the PMC’s inventory. Mail claims can move an existing tree without emitting new item IDs. On login, the profile-list prefix waits for the PMC’s inventory gate and scans their holdings before SPT clones the profile. Stash entry also refreshes owned roots. [Profile-load tests](../Tests/ProfileLoadTests.cs) To catch a direct grant from another mod that is immediately discarded, also inspect the owned tree just before it leaves the profile. Update the catalogue cache when its revision changes. The equipment picker can refresh its rows in place. An open attachment dropdown picks up new choices the next time EFT builds its list. [SPT inventory controller](https://github.com/SP-Tushonka/server-csharp/blob/4.1x-dev/Libraries/SPTushonka.Server.Core/Controllers/InventoryController.cs)

A reconnect loads the full catalogue and latest spawn receipt. On later catalogue reads the client sends its cached revision. The server scans owned gear and returns the earned, issuable templates and weapon builds when the client needs a new snapshot. Out of raid, the client checks every requested template against that snapshot immediately before submission. If a reset removed a selected model, the whole selection stays unsent. The client groups copies into one line per template in template ID order. [Client submission](../Shared/SpawnSession.cs) · [Batch construction](../Shared/GearProtocol.cs) The receipt endpoint waits for the profile gate, retries an outstanding save and checks a restored catalogue for newly available standard parts on earned weapons. It returns the recorded operation receipts. Inventory actions and catalogue reads perform ownership discovery. [Server routes](../Server/Routers.cs) · [Receipt recovery](../Server/GearService.cs)

The spawn handler trusts the client’s unlock decision. A direct caller can request a model the PMC has yet to earn. The server resolves the PMC from the session, checks the requested build is available and creates fresh item trees with unique IDs and remapped parent links. It stages each tree in a copy of the main stash so a placement failure leaves the whole batch unissued. The receipt records the lines in the order received. [Spawn handler](../Server/GearService.cs) · [Batch placement](../Server/SpawnBatch.cs)

Serialize the grant with the PMC’s inventory changes. Save the receipt and inventory together, then return SPT’s `ProfileChanges` item delta and the issued root IDs. A repeat of the same sequence and payload resolves to the original IDs. For equipment presets, the weapon line carries `bareWeapon` so a receiver and a standard weapon have distinct receipts. Older receipts use the standard build. An older sequence or a reused sequence with different contents triggers a refresh. After a lost reply, reconcile those IDs with the profile before applying any delta again. Only pass acknowledged items into EFT’s equip, install, or assemble action.

**Client integration points.** Catalogue patches `EquipItemWindow.GetAvailableItems` and `ItemSelectedHandler` in the equipment picker. The main menu’s screen-change event binds each registered editor view. On forward navigation it can fire before EFT assigns the new controller’s screen, and on Back it follows display. Both editors append missing catalogue rows in `DropDownMenu.OnMenuOpen`, after EFT populates the list. EFT renders the appended attachments using its standard dropdown item view. Direct callers of the selectors’ `GetItemCollections` receive the underlying choices. Live Modding checks and installs parts through `DropdownManipulation.SelectCheck` and `Select`. `EditBuildScreen.GetMissingBuildItems` and `TryToAssembleBuild` provide the assembly boundary. The client sends grants through `SendOperationRightNow` on EFT’s inventory queue. EFT applies `ProfileChanges` before invoking its immediate callback. The mod then reads the server receipt and looks up the issued IDs in the main stash. The ordinary queued callback can fire before a request is sent. Preview items have a detached client-side owner and use EFT’s compatibility filters. The picker preserves existing owned-item choices, including entries supplied by other mods. [Equip From Weapon Rack](https://forge.sp-tarkov.com/mod/1136/equip-from-weapon-rack)

## Installed mod compatibility

The server reads loaded items and trader offers. The player plugin adds choices to EFT's selectors and hands acknowledged stash items to EFT for equip, swap, or assembly. With Choo² Trader Modding installed, it also filters Edit Build quotes and Quick Buy. The versions below were reviewed against the SPT 4.1.6 Fika installation. Each interaction check in this section is optional if the mod named in its heading is installed. [Optional mod checks](TESTING.md#optional-mod-checks)

### Make Shotguns Great Again 1.20.0

Jaeger sells the MP-700 with its required barrel and stock at LL2, and the Shorty with its required barrel at LL3. Both receivers lack a global default. Their Jaeger offers now supply their standard builds. [MP-700 offer](https://github.com/viniHNS/Make-Shotguns-Great-Again/blob/d66370bba72aeaa6a64398a69601d033688f0fc1/Server/db/weaponPresets/Assorts/Nitro.json) · [Shorty offer](https://github.com/viniHNS/Make-Shotguns-Great-Again/blob/d66370bba72aeaa6a64398a69601d033688f0fc1/Server/db/weaponPresets/Assorts/MP700_SHORTY.json)

For any weapon missing a usable default, use the simplest complete build a non-Fence trader sells. Consider cash and barter offers in the baseline trader assortments after content mods load. Match the offer's root to the exact receiver template and follow its fitted slots. Keep eligible mounted attachments, including an empty magazine if one is fitted. Omit ammunition, loose contents, barter ingredients, and merchant stock or condition data. Reject a candidate if the resulting tree is malformed, incompatible, or missing a vital part.

Rank the valid builds by **fewest fitted parts**, then **lowest listed trader loyalty level** (unspecified levels sort last). Break any remaining tie by comparing the sorted pairs of full slot path and template ID in ordinal order. This gives identical builds the same result even if a mod regenerates offer IDs or loads its offers in a different order. Cache the winner for the loaded content set so a restock or price change does not reroll it. If neither a complete offer nor a functional bare receiver exists, keep the receiver unlock and omit the standard-copy option.

Before the first restock, the server puts the selected weapon builds in one in-memory recipe cache shared by all PMCs. The full catalogue carries each earned, issuable weapon's template IDs, parent indices, and slots. The picker creates detached EFT items from that tree. The grant uses the same recipe with fresh inventory IDs. This also covers usable bare weapons and published defaults. A player who acquires the receiver by any qualifying route earns the standard build and its eligible fitted parts immediately. The full catalogue read credits missing standard parts for previously earned receivers, including receivers the player no longer owns.

The installed-data regression compares the catalogue tree with the actual stash grant for both MP-700s. Omitting the MP-12's global default puts Jaeger's two LL1 offers in competition. Both have three fitted parts. The wood build wins the slot-path comparison even with reversed rows and regenerated offer IDs. The stock-data regression compares fitted parts at every slot path in the 148 published weapon defaults.

### Choo² Trader Modding 2.1.2

Choo² builds its shopping list as it draws the slots in Edit Build. Its cost panel totals that list and **Quick Buy Items** uses it to submit real trader purchases. [Slot classification](https://github.com/Soulztorm/ChooChoo-TraderModding/blob/ee0c5c2c930df9eb868e44c7fb6a18810730a14c/ChooChoo-TraderModding_Client/Client/Patches/DropDownPatch.cs#L184) · [Quick Buy](https://github.com/Soulztorm/ChooChoo-TraderModding/blob/ee0c5c2c930df9eb868e44c7fb6a18810730a14c/ChooChoo-TraderModding_Client/Client/TraderModding/TraderModdingScript.cs#L272)

Catalogue skips Choo²’s price-tag creation for earned templates in dropdown rows and fitted previews. It clears only the slot’s purchase flag, preserving Choo²’s colour and detach decisions. Both Build Cost and Quick Buy then use its list of remaining paid parts. The lookup uses the active editor’s PMC inventory and applies regardless of the trader Buy-tab switch. A compatible earned model gets a row even when its last trader offer expires. [Optional client integration](../Client/TraderModding.cs)

On a catalogue revision the integration refreshes fitted slots and their total. An open dropdown keeps its search and selection until it closes. Quick Buy checks catalogue readiness and the quoted templates before Choo² submits a purchase. A redraw gives Choo² fresh shopping and detach lists because either command may still be iterating its original list across an inventory acknowledgement. Assemble supplies any missing unlocked copies. [Client integration](../Client/TraderModding.cs) · [Quick Buy submission](https://github.com/Soulztorm/ChooChoo-TraderModding/blob/ee0c5c2c930df9eb868e44c7fb6a18810730a14c/ChooChoo-TraderModding_Client/Client/TraderModding/TraderModdingScript.cs#L272-L345)

Choo² awaits EFT’s assembly task. An isolated check on Unity Mono with HarmonyX 2.9 previously found that even an identity transpiler on the planner could lose its move list. For an owned receiver, Catalogue reuses the click’s initial shortage count while the inventory is unchanged. It recounts after waiting for a pending catalogue read or receiving new parts. Catalogue supplies those parts before assembly and leaves planning, placement and rollback to EFT. [Build assembly](../Client/BuildAssembly.cs) · [Choo² assembly callback](https://github.com/Soulztorm/ChooChoo-TraderModding/blob/ee0c5c2c930df9eb868e44c7fb6a18810730a14c/ChooChoo-TraderModding_Client/Client/Patches/EditBuildScreenPatch.cs)

**Verification.** UI-17 checks an all-earned build and a mixed shopping list through Quick Buy and Assemble. UI-18 changes unlocks with the same plan open and checks pooled rows and fitted tags in both directions. UI-06 covers stock assembly. [Choo² UI cases](TESTING.md#trader-modding-in-edit-build)

### UI Fixes 6.0.4

`EditBuildScreen.IsAcceptableItem` can exclude loose weapon bodies from the picker when no body is selected. UI Fixes’ `FindItemBodyPatch` admits eligible weapons. With no selected physical receiver, Catalogue returns control to EFT and its installed body-picker patches. Opening Edit Build on an owned weapon supplies that receiver directly. The equipment picker can issue a standard copy if the player needs one. [Assembly](../Client/BuildAssembly.cs) · [UI Fixes body filter](https://github.com/tyfon7/UIFixes/blob/v6.0.4/src/Patches/WeaponModdingPatches.cs#L893-L933)

UI Fixes attempts a swap in the four-argument `WeaponModdingManipulation.Select` when a slot is occupied. HarmonyX can run both prefixes on that method even when one has already handled the swap. Catalogue handles live replacements in the dropdown’s availability check and click handler, before they call that method. Empty-slot installs and removals that stow the part use EFT’s selector. If either item has lost its inventory address, hover and click report the stale row before EFT reads its parent. The November 28 client log recorded this case for an AKS-74U DC and a Pilgrim during row refresh. [Live Modding patches](../Client/Selectors.cs) · [UI Fixes swap](https://github.com/tyfon7/UIFixes/blob/v6.0.4/src/Patches/WeaponModdingPatches.cs#L324)

In live Modding, catalogue previews run EFT’s move or swap simulation for both hover and click. A failed simulation returns the same error as an owned attachment. Only a successful click requests a part. After acknowledgement the client verifies the screen’s selector, displayed item, slot parent, and previous occupant. It calls the three-argument `Select` with the issued stash item to perform the install and play the native selection sound.

For a loaded magazine, live Modding simulates a swap directly into the main stash. It can use the cell freed by the incoming part. If the magazine cannot fit, the swap fails and the original stays fitted. For other occupied slots, the client simulates a swap using the sorting table to hold the displaced part. If the table has no usable space, it tries a stash cell or the incoming part’s grid position. Once EFT completes the swap locally, the client queues a normal discard of the displaced tree if it is still at that address. Locked contents block the replacement. Choosing **NONE** simulates a discard directly from the slot and submits it on a successful click. This needs no free storage space. A loaded magazine or a disabled discard setting uses EFT’s ordinary move to storage.

At the start of `WeaponAssembler.Assemble`, Catalogue records the selected weapon’s fitted attachments by physical copy and excludes loaded magazines and cylinders. EFT needs its usual space to place the parts. Only a successful result triggers cleanup. Before each discard, Catalogue checks that the original part is loose in the main stash, its tree contains only recorded parts, and it has no locks or loaded magazines. This preserves a refitted optic, a child stripped from an incoming mount, and unrelated sorting-table items EFT returns to the stash. A cylinder that started loaded survives even if EFT stows its rounds separately. [Build assembly](../Client/BuildAssembly.cs)

**Optional if UI Fixes is installed.** Repeat the stock live-swap checks with UI Fixes enabled and disabled. Test an owned and an unlocked replacement on a weapon, helmet and plate carrier. Hovering and blocked clicks preserve both items. Swap out a magazine with one round and confirm that the same magazine and round are in the stash after reopening the profile. Repeat with an empty magazine and a mount with an optic and confirm that both displaced trees are gone. Repeat by choosing **NONE** for each fitted part. Disable automatic discard and confirm that **NONE** stows the mount with its optic. Try an owned replacement with a full stash. A catalogue grant still needs stash space for the new part. Closing the screen before acknowledgement leaves any issued part in the stash.

**Check Assemble** with a build that drops a mount and refits its optic. The optic should move to the new mount. The old mount and an empty removed magazine should disappear with automatic discard on and stay in storage with it off. In both cases, keep parts stripped from an incoming mount and unrelated items returned from the sorting table. Try a full stash, verify that placement fails, then free space and retry. Account for the magazine and all rounds when removing a loaded cylinder.

### Modding Stats Helper 1.2.0

The 2026-11-26 EFT log records two null-reference exceptions in `ShowMeTheStats.ShowTooltipPatch.Prefix` from `HoverTooltipArea.Show`. The helper remembers the last item hovered in a grid and reads its attributes in a general tooltip handler. A control can request a tooltip before an item supplies that context. The stacks identify the handler but leave the hovered control and the null value unknown. [Tagged tooltip source](https://github.com/Soulztorm/Wara-ModdingStatsHelper/blob/84ae5472cb397ae1f38d378987e39c447f6c68a4/Wara-ModdingStatsHelper/Client/ShowMeTheStatsPatches.cs#L25-L63)

Each catalogue preview has a detached EFT item controller and address. EFT binds that owner to the native item view. The native view handles hover and Ctrl comparison. The generic tooltip exception still needs a comparison with Stats Helper alone.

**Optional if Modding Stats Helper is installed.** Check Stats Helper alone and then with Catalogue. Hover a generic control before the first item, then compare owned and unlocked parts over empty and occupied slots. Repeat after closing and reopening Modding and Edit Build. Check that stats follow the current item and that catalogue rows introduce no additional exceptions or spawn requests.

### WeaponBuilderSearch 2.0.0

EFT raises `OnMenuOpen` after creating the native rows and before positioning the dropdown. Catalogue adds its rows through EFT’s factory during that event. WeaponBuilderSearch indexes the finished list in its postfix on `DropDownMenu.Show` and clears its TextMeshPro search field. Reopening the dropdown on a catalogue update used to reset a query in progress. [Search hook](https://github.com/maschine34675/WeaponBuilderSearch/blob/103db3c63b6e924098e0d9a12a8346b12f1b8c67/Patches/DropDownMenuSearchPatch.cs) · [Search field and row indexing](https://github.com/maschine34675/WeaponBuilderSearch/blob/103db3c63b6e924098e0d9a12a8346b12f1b8c67/UI/AttachmentSearchController.cs#L17)

Modding and Edit Build read the catalogue when the editor opens. Inventory deliveries and catalogue commands can update it during a visit. The active dropdown keeps its search text, focus, caret and scroll position. The next slot opening uses the updated cache. Reopening the editor also picks up gear silently granted by a server mod.

**Optional if WeaponBuilderSearch is installed.** Check a zero-result query while a matching part unlocks. The active query and focus should survive the update. Reopen the slot, search again, and verify the new part appears once. Repeat after returning with Back and switching slots. Repeat with fewer than six rows. Typing and filtering must issue zero items. UI-04 checks the stock live Modding dropdown with a loaded magazine fitted.

### Other installed overlaps

EFT’s text-only equipment rows can lack a main image. During binding, Catalogue supplies a shared, inactive image to any such row so item-view callbacks can safely access it. A finalizer clears the placeholder on return or exception, before EFT displays or reuses the row. This also covers Foldables 1.1.1, whose raycast callback accesses the image when binding a foldable headset such as the Razor. [Text-row hook](../Client/TextOnlyPickerRowPatch.cs) · [Foldables raycast patch](https://github.com/ozen-m/SPT-Foldables/blob/f560b24b9880c317621c6e7c46d6ac21c060d483/Foldables/Patches/Sizes/ImageRaycastPatch.cs#L20-L25)

Equip From Weapon Rack contributes owned choices and writes their location tags. Catalogue choices are appended after its enumeration. When a catalogue row is the only choice, the final picker refresh hides EFT's empty-list message and labels the row **SPAWN**. Foldables 1.1.1 unfolds worn gear after EFT applies or swaps an equipment build. Fika uses ordinary issued items during raids. [Weapon Rack enumeration](https://github.com/DrakiaXYZ/SPT-EquipFromWeaponRack/blob/1.6.0/Patches/EquipItemWindowListPatch.cs) · [Foldables preset callbacks](https://github.com/ozen-m/SPT-Foldables/blob/f560b24b9880c317621c6e7c46d6ac21c060d483/Foldables/Patches/Operations/EquipBuildPatch.cs#L9-L49)

The SPT 4.1.6 compatibility check registered 21 callbacks from the installed UI Fixes, Choo², WeaponBuilderSearch, Equip From Weapon Rack, Foldables, TraderSearch, Improved Tab UI and Modding Stats Helper DLLs alongside Catalogue in a managed process. UI Fixes admitted a loose receiver, excluded a locked receiver, and its swap prefix ran alongside the live Modding checks. Foldables’ native ApplyBuild callback ran during the Mossberg preset round trips. TraderSearch shares the trader and listing screens, while UI Fixes’ Buy-tab shortcut selects through EFT. Catalogue leaves that selection visible and checks Deal, exchange and purchase independently. [UI Fixes shortcut](https://github.com/tyfon7/UIFixes/blob/v6.0.4/src/Patches/TradingAutoSwitchPatches.cs#L109-L114) · [TraderSearch](https://github.com/maschine34675/TraderSearch) · [Preset fixtures](../Tests/Test-EquipmentPresets.ps1)

On the SPT 4.1.6 Fika client, WeaponBuilderSearch kept focus while a partial query was completed. The WTT C-9 mail transfer and a Kobra shade bought through the flea each cleared the missing-unlock tab in the open view. The **Hunter** preset stayed on **Pouches** and changed from ready to missing gear after a catalogue reset with Improved Tab UI installed. FeatureTweaks has `disableFleaSelling` enabled on this installation, so testing player listings requires another configuration. [UI test plan](TESTING.md)

The installed WTT-CAG 1.1.0 data for the **Velmet Perun-6 SOF LC (MaWka)** carrier references a back-armor template (`69af8d023afede5701c2a153`) that EFT could not find. Browsing the expanded catalogue produced one Catalogue preview warning. The picker continued to display and issue other items. Catalogue caches the failed preview until the preview cache is rebuilt. [Picker implementation](../Client/Selectors.cs)

## Automated test suite

Run `./build.ps1 -Test -SPTPath $sptPath` with the .NET 10 SDK and a compatible SPT installation. The build restores PowerShell 7.6 as a local .NET tool and runs the client contract and equipment preset fixtures in separate processes. This keeps both on .NET 10 because SPT 4.1.6’s Harmony cannot patch methods on .NET 11. [Build targets](../Directory.Build.props) · [Test host version](../.config/dotnet-tools.json)

To check the installed DLLs alone, run `dotnet tool restore` from the repository root, then `dotnet tool run pwsh -- -NoProfile -File ./Tests/Test-Contracts.ps1 -SPTPath $sptPath`. This round-trips a profile with SPT’s serializer and checks EFT’s selector signatures, private fields, and callback order using Mono.Cecil. Supply `-ClientAssembly` with the built client DLL to also exercise its Harmony patches.

The NUnit suite under `Tests/` drives the stock inventory queue, placement, trader assort, sale, and save handlers with read-only SPT data and temporary profiles. Client tests record submitted commands and supply delayed, lost, or rejected acknowledgements. The coverage below describes the behavior each layer is responsible for.

| Coverage | Assertions |
| --- | --- |
| Trader purchases | Regular and Fence offers stay locked in the catalogue across stock and loyalty changes. A failed purchase earns nothing. Buying a rig credits the rig and its packed magazine, charges the price once, and leaves other stock unearned. After the purchase, an open Buy tab waits for a fresh catalogue before accepting another deal. |
| Acquisition | Check ownership scans of retained PMC equipment, Scav gear before and after transfer, nested gear, collected crafts, partial mail claims, and a claim followed immediately by a discard in one request. |
| Persistence | Earn an optic, issue a copy and discard both physical copies. A separate process runs SPT’s stock profile loader and saver with the Catalogue server assembly absent. It changes an ammo stack and saves to disk. On reload, Catalogue must see the changed stack and the historical unlock, preserve the spawn and discard receipts, and issue exactly one optic for the next request. Other fixtures compare an earlier snapshot and a fresh character. [Integration test](../Tests/IntegrationTests.cs) · [Stock save process](../Tests/StockProfileSave.cs) |
| Spawn and sale policy | A customized weapon yields one factory build plus its earned parts. Check fresh IDs and empty magazines. Verify Found in Raid defaults to off and enabling it marks new gear and fitted parts in the inventory response and saved profile. Direct trader sales pay the quoted price and direct flea listings reach SPT. |
| Placement and retries | A reset during receipt recovery cancels a stale client selection before submission. A direct request for an unearned model with a usable build succeeds. A missing build or a full stash leaves the entire batch unissued. Replaying the same request after profile reload creates zero additional copies. A deliberate second request creates a distinct copy. |
| Equipment preset switches | Run EFT’s loadout planner with the client patches. Alternate the stock and Magpul Mossbergs three times and verify both receivers and their fitted part IDs. Check reversed plates, backpack grid positions and rotations, and mixed magazines, including equivalent runs split into separate stacks. An incomplete rig receives zero parts. Providing loose ammunition allows a second rig to be assembled and reused. |
| Inventory unlock tabs | Check spawnable templates, fitted grandchildren, packed gear, an examined receiver missing from the catalogue, conditional replies, an unknown catalogue, and a cached raid snapshot. Verify the mod leaves the inspect description hook free. |
| Spare magazines | Try equipped and stashed weapons with loaded, unlocked magazines. For each footprint, verify the empty copies in the main stash, the count in the success notification, and the original rounds in the fitted magazine. With room in worn gear but too little stash space, verify that only the stash-space warning appears. Check dismissal, a model swap before clicking, and eligibility with a fixed, missing, or locked magazine. |
| Equipment, Modding, and Edit Build | Check both equipment picker factories and the final location-tag hook. Check catalogue and owned attachment choices in live Modding and Edit Build. Check vital-slot hover on equipped weapons and weapons in the stash. Check access to both editing menus with the Workbench bonus active and inactive, including raid and Hideout contexts. Previewing, saving, cancelling, and clicking a conflicting attachment send zero spawn requests. A build needing two identical parts with one already owned requests exactly one. After acknowledgement, equip uses the returned ID. Closing the screen after a valid request leaves the issued item in the stash. |

The stock UI regression uses one Standard USEC. After trader selection, the mail check hovers the glasses’ unlock badge and artwork before claiming them. The equipment picker then issues the glasses and hides their catalogue row on reopening. In Modding, smoke checks the dropdown with a loaded magazine fitted. The regression fits the empty Colt STANAG and spawns three spares from an M9A3’s context menu. The runner’s saved profiles identify the displaced loaded rifle magazine and the three new empty pistol magazines. [Stock menu checks](TESTING.md#stock-menu-checks) · [SPT UI session skill](../Skills/spt-ui-session/SKILL.md)

The focused equipment preset check can reuse the glasses. Saving the loadout and discarding its only pair gives Equip one earned item to supply. Assembly, preset cancellation, confirmed cleanup, Debug actions and craft collection also have focused checks. The craft fixture starts a fresh disposable PMC with a completed Lavatory craft. The NUnit and client fixtures cover inventory permutations, request timing, examination and save persistence. Live PMC and Scav raids, Fence’s post-raid payout and shared Fika raids require human testers. [Focused menu checks](TESTING.md#focused-menu-checks) · [Craft fixture](TESTING.md#craft-fixture) · [Fixture coverage](TESTING.md#checks-covered-by-fixtures) · [Human raid checks](TESTING.md#human-raid-checks)
