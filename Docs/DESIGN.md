# Catalogue

Each PMC has a permanent equipment catalogue. The first time the player acquires eligible gear, it unlocks for use in EFT’s equipment picker, Modding, and Edit Build. The unlock survives the loss of the last copy.

[Settings](#f12-configuration) · [Unlock rules](#what-earns-an-unlock) · [Menus](#using-unlocked-gear-in-efts-menus) · [Implementation](#server-and-client-design) · [Patches](PATCHES.md) · [Verification](#verification)

For example, extract with a customized rifle and the weapon-slot picker gains one **Spawn** entry for its standard build. The parts fitted to that build unlock immediately, even if the recovered rifle used different parts. The recovered optic and mount also become individual choices in Modding and Edit Build, even after the player loses the rifle in another raid.

## Item categories

The [server settings](../Server/ServerSettings.cs) load before [gear definitions](../Server/GearDefinitions.cs) cache eligibility and build recipes. The optional `categories` object in [settings.json](../Server/settings.json) defaults every omitted switch to `true`. Changes take effect on server restart. The examples below assume all three switches are on.

Both sides use the [same template families](../Shared/GearCategories.cs). `gear` covers weapons, melee, attachments, magazines and wearable equipment. `ammunition` covers rounds, their boxes and grenades. `consumables` covers medicine, food and drinks. Supply-specific quantity and condition checks still apply. A disabled container can hold eligible items, and a disabled weapon can still offer ammunition for its caliber.

The [ledger](../Server/UnlockLedger.cs) keeps historical unlocks. Eligibility filters discovery, auto-examination, issuance, restoration and cleanup. Disabled items cannot be issued, even through an old unlock or a mixed request. With ammunition off, spares arrive empty and cleanup handles loaded rounds like locked rounds. With gear off, Modding and Edit Build keep replaced parts.

Each [catalogue reply](../Shared/GearProtocol.cs) includes the switches. If the switches change across a server restart while the ledger revision stays the same, the [client](../Client/GearClient.Items.cs) requests the full list. It keeps the previous snapshot until the read succeeds, then clears cached template coverage and refreshes menus and badges. A failed read leaves the next refresh free to retry. The global F12 switches and trader loyalty setting remain independent.

**Verification.** [Server tests](../Tests/CategoryTests.cs) cover all eight combinations, legacy settings, saved unlocks, debug actions and mixed inventories. [Client tests](../Tests/InventoryBadgeTests.cs) cover cached badges, purchase checks and removal of fitted parts. In game, disable ammunition and check weapon and magazine menus, the Throwables submenu and loaded spares. Disable gear alone and verify an owned weapon still offers ammunition and a removed optic stays in storage.

## F12 configuration

The player’s F12 menu exposes nine switches, all **on** by default, and two one-shot Debug buttons. Feature descriptions below use the defaults. [Client settings](../Client/Settings.cs)

### Gameplay switches

| F12 setting | On | Off |
| --- | --- | --- |
| Show stash cleanup button | Display **Discard unlocked items** in the PMC stash when any category is enabled. | Hide the button immediately and dismiss an open confirmation. A confirmed cleanup can finish. |
| Automatically discard replaced parts | Replacing a part or choosing **NONE** discards the fitted tree. Loaded magazines go to storage with their rounds. Edit Build discards original attachments left loose in the main stash after success. | Stow the part and its contents in live Modding. Keep all Edit Build leftovers. If storage is full, report the placement failure. |
| Prevent buying unlocked items from traders | Show **NLCKD** and block cash and barter deals when the offered item and every eligible fitted part are in the PMC’s spawnable catalogue. Fence uses its ordinary purchase rules. | Show the trader’s price or barter requirements and allow the paid deal. Eligible items delivered by the deal still count toward unlocks. |
| Prevent buying unlocked items on the flea market | Apply the same item and fitted-part check to simulated sellers and traders on the flea. | Use EFT’s native flea purchase controls. |
| Prevent selling unlocked items to traders | Block PMC sales to any trader, including Fence, when the item or any fitted or packed item is issuable. | Use the trader’s ordinary sale rules. |
| Prevent listing unlocked items on the flea market | Block new flea listings containing any issuable item, including fitted or packed items. | Use the flea market’s ordinary listing rules. |
| Allow Modding and Build before constructing the Workbench | Grant early access from the stash context menu and the bottom-menu Edit Build button. | Use EFT’s Workbench bonus for both entry points. |
| Modify equipped gear | Open Modding on worn gear such as armor, armored rigs and helmets out of raid. Equipped weapons also support vital part changes in Inspect and Modding, plus Edit Build. | Keep EFT’s equipped gear restrictions. |
| Disable insurance | Treat every item as ineligible for new insurance and advance past the pre-raid insurance screen. | Use the usual eligibility checks and raid preparation flow. |

All F12 switches live in the player’s BepInEx config. Their values apply to every PMC played from that client installation. On upgrade, **Modify equipped gear** inherits the former **Modify equipped weapons** preference. Each Trading switch inherits its previous **gear** setting under the new **items** name. A saved value under the new name always takes precedence. [Plugin](../Client/Plugin.cs) · [Settings](../Client/Settings.cs)

On EFT build 48982, Catalogue hides **Insure** through `ItemContextInteractionsSwitcher.IsActive` and blocks the action through `IsInteractive`. The same switch marks wrapped items ineligible in `InsuranceCompany.ItemTypeAvailableForInsurance(InsuredItem)`. Normal raid preparation and group invitations consult `MatchmakerOperation.CanShowInsuranceScreen`. Returning false sends the player through EFT’s usual accept-screen branch. SPT processes existing policies and returns as usual. [Insurance patches](../Client/Insurance.cs)

Stash button visibility and flea purchase controls update on their config entries’ change events. EFT reads the current setting when binding trader offers, quoting a sale, or checking Workbench access. Deal and sale submission also read the switch at click time. Live Modding uses the discard setting when applying a swap. Edit Build uses it when EFT starts assembly. [Stash button](../Client/StashDiscardButton.cs) · [Live swaps](../Client/Selectors.cs) · [Trader UI](../Client/TraderPurchases.cs) · [Workbench hooks](../Client/WorkbenchAccess.cs)

Opening a trader or the flea listing window refreshes the active PMC’s issuable catalogue. Each market reads its own switch at selection and again at confirmation. With protection enabled for that market, confirmation checks every offered item tree and asks the player to retry if a catalogue read is pending for eligible gear. With protection disabled, EFT can proceed immediately. [Client sale checks](../Client/GearSales.cs) · [Catalogue refresh](../Client/GearClient.cs)

Direct trader sales and flea listings follow SPT’s own rules. The server inventory hook tracks acquisitions. [Inventory action hook](../Server/Lifecycle.cs)

### Debug actions

Both buttons require the active PMC’s catalogue to be available out of raid. Only **Unlock all eligible** requires an enabled category. Show a confirmation naming that PMC and explaining the effect. Each click sends a one-shot command to the SPT server, which resolves the PMC from the session and updates the profile’s unlock ledger.

The [Debug drawers](../Client/Settings.cs) create their `GUIContent` labels and a shared empty `Il2CppReferenceArray<GUILayoutOption>` on first use so configuration binding can run outside Unity. Passing a managed array or omitting the options makes the IL2CPP wrappers allocate an array on each GUI event. The confirmation label belongs to the pending action and expires when the drawer sees a different or unavailable session.

- **Unlock all eligible** unlocks eligible items in enabled categories, including modded items, in one update. Supply thresholds are bypassed. Normal examination rules apply. The picker offers only issuable builds. The action creates zero inventory items. [Eligibility and recipes](../Server/GearDefinitions.cs)
- **Reset unlocks** clears the whole unlock history, including disabled categories. One normal ownership scan repopulates enabled categories from eligible items the PMC still owns. With every category disabled the unlock set stays empty. Handbook knowledge and the last spawn receipt survive the reset. [Ownership roots](../Server/Discovery.cs) · [Unlock ledger](../Server/UnlockLedger.cs)

Each Debug command runs on EFT’s inventory queue and saves the profile before acknowledgement. The ledger’s revision starts at zero and advances once per change to the set of unlocked templates. A client holding that revision can reuse its cached templates and weapon builds. A reset that replaces one unlocked model with another advances the revision even when the total is the same. The client orders the command and its catalogue refresh after outstanding reads. Sending a reset invalidates the cached revision, so spawning resumes after a successful full read. [Server catalogue](../Server/GearService.cs) · [Client cache](../Client/GearClient.cs)

### F12 verification

- With **Disable insurance** off, check **Insure** on an uninsured item and obtain a pre-raid quote. Turn the setting on and repeat. The action should disappear and raid preparation should skip the quote screen.
- Toggle **Show stash cleanup button** with the stash open, including while its confirmation is visible. Check that hiding dismisses the prompt without a deletion, showing restores one button, and the saved preference applies on reopening the stash.
- Exercise both discard settings in live Modding by choosing **NONE** and by selecting owned and catalogue replacements. Include a mount with an optic, a loaded magazine, a loaded cylinder, and a full stash. Assemble a preset under each setting. An empty magazine removed from the weapon is discarded with the switch on and stowed with it off.
- Change the buy switch, reopen the trader and check pricing, selection, barter payment, Fence and post-purchase discovery. Check the stash context menu after reopening it and the taskbar shortcut after reloading the profile at Workbench levels zero and one.
- Check a nested free copy, newly acquired gear, an unissuable receiver and a mixed sale. Toggle each market’s protection with a sale staged and check that a direct server submission follows ordinary SPT rules. Switch profiles on one installation and verify both settings follow the client while the unlocks follow the PMC.
- Unlock all, then reset a PMC with nested gear and a rack weapon. Check the resulting catalogue, handbook and last spawn receipt after reload. Repeat with every category disabled. Confirm that **Reset unlocks** stays available and that re-enabling a category only credits currently owned items. Test a delayed catalogue reply and a catalogue count returning to its previous value. [Verification](#verification)

## Keep unlocked items at full condition

The server reads `restoreUnlockedItems` from Catalogue’s [settings.json](../Server/settings.json) at startup. It defaults to `true` when omitted. Set it to `false` and restart the server to disable restoration for every player.

**Login and PMC raid results.** The [lifecycle patches](../Server/Lifecycle.cs) restore unlocked items in the PMC’s equipment, stash, sorting table and supported displays, including nested items. At login, Catalogue waits for `GameController.GameStart` to complete successfully. After a PMC raid, the `HandlePostRaidPmc` postfix runs after insurance and death losses and before SPT saves and backs up the profile. It skips transfers using SPT’s `isTransfer` argument. Profile reads between maps preserve wear and remaining uses. Finishing a Scav raid leaves the PMC inventory alone.

**Acquisitions.** A damaged rifle unlocks and repairs as soon as the PMC receives it, whether by Scav transfer, purchase, mail or extraction. Gear on the Scav keeps its original condition even if the model is already unlocked. Only items transferred to the PMC qualify for restoration. This keeps Fence’s **Sell All** payout based on the condition of the remaining Scav loot.

**Inventory batches.** The [server](../Server/Lifecycle.cs) collects the IDs of new and changed items in SPT’s response. EFT predicts some actions, so Catalogue also records the items used by successful `Heal` and `Eat` commands. For a Scav or mail transfer it finds the moved item by ID and records its contents as soon as the move succeeds. Reordering the inventory or packing another item later in the batch leaves the selection unchanged. Ordinary stash moves add nothing. Once all commands finish, Catalogue restores only those items still owned by the PMC. Fully consumed or discarded items stay gone.

**Unlock timing.** [Discovery](../Server/Discovery.cs) checks original condition first. Two partial CMS kits alone stay locked. Receiving a full kit unlocks the model, but older partial copies wait until they are used or the next full pass. Profile and catalogue reads can discover direct grants without repairing them. Debug commands save unlocks immediately and leave existing items alone. The next normal save persists repairs.

[Discovery and restoration](../Server/GearDefinitions.Condition.cs) use the same condition checks against each model’s template limits. Discovery runs them without changing items. Restoration repairs current and maximum durability, clears face shield hits and refills medical supplies, food, drinks and equipment charges such as the Cultist knife’s poison.

For a single affected item, [the ownership check](../Server/Discovery.cs) follows its parents back to a PMC storage root. A missing parent, cycle or sealed ammo box stops restoration. Full passes and larger batches use a preliminary scan and build a child lookup only when a repair looks possible. Fitted integral panels require an enabled, unlocked carrier and a matching slot in its recipe. Removable plates and packed items need their own unlocks.

The [server](../Server/GearService.cs) protects live edits with the profile save lock. Newly delivered items carry their final condition. Predicted moves and partial uses get a change entry for the original ID. Ammunition counts, fire modes and Found in Raid status follow SPT’s usual rules.

**Verification.** Leave a partial kit in the stash and unlock its model by buying a full one. Finish a Scav raid and transfer a damaged weapon. Check that the weapon repairs while the original kit stays partial. Check both durability values after reloading. Repeat with an already unlocked weapon and leave a damaged copy on the Scav. Check that wear survives a PMC transit and that the final PMC raid save includes the repairs. Repeat with restoration disabled. [Inventory tests](../Tests/InventoryRestorationTests.cs) · [Profile tests](../Tests/ProfileLoadTests.cs)

## Trader loyalty progression

Catalogue sets the minimum trade turnover to zero for every loaded loyalty tier by default. All nine stock traders with multiple tiers already have zero turnover requirements. The waiver affects trader definitions that introduce a positive threshold. Access quests, level and standing still apply. For example, Prapor’s LL2 requires level 6 and 0.70 standing. Offers retain their price, barter, quest and purchase-limit rules. [Server settings](../Server/ServerSettings.cs) · [Trader loyalty tests](../Tests/TraderLoyaltyTests.cs)

### Server and client behavior

The server reads `settings.json` beside the mod’s server DLL at startup. A missing file, read error, or invalid settings object stops startup before Catalogue applies any settings. In a valid object, omitting `disableTraderCurrencyRequirements` uses its default of `true`. Setting it to `false` preserves the loaded trader requirements. [Server settings loader](../Server/ServerSettings.cs) · [Default settings](../Server/settings.json)

The `IOnLoad` callback runs at `TypePriority = int.MaxValue - 1`, after ordinary trader registration and post-load edits and before Catalogue builds its recipes. It visits every trader in `TradersTable` and sets `MinSalesSum` to zero on each existing `Base.LoyaltyLevels` row. This covers custom IDs, currencies and tier counts. Replacing a trader’s base after this pass also replaces its thresholds. [Startup callback](../Server/ServerSettings.cs)

SPT’s trader-settings request reads these same bases and calls `TraderHelper.LevelUp` for each trader. A returning PMC who already qualifies can therefore advance on the next login, before making a deal. SPT keeps recording actual turnover in `TradersInfo[traderId].SalesSum`. After removing the feature and restarting, SPT uses the loaded trader thresholds. A reinstated minimum can lower the tier on recalculation if actual turnover falls short. The design needs no profile migration. [Promotion and assortment tests](../Tests/TraderLoyaltyTests.cs)

### Loyalty verification

[Trader loyalty tests](../Tests/TraderLoyaltyTests.cs) cover empty tiers, custom traders, repeated application and both settings. Prapor’s LL2 fixture uses the installed requirements. At zero turnover, the offer appears at the required XP and standing. One XP or 0.01 standing below keeps the PMC at LL1.

In game, compare the panel and tooltip with the returned tier. Check quest locks and Fence’s 6.00 standing boundary. Use a trader with a positive turnover threshold, make a trade with the waiver on, then disable it and restart. SPT should retain the turnover and apply the original minimum.

## Discard unlocked items

The PMC’s main stash has a blue broom icon directly below Lock on the lower-left edge of the grid. Hovering shows **Discard unlocked items**. Clicking opens EFT’s confirmation window.

> Discard unlocked stash items in enabled categories? Lock items you want to keep.

Cancel, Escape, or closing the window leaves the stash intact. Confirm runs the action once. When the server confirms the result, show only the number discarded, for example `Discarded 1 item` or `Discarded 0 items`.

### Which items count

Start in the main stash grid. A piece of gear stored in a grid is a candidate for removal with its entire tree. When a candidate must stay, continue searching its inventory grids. A rig holding locked medicine can still yield an unlocked magazine or pistol. Fitted attachments stay with their parent. Any item template can supply a storage grid, including modded items and nested cases. An EFT inventory lock protects the item and all its contents. Worn equipment, the sorting table, hideout displays, mail and Scav inventory are outside the search. [Stash traversal](../Server/StashCleanup.cs)

The candidate, its fitted parts and its packed contents must all be freely issuable, with exceptions for matching built-in armor panels and loaded ammo. Cleanup discards unlocked supplies, including rounds in magazines and chambers. It returns locked rounds from declared chambers, magazine cartridge slots and individual cylinder slots to the main stash. This applies to loose, fitted and packed magazines. Loose locked ammo in a rig still protects the rig. [Slot checks](../Server/GearDefinitions.cs) · [Stash cleanup tests](../Tests/StashCleanupTests.cs)

The server builds the issuable catalogue from earned template IDs filtered through `GearDefinitions.CanIssue`. Built-in armor panels go with their parent when its issuance recipe supplies that panel model in that slot. All four PACA soft panels qualify. Removable plates require their own unlock. A player-locked panel protects its armor, just as locked medicine protects its enclosing rig or a locked optic protects its mount. [Catalogue filter](../Server/GearService.cs) · [Gear families and exclusions](../Shared/GearCategories.cs) · [Issuance recipes](../Server/GearDefinitions.cs)

Each discarded tree counts once, regardless of attachment count, packed gear or stack size. A discarded rig containing a loaded magazine counts once. Retained items do not affect the total. Looted, bought and spawned copies use the same rule. Discarding the last physical copy preserves the unlock.

### Implementation

- The existing `InventoryScreen.Show` postfix binds the tab for the screen’s lifetime. EFT hides the stash heading when search is available. The tab uses the Lock control’s normal button face and sits immediately after Lock in the shared vertical layout. Confirmation rechecks the active controller and PMC. [Stash hook](../Client/Selectors.cs) · [Discard tab](../Client/StashDiscardButton.cs)
- The embedded broom is a 17 × 17 white sprite with antialiased edges. EFT stores the blue for Lock and Pin in the `PinLock_Mode_Icons` texture. The client tints the broom `#63BCD0`, sampled from Lock, and preserves the Lock image’s 175/255 opacity. The client reuses the sprite when Gear reopens. [Broom sprite](../Client/Assets/Broom.png) · [Discard tab](../Client/StashDiscardButton.cs)
- One item event runs under the session’s inventory lock after earlier queued operations. The server stages ordinary removals first. For each loaded tree it tries removing the tree and placing all locked rounds in the resulting main stash space. It combines matching rounds within that tree up to the loose stack limit, keeping Found in Raid status separate. If any stack fails to fit, the server drops that trial, including its insurance changes. [Item-event routing](../Server/Routers.cs) · [Cleanup plan](../Server/StashCleanup.cs)
- The save includes the cleanup sequence, request ID, deleted root IDs and returned stack IDs. Earlier receipts retain their replay data when loaded. EFT applies deletions before additions. The client checks both against the receipt. Replaying a lost response sends the original deletion IDs and the surviving returned stacks from the stash. Stale or conflicting requests produce an error. [Persistence](../Server/GearService.cs) · [Client acknowledgement](../Client/GearClient.cs)

### Acceptance checks

- Open the PMC stash and check the stock order of Lock, broom, Sort. Compare the idle broom with Lock and Pin for edge sharpness, tint and opacity. Hover the broom, click it and cancel. Check that Lock mode keeps its prior state. Toggle the F12 setting and reopen the Gear tab to check spacing and that only one broom appears.
- Put an unlocked magazine inside a storage case. Beside the case place an unlocked mount with an unlocked optic, a fully unlocked rifle with only a locked chambered round, an unlocked rig holding an unlocked magazine with one locked round, and loose cash. Expect `Discarded 4 items`. Reopen the profile and verify that both rounds are loose in the main stash and the case and cash remain. [Cleanup tests](../Tests/StashCleanupTests.cs)
- Repeat with a chambered rifle and mixed ammo in its fitted magazine. Check the returned counts and Found in Raid flags. With a locked optic, the rifle and all its rounds must stay intact. Fill the stash and try a loose magazine with more locked ammo types than freed cells. Check that it stays loaded until there is room for all stacks.
- Repeat with a deeply nested locked attachment, locked medicine in a backpack, a loaded cylinder, armor with an unearned removable plate, an unissuable receiver and an item protected by EFT’s lock. Check that each protected item stays in place and that safe gear in the backpack’s other cells can still be removed. An unlocked cylinder should leave its locked rounds in the stash. An unlocked PACA with its stock panels should count as one discard.
- Cancel and press Escape on separate attempts. Reopen the stash, double-click Confirm, and test an empty stash. Queue a move to the sorting table or load a round before confirmation. Check equipped gear and hideout displays, recover a lost reply after acquiring another eligible item, and spawn a fresh copy of a discarded model from its usual menu.

## Inventory tabs for gear still to unlock

A small gold **+** tab midway down an inventory tile’s left edge means an eligible item or one of its eligible fitted attachments is missing from the PMC’s spawnable catalogue. This applies to loot in PMC and Scav raids regardless of Found in Raid status. The equipment picker marks free copies **Spawn**. Protected trader offers show **NLCKD**. [Unlock rules](#what-earns-an-unlock)

| Item on the tile | Show **+**? |
| --- | --- |
| Eligible loose item or bare receiver | Yes until the template appears in the PMC’s spawnable catalogue. |
| Unlocked rifle with an unlocked mount and a fitted optic the PMC has yet to unlock | Yes. Removing the optic clears the rifle’s badge if every other fitted part is earned. A fitted magazine counts, including when empty. |
| Armor or armored rig with a removable plate not yet unlocked | Yes. An integral soft-armor insert or a spare plate carried in the rig’s grid cannot trigger it. |
| Unlocked backpack or rig holding a scope not yet unlocked | The bag or rig stays unmarked. The scope gets its own badge when its tile is visible. |
| Build whose eligible templates are all spawnable or quest-only item | No. |

### Placement and hover

Center the tab vertically on the left edge of the tile’s info panel, two UI units inside the tile. Use a gold plus sign on a compact dark backing, about the size of EFT’s Found in Raid checkmark. Keep the symbol upright when the item rotates. This leaves the corners available for names, hotkeys, wishlist and Found in Raid indicators, and the perimeter for EFT’s insurance, wishlist and trader selection borders.

The equipment-slot prefab includes a weapon mastery bar (`slot_layout`, `MasteringContainer/MasteringSlider`). If the visible bar overlaps the tab, place the tab two UI units to the right of the bar at the same height. Use the bar’s bounds after layout and restore the usual inset when it clears. Reserve the same space for the tab’s hover target as for its backing.

Hovering the tab shows **Unlocked** if the item is in the catalogue, or **Not yet unlocked** otherwise. A second line appears only for eligible fitted parts the PMC has yet to unlock, for example **1 attachment not yet unlocked** or **3 attachments not yet unlocked**. Count each fitted copy separately and exclude the base. Moving back onto the item restores its usual tooltip. Clicks, context menus and drags started on the tab go to the item as usual.

### Implementation

- Test the displayed instance, starting at its own template and recursively following occupied attachment slots. Tab visibility can stop at the first missing eligible template. Hover counts every missing eligible fitted part, including those nested under a parent the PMC has yet to unlock. Skip packed contents, ammunition and integral inserts. [Slot traversal and eligibility](../Client/GearClient.Items.cs) · [Gear categories](../Shared/GearCategories.cs)
- On EFT 48982, `Item.StringTemplateId` and `ItemTemplate.StringId` read the same ID. The client copies that string once per template wrapper into a weak-key cache and checks the category only when needed. Each scan still reads the current PMC unlocks and fitted slots. Indexing the native slot array avoids creating an enumerator for each compound item.
- Read `Item.Template` and `Slot.ContainedItem` through their virtual getters so the stash and inspection slots can supply their own values. Measure getter allocations after plugin loading finishes. The BepInEx startup hook in revision `482e958` copies method names during `Load()`, which inflates allocation counts. [Lookup code](../Client/GearClient.Items.cs) · [Wrapper checks](../Tests/Test-Contracts.ps1)
- The tab waits for the first catalogue snapshot, including a valid empty one. The server lists only issuable unlocks in `Templates`, so an earned receiver with no usable build still shows **+**. The client uses `Examined` for handbook synchronization. [Response filter](../Server/GearService.cs) · [Client cache](../Client/GearClient.cs)
- `GridItemView.UpdateInfo` binds the indicator to the native info panel. EFT calls it from `CheckSlot` after fitted parts change. One subscription refreshes all visible tabs on catalogue changes. Disabled panels leave the visible set. The main menu preloads the PMC snapshot for raids. Outside raids, opening inventory and receiving gear can refresh it. Tile draws and hovers use only cached data. [Unlock tab and preload](../Client/ItemUnlockTab.cs) · [Inventory refresh](../Client/Selectors.cs)
- The client subscribes to successful inventory additions when the main menu activates the prepared profile. Disposing that profile releases its controller and screen subscriptions. Opening the mail transfer screen refreshes the catalogue so a server-side grant can be visible before the first claim. Individual mail claims and **Receive All** raise the add event before EFT queues the transfer. The listener defers the read, flushes queued mail moves, then requests the catalogue so stationary tiles can clear **+** while the transfer screen is open. [Menu binding](../Client/ItemUnlockTab.cs) · [Catalogue refresh](../Client/GearClient.cs)
- Trader and flea purchases deliver item trees through EFT’s profile update handler. The same inventory subscription groups eligible additions from a delivery into one read after any earlier read finishes. It holds the open trader’s next Deal for covered items as soon as the items arrive, before EFT completes the purchase callback. A fresh catalogue updates all visible offers for that model, including other sellers’ copies. [Catalogue refresh](../Client/GearClient.cs) · [Visible tabs](../Client/ItemUnlockTab.cs)

### Acceptance checks

- Exercise the table above, then fit and remove the last missing part while the parent tile is visible. Compare two rifles of the same model with different optics. Check an earned, unissuable receiver with a test profile and a loaded magazine whose rounds are its only unearned contents.
- Open mail after a server-side grant and verify its catalogue change is visible before claiming. Claim one marked attachment by mail and leave a different unearned model in the message. Keep the transfer screen open and the stash item stationary. Its tab should clear while the unclaimed model stays marked. Use **Receive All** for the rest and repeat with a nearly full stash so only some transfers succeed.
- Buy one marked attachment from a flea offer with stock remaining. Keep the results open and check that its tab and the tabs on identical offers clear. A rifle fitted with that attachment and another part the PMC has yet to unlock should stay marked. Repeat with a rejected purchase and verify its tab stays visible.
- While a catalogue read is pending, check that an unknown catalogue never marks the whole inventory. In a raid, compare fitted and packed loot against the cached PMC catalogue. Only retained eligible gear should unlock on return.
- Check a 1×1 attachment with its mod-type and Found in Raid icons. Turn off **Disable insurance**, toggle wishlist and insurance on the item and verify the gold **+** tab stays at mid-left while each native indicator remains legible. Rotate a rifle, then compare its stash tile with its equipment slot while the mastery bar is visible. The tab should stay upright and move inward only where the bar overlaps. Check a selected trader offer and an out-of-stock offer at supported UI scales.
- Hover the tab, move to the item art, then hover the Found in Raid checkmark. Verify each shows its own tooltip, including the exact unlock message on the tab. Drag and right-click from the tab and check that both act on the item.
- Close the inventory while hovering a badge. Reopen it and verify that the badge remains correct, the old tooltip is gone and hovering shows one hint. Repeat on a slot with a mastery bar.
- Inspect the same item before and after unlocking it. Its localized EFT description should stay the same. [Patch inventory](PATCHES.md)

## What earns an unlock

Unlocks use EFT template IDs. Catalogue covers weapons, attachments, magazines, armor, removable plates, and wearable equipment such as rigs, backpacks, helmets, headsets, face covers, eyewear, and armbands. Catalogue determines eligibility from the loaded template hierarchy. Ammunition, medical items, food, drinks and grenades use the [supply rules](#supplies). Currency, loose barter goods and quest-only objects remain outside the catalogue.

Both client and server exclude weapon templates with `weapClass` set to `specialWeapon`. In the stock item database this covers the SP-81, all seven handheld flares (including Special Yellow), and the RShG-2. These templates use grenade-launcher and rocket-launcher parents, and the handbook files Special Yellow outside its Special weapons category. Checking the weapon class keeps ordinary grenade launchers eligible. [Client eligibility](../Client/GearClient.Items.cs) · [Server eligibility](../Server/GearDefinitions.cs)

| Source | When the catalogue gains the gear |
| --- | --- |
| Trader or flea purchase | Credit eligible items when the deal delivers them into PMC ownership, including fitted parts and gear packed in a bundle. The first purchase uses EFT’s usual price or barter cost, stock, loyalty, quest gates, and personal limits. This includes Fence. |
| Raid loot | An ordinary ownership scan credits gear present in the PMC inventory, including gear carried between maps if a scan occurs during transit. Scav loot qualifies when transferred to the PMC. |
| PMC ownership | Credit gear that reaches the PMC’s stash, equipment, or owned storage by any route, including a purchase, collected craft, reward, Scav transfer, or direct grant. Scan nested items. On death, only gear actually retained by the PMC qualifies through this rule. |
| Mail | Credit each item tree when its transfer into PMC ownership succeeds. Insurance, quest rewards and gifts use the same rule. With a partial claim, the remaining attachments qualify when collected. |
| Existing profile | On first use, seed from eligible items the PMC owns, including worn gear, items inside cases, and gear on owned racks. A profile wipe starts a new catalogue. |

For ownership checks, start at the PMC’s stash, equipment, sorting table, and player-owned displays such as the weapon rack. Follow the item tree through cases and secure containers to find eligible contents. Trader listings, handbook entries, build previews, and pending mail live outside those roots.

Each newly earned template that requires examination gets an unread entry in the PMC and Scav encyclopedias. This includes eligible standard parts credited with a weapon and receivers the catalogue cannot issue. Existing handbook entries keep their read status. The server records examination with the unlock under the profile save lock. A full catalogue reply carries the earned encyclopedia entries so the client can call EFT’s `Profile.LearnInEncyclopedia` for missing entries before refreshing menus. Automatic examination grants no XP or Intellect points. [Unlock handling](../Server/GearService.cs) · [Client catalogue](../Client/GearClient.cs)

**Verification.** Recover a customized weapon whose standard build includes an unfamiliar part. Open the equipment picker, Modding, and Edit Build after the catalogue refresh. Both the recovered attachment and the earned standard part should be identified. Check the handbook after a profile reload and confirm an unrelated unfamiliar item still requires examination.

### Supplies

Use the same PMC ownership roots and permanent ledger for gear and supplies. Quantities come from one inventory snapshot. Moving the same stack, revisiting the stash or spending rounds between acquisitions cannot build up credit. The initial profile scan, Debug reset and later acquisitions all use the same thresholds. [Discovery](../Server/Discovery.cs) · [Supply tests](../Tests/SupplyTests.cs)

| Type | Unlock requirement |
| --- | --- |
| Ammunition | Own at least the template’s `StackMaxSize` of that exact round. Add loose stacks, rounds in chambers and loaded magazines together. |
| Ammo box | Ignore sealed boxes and their contents during discovery. A box inherits its round’s unlock and handbook examination without a separate ledger entry. A modded box that doesn’t identify one eligible round may keep its gold **+** indefinitely. |
| Medicine, injectors, food and drinks | Own one full item. Absent resource data means factory condition. Fence can record a drink’s remaining uses in `Resource`. A low remaining value or a positive `UnitsConsumed` count makes it partial. Never combine partial uses from multiple copies. |
| Grenade | Own one. |

Right-click empty grid space in the stash, pockets, a rig, backpack or secure container. Hover a handbook category to see unlocked items and click one to spawn a single copy. The menu lists **Medkits**, **Injury treatment**, **Pills**, **Injectors**, **Food**, **Drinks** and **Throwables** in that order, skipping empty categories. EFT localizes each category name using its handbook ID. [Menu](../Client/SupplyMenu.cs)

Catalogue follows the parent IDs in `Handbook.AllNodes` to the first matching category, including through modded subcategories. Golden Star and Vaseline belong to **Injury treatment** alongside bandages, splints and surgical kits. Analgin, Augmentin and ibuprofen belong to **Pills**. If the handbook has no matching category, Catalogue falls back to the item’s template class. On EFT 48982, Sanitar’s two kits lack entries and the alternate vodka has an unnamed category. Their templates put them in **Medkits**, **Injury treatment** and **Drinks**, respectively. [Categories](../Client/SupplyMenu.Choices.cs) · [Tests](../Tests/ClientDecisionTests.cs)

Empty grids omit ammunition. A weapon’s **Spawn ammunition** menu offers three full stacks of a compatible unlocked round in the main stash. For a grid selection, the client converts the right-click to local coordinates using the event camera and the grid’s top-left corner. EFT 48982 spaces cells 63 units apart. Closing or rebinding a grid expires the menu. A submitted request identifies the original container, grid slot and cell, so reusing the view cannot redirect delivery. [Cell lookup](../Client/Supplies.cs) · [Request](../Shared/GearProtocol.cs)

Before targeting a container, the client checks EFT’s template compatibility and active secure-container perk restrictions, including restrictions inherited by nested cases. If either check fails, it shows an error and sends no request. The server checks ownership, locks, grid filters and capacity against the current inventory. Sibling pockets have separate occupancy maps. [Client checks](../Client/Supplies.cs) · [Server validation](../Server/SupplyPlacement.cs)

The server tries the clicked cell as the top-left corner, including rotation. If necessary, it checks other placements in that grid, preferring footprints that cover the click, then the smallest horizontal plus vertical distance to the footprint. Only the selected grid is eligible. A full stash does not block a valid pocket placement. If no placement fits, the player sees **Not enough space in the selected grid.** Rejection leaves the inventory and receipt unchanged. [Placement tests](../Tests/SupplyTests.cs)

On EFT 48982, the category menu supplies the same keys to `AllInteractions` and `SubInteractions`. EFT draws the arrows and calls `CreateSubInteractions` on hover, as it does for **Load ammo**. Supply choices and the weapon ammunition picker use a subclass of `BaseEmptyContextInteractions`, which checks the dynamic rows. `SimpleContextMenu.ShowMenu` rejects `EmptyContextInteractions` because it always reports `HasInteractions` as false. [Menus](../Client/SupplyMenu.cs) · [Contract checks](../Tests/Test-Contracts.ps1)

EFT’s `AddDynamicInteraction` indexes rows by caption. Catalogue inserts each item directly into the dictionary by template ID, adding a mod prefix in the shared **Load ammo** menu. Each interaction keeps its own caption and callback. Identical names appear twice, ordered by template ID. The root popup clears the reusable menus before opening, on close and on failed initialization. [Presentation](../Client/SupplyMenu.Presentation.cs) · [Lifecycle tests](../Tests/SupplyMenuTests.cs)

Supply submenus and **Spawn ammunition** sort the localized labels and fill columns from top to bottom, then left to right. Each column holds at most 12 items. Extra rows go to the leftmost columns, so 13 items split 7/6 and 26 split 9/9/8. The layout uses EFT’s pooled buttons, sizes each column to its captions and scales down oversized menus to fit the screen. EFT measures the resulting width before deciding which side of the category to use. The temporary layout and scale are removed when EFT releases the buttons on redraw or close. [Layout](../Client/SupplyMenu.Layout.cs) · [Column calculations](../Client/SupplyColumns.cs) · [Column tests](../Tests/ClientDecisionTests.cs)

**Load ammo** keeps EFT’s owned choices and adds **Spawn** for compatible unlocked rounds. It fills only the magazine’s remaining capacity. Before each transfer the client checks the magazine’s lock, compatibility and space. It only uses delivered rounds still loose in the main stash that pass EFT’s `ItemUiContext.IsAvailable` check. Locked or moved stacks stay where they are. [Menu](../Client/Ammunition.cs) · [Loading](../Client/Ammunition.Loading.cs)

Equipment and magazine presets use EFT’s shortage counts. A shortage of 85 rounds with a stack limit of 80 creates stacks of 80 and 5. The magazine editor omits unlocked rounds from shopping. Once EFT starts loading, its stock check sees every shortage, even when it reuses the editor’s selection. Both the editor and context menu check a snapshot of the selected magazines. If even one missing round is locked, EFT handles the shortage and Catalogue issues nothing. Otherwise Catalogue issues the missing rounds together before EFT applies the preset. [Equipment](../Client/EquipmentPresets.cs) · [Magazine presets](../Client/MagazinePresets.cs)

**In-game checks.** Unpack a box that crosses the threshold. Check the badge, trader and flea state before and after. Try a partial stack already in the stash and a loaded magazine. Fill an empty magazine with no loose ammo, then try a partly loaded magazine. Apply a mixed preset from both menus, including a locked shortage and a full stash. Verify that a rejected preset leaves no new rounds behind.

Right-click empty cells in each grid. Hover **Food**, **Drinks** and **Medkits** in turn without clicking. Check that each submenu replaces the previous one and that hovering issues nothing. Change the game language and check the category names against the handbook. Test both screen edges with all supplies unlocked. Select an item from the last column and check the grant. Reopen a short submenu and an ordinary item menu to check their original layout. Verify that **Spawn ammunition** uses the same column rule, **Load ammo** keeps EFT’s layout and no supply actions appear in raid.

With both vodka variants unlocked in English, open **Drinks** twice. Check that both identically named rows appear and select each in turn. Scroll down the stash, right-click well past the first free space and spawn a bandage. Check the exact cell. Try a Salewa from the bottom of a two-cell pocket and a Grizzly from the bottom-right of a backpack. Test a perk-restricted secure container and a nested case, an occupied neighbor, a full stash and a grid reopened during delivery. Check the original container after reopening the profile.

## Using unlocked gear in EFT’s menus

| Where | Player interaction |
| --- | --- |
| Inventory and loot tiles | A gold **+** tab marks an eligible missing unlock on the item or its fitted parts. [Visibility and examples](#inventory-tabs-for-gear-still-to-unlock) |
| Equipment slot | Keep all owned choices. Append a **Spawn** row for each catalogue build that fits the slot filter unless the item in that slot matches. EFT’s equip simulation disables blocked previews and supplies the hover reason. Catalogue repeats the simulation on click before requesting a copy. Weapons use their standard build. |
| Modding | Choose an owned part or select an unlocked attachment from the same dropdown to create and fit a free copy. Replacing the fitted part or choosing **NONE** discards it with its contents. A loaded magazine goes to storage with its rounds. A blocked row shows EFT’s conflict on hover. Clicking it creates nothing. |
| Edit Build | Editing, previewing and saving only change the plan. With no body selected, Assemble sends the unlocked receiver and its fitted attachment slots to the server. Each occurrence gets a fresh item ID. SPT places the entire tree in the main stash in one operation. A failed placement issues no items. Opening Edit Build on an owned weapon or explicitly selecting a body uses EFT’s assembler, its available parts and the configured cleanup of displaced attachments. |
| Weapon context menu | Right-click an owned weapon and choose **Spawn spare magazines** to copy the fitted magazine and its unlocked rounds to the main stash. |
| Equipment presets | Standard and custom presets show unlocked gear as available. Equip reuses complete matching items, including their contents. It assembles missing builds from new unlocked bodies and available loose supplies. EFT offers to buy outstanding shortages. |

Modding and Edit Build are available out of raid at every Workbench level, including level zero. The client enables the weapon modification bonus for the item context menu and the Edit Build taskbar button. Building and upgrading the Workbench still governs its crafts.

Copies are free and start at factory condition. The server reads `spawnedGearFoundInRaid` at startup (default `false`) and sets it directly for grid supplies. For ordinary stash grants, SPT sets the flag on the new root and each fitted part and omits it for ammunition. Gear reused from inventory retains its status. [Server settings](../Server/settings.json) · [Batch placement](../Server/SpawnBatch.cs)

The server prefers a usable SPT default preset, then a complete trader build for the same receiver, then a bare receiver if it has all vital parts. Each weapon has one standard build, and its eligible fitted parts unlock with the weapon. Magazines and chambers start empty. Packs and rigs start with empty grids.

Quick equip supplies the integral inserts in locked armor slots. Removable plates unlock individually. Their slots start empty even when the template specifies a default plate and the PMC has unlocked it. Players can fit plates in Modding or include them in an equipment preset. [Armor recipes](../Server/GearDefinitions.cs) · [Armor and rig tests](../Tests/ProgressionTests.cs)

Catalogue writes `upd.Repairable` only for parts with positive template `MaxDurability`. The PACA carrier declares zero and EFT warns if the carrier receives repair data. Its four integral panels each start at their own maximum durability. [Item creation](../Server/GearDefinitions.cs) · [PACA spawn test](../Tests/ProgressionTests.cs)

New gear for equipping or installation first enters the main stash, so even a one-click equip needs free stash space. If there is too little room for the request, show **Not enough stash space** and create zero items. If the item is created but the subsequent equip or install fails, leave the copy in the stash and tell the player where it is. A later equipment preset can reuse a copy that matches its entry.

### When a catalogue choice appears

| View | What hides a duplicate |
| --- | --- |
| Equipment picker | A matching item in the selected slot, even when EFT omits it from the list. Owned choices come first. A stash copy can stay available for a hand-in. |
| Live Modding | A matching item in the selected slot or a loose spare in a stash grid. A copy fitted elsewhere leaves the catalogue option available under its usual name. |
| Live Modding, magazines and cylinders | Always offer an empty copy of an unlocked model alongside EFT’s rows. |
| Live Modding, removable plates | Match both current and maximum durability. A damaged or worn plate leaves the fresh option available. |
| Edit Build | A matching template in the fitted slot or the plan dropdown. |

The [equipment picker and Modding](../Client/Selectors.cs) use the [item tree matcher](../Client/PresetItems.cs) described below. The equipment picker and equipment presets ignore condition. All three ignore Found in Raid status.

EFT uses the picker's tag panel for an item's named, colored tag. Catalogue keeps the panel in its native draw order so the item name draws in front wherever the two overlap. In both grid and list views, the full-size **Spawn** tag sits one UI unit inside the upper-left corner. Catalogue saves the original layout once across repeated refreshes. It restores that layout when EFT disposes the item context or reuses the row for an owned item. [Equipment picker patch](../Client/Selectors.cs)

With an armored rig that blocks body armor equipped, check the body armor picker in grid and list views. Hovering a **Spawn** row should show the conflict, and clicking it should leave the stash count unchanged. Remove the rig and select the same armor to equip one copy.

**Manual checks**

- Equip a spawned headset, stash it and spawn another. An owned row moves the physical copy. The equipped headset hides its duplicate.
- Compare a bare M4A1 upper with one carrying attachments. Only a matching bare upper should hide the bare catalogue entry. Repeat with a bare mount and one carrying an optic.
- With `restoreUnlockedItems` disabled, compare a damaged plate, a plate repaired to reduced maximum durability and a fresh plate. Only a fresh fitted or loose copy should hide the fresh entry.
- Check that loaded and empty spare magazines remain available alongside one empty catalogue copy, even with an empty magazine fitted.

Edit Build uses EFT’s trader list to distinguish a green card from a red cart once Catalogue finds a shortage. EFT checks trader listings before ownership, so its green card can appear on a loose stash part. For a fresh standalone weapon, unlocks alone determine which attachments can be supplied. For an owned weapon, Catalogue counts the selected receiver’s fitted parts and usable loose stash copies in assembly order. A spare must have a grid address and pass EFT’s item eligibility check. Each physical copy covers one occurrence. A dropdown alternative replaces the current slot and its children for this count, reserving copies needed elsewhere in the proposed build. An unlock covers any remaining copies. Catalogue refreshes the visible availability icons when the open editor receives a catalogue update. [Row binding](../Client/EditBuildCarts.cs) · [Assembly supply count](../Client/BuildSupplies.cs)

### Chamber handling in gear comparisons

[PresetItems.SameBuild](../Client/PresetItems.cs) compares templates, quantities, fitted slots, grid contents and magazine load order recursively. For each `IWeapon.Chambers` slot, including a fitted launcher, an empty preview chamber accepts any chambered round. A specified round must match. The exception leaves magazine and cylinder checks intact. [Equipping a match](../Client/PresetItems.Patches.cs) moves the physical item with its round.

**Verification.** Put a chambered standard rifle in the stash and open an empty weapon slot. Expect both the owned rifle and its **Spawn** standard build. Equip the owned rifle and reopen that slot to check that the chambered round still allows the equipped build to hide its preview. In live Modding, a chambered stash launcher covers its empty-chamber preview. Equip an otherwise identical empty-chamber preset twice and verify the same rifle and round IDs survive both times without a grant. Save a preset with a specific round and test a matching round, an empty chamber and a different round. Only the matching round satisfies that chamber. Repeat with an extra round in a magazine or cylinder to verify it still prevents a complete match. [Preset matching](../Client/PresetItems.cs)

### Switching equipment presets

The [search and transfer hooks](../Client/PresetItems.Patches.cs) check each preset entry against the loaded catalogue’s enabled families. EFT handles disabled entries, including refitting a differently configured weapon when `gear` is off. Enabled supplies can still fill shortages in the same loadout. With all categories off, EFT handles the entire preset. [Preset tests](../Tests/EquipmentPresetTests.cs)

If the PMC has unlocked the Mosin Infantry, **Sharpshooter** shows the rifle as available even with no copy in the stash. Missing locked ammunition still shows its outstanding quantity. The item tooltips, Equipment and Containers tabs, and Equip icon all reflect the shortages the PMC must acquire. The first non-storage preview binds catalogue updates for that visit. A revision change redraws the visible preset, including newly available gear and shortages exposed by a reset, and restores the selected tab. During Equip, EFT locks input until it finishes the moves, empties the sorting table and closes the screen. A catalogue reply during that interval updates the cache and leaves the running loadout alone. Only clicking **Equip** can issue gear. Mannequin storage presets continue to show what the mannequin can transfer.

The Unheard USEC starting Mossberg 590A1 has a SpeedFeed short handguard and a polymer stock. **Shotgunner** calls for a Magpul MOE forestock and an SGA stock. EFT ordinarily refits the starting gun and leaves its original parts loose. With Catalogue, both factory parts stay on the starting gun. If the PMC owns a complete Shotgunner Mossberg, Equip moves it as one item. Otherwise, Equip requests an unlocked bare receiver and builds a separate shotgun.

The same rule applies to helmets, armored rigs, backpacks, magazines, and their contents. Compare template IDs in fitted slots, grid positions and rotations, and the order and quantity of magazine rounds. An empty preset chamber accepts an owned round. A preset specifying ammunition requires that type in the chamber. Durability, remaining uses, and Found in Raid status stay with the physical copy. A matching item moves intact. Gear with a different configuration keeps its parts and contents. Loose items on the sorting table, in the stash or inside storage cases in either location can supply a new build, including ammunition from a larger stack.

Preview and Equip use the same item search. When supplies are missing, Equip groups the unlocked shortages into one stash grant. Each new body goes to its corresponding preset entry, including when two entries use the same template. Locked ammunition, consumables and gear go through EFT’s missing-items window before issuance. If the player chooses to equip what is available, only builds with a complete set of supplies receive new items.

**Missing-items window lifetime.** EFT keeps the last two button handlers on the reusable window after closing it. [Equipment presets](../Client/EquipmentPresets.cs) and [weapon assembly](../Client/BuildAssembly.cs) use a separate [callback holder](../Client/MissingItemsPrompt.cs) for each prompt. The window context’s close event releases both actions, including references to the inventory, build, screen and shopping list. An old close event cannot cancel a newer prompt. EFT can keep the empty holder until it replaces the handlers.

**Verification.** Open shortages for different equipment and weapon builds. Try cancel, buy and equip available, including immediately reopening the prompt. Each button should act on the current build only. After closing and collecting, check that preset and assembly callbacks from the previous prompt no longer retain the old inventory.

**Round-trip check.** Start with one factory Mossberg and enough loose shells for Shotgunner. Equip Shotgunner, switch to the factory loadout, and switch back. The two receiver IDs and their fitted parts should survive every switch, with zero loose factory parts or additional grants on the return trip. Repeat with two rigs of the same model carrying different plates or magazines. Each rig should keep its original contents.

### Inspect descriptions

Inspect displays EFT’s localized description. The catalogue indicator lives on the inventory tile. [Unlock tab](../Client/ItemUnlockTab.cs)


### Spawn spare magazines

Offer **Spawn spare magazines** out of raid on a PMC-owned weapon with an unlocked, detachable magazine fitted. A 1×1 magazine gives three copies, a 1×2 or 1×3 gives two, and any other shape, including 2×2, gives one. Rotation preserves the count. All copies go into the main stash whether the weapon is equipped or stored.

On EFT build 48982, `ItemUiContext.GetItemContextInteractions` inlines the ordinary inventory menu constructor and calls `BaseInventoryItemContextInteractions` directly. Catalogue adds the action after the base constructor finishes and checks the native menu type because the matching screen also uses that constructor.

On click, the client checks that the same physical magazine is still fitted. The server skips locked rounds and renumbers the remaining stacks from zero within each declared cartridge slot, including custom slot names. Physical cylinder chambers retain their slot IDs. The copies keep the order and quantity of each unlocked stack. Empty magazines and magazines containing only locked rounds give empty spares. The original magazine stays intact. Once the client finds the copies in the stash, it shows the confirmed count in an EFT message such as **Spawned 2 spare magazines in your stash.** [Magazine action](../Client/SpareMagazines.cs) · [Server batch](../Server/SpawnBatch.cs)

## Trader purchase controls

On the **Buy** tab of any trader other than Fence, check the actual item the trader delivers for each cash or barter offer. Show **NLCKD** and disable **Deal** only when the root is in the PMC’s spawnable catalogue and every eligible fitted part is individually unlocked. Use the same occupied slots and eligibility rules as the **+** tab. A nested optic or removable plate can keep an offer purchasable. Packed cargo, ammunition, integral inserts and barter payment do not affect this check. The player can select and inspect any offer. Fence uses EFT’s prices and purchase controls.

If the optic is the only missing unlock on a scoped rifle, the player pays the full listed price or barter cost for the build. Buying it credits the delivered receiver, its eligible fitted parts, and the eligible parts of its standard build. A separate offer for just that receiver also shows **NLCKD** if the PMC can spawn the weapon’s standard build. When the chosen build is a functional bare weapon, the grant delivers the bare receiver. An earned receiver classed as an attachment can be issued as a loose part and gets the same label.

A weapon body that lacks a vital part when bare needs a usable default preset or a complete trader build to spawn. If neither exists, the profile still records the unlock. The server omits the body from the issuable catalogue, so the Buy tab offers it on ordinary terms.

| Trader gives you | You give the trader | Buy tab |
| --- | --- | --- |
| An unlocked rig | Roubles | **NLCKD**. Deal disabled. |
| The same unlocked rig | Two medkits | **NLCKD**. Deal disabled. |
| A still-locked medkit | An unlocked rig | Shows the rig requirement. The player can hand it over to receive the medkit. |

An unlocked magazine sold with rounds also shows **NLCKD**. Its free copy comes empty. Loose rounds and boxes remain purchasable until the corresponding round unlocks.

### Trader purchase hooks

1. At `TraderDealScreen.Show`, bind the inventory and watch catalogue updates for all traders, including Fence. Scope purchase guards to non-Fence traders with buy protection enabled. Allow browsing during the first read and wait for it before accepting a deal. If it fails, allow a fresh purchase at the displayed price. A later refresh failure can use this PMC’s last successful catalogue.
2. Apply the **NLCKD** label in `TradingItemView.SetPrice` for trader stock in Buy mode. On `GearClient.Updated`, repaint the visible stock. Restore the native price whenever EFT rebinds a cell, including when switching to Fence or the Sell tab. Hovering a marked offer shows **Already unlocked** on the first line and **Spawn it from equipment or modding screens** on the second. EFT opens the tooltip first. Catalogue then edits the visible tooltip text and clears the blocked price. Other offers use their usual hover text. [Trader tooltip](../Client/TraderPurchases.cs)
3. The player can select any offer, including one marked **NLCKD**. A catalogue update leaves the selected offer in place. After EFT calculates affordability, Catalogue disables **Deal** for a marked selection or an offer awaiting a relevant read. A marked selection shows the same hover text as the offer. Recheck the offer at Deal validation, at the start of the screen’s currency exchange, and immediately before the active assortment submits a purchase.
4. A successful inventory addition that could earn gear starts a fresh catalogue read, even if an earlier read began before delivery. Once the first snapshot is available, only offers whose root template is covered wait for a refresh. The Buy tab repaints newly unlocked offers when the read finishes. [Catalogue refresh](../Client/GearClient.cs) · [Purchase guards](../Client/TraderPurchases.cs)

EFT handles approval, repeated clicks, and completion. A refused conversion ends the click before purchase. A refused purchase skips the wishlist notification. If the player switches to another eligible offer or quantity during approval, EFT can use the original conversion quote and purchase the new selection. A purchase refused after conversion leaves the currency already exchanged. Closing the screen or leaving Buy mode ends the mod’s purchase restrictions for that screen.

### Trader acceptance checks

- Compare three offers for one earned receiver. Its standard build and an alternate build with every part unlocked show **NLCKD**. A third build with a mounted optic the PMC has yet to unlock keeps its listed price. Buy it and check that offers whose last missing part was that optic now show **NLCKD**. Repeat with a barter for an armored rig with a plate the PMC has yet to unlock. A failed deal that delivers nothing leaves the item at its usual price.
- Check a stripped offer for a spawnable weapon, a functional bare weapon and an unlocked receiver attachment. Each should show **NLCKD** when all its eligible fitted parts are unlocked. Verify EFT’s usual purchase flow for a weapon body without a usable build.
- Exercise both directions of the rig barter above. A blocked rig offer consumes zero medkits. Buying a still-locked medkit with a rig consumes the payment and delivers the medkit. Repeat the unlocked-offer check with armor and a loaded magazine.
- Select a priced item and then an unlocked item. The unlocked offer stays selected, inspection works, and **Deal** is disabled. If the selected item unlocks during currency approval, accepting the dialog should spend nothing.
- Switch from a regular trader to Fence and buy an already-unlocked item at Fence’s price. Switch back, check the label after a restock, and sell loose ammunition to a trader who buys it at the quoted price.

## Flea purchase controls

The [flea switch](../Client/Settings.cs) applies to every seller on the flea, including traders and Fence. Direct trader purchases use the [trader rules](#trader-purchase-controls). Both screens [check the offered item and its fitted parts](../Client/GearClient.Items.cs) for cash and barter. With flea protection off, EFT handles purchases and the **+** badge still shows missing unlocks. [Flea purchase guards](../Client/FleaPurchases.cs)

| Flea offer | Result |
| --- | --- |
| A rifle the PMC cannot yet spawn, with familiar parts | Allow at the listed price. |
| A spawnable rifle with a still-locked optic on an unlocked mount | Allow the whole rifle at the listed price. |
| The same rifle with an already-unlocked optic | Block purchase and show **NLCKD**. |
| A spawnable rig with a still-locked magazine packed inside | Block purchase. A still-locked plate fitted to the rig would allow it. |
| Loose ammo, a box or a medkit, including a barter paid with unlocked gear | Allow while locked. Block once the round or medical item unlocks. |

Keep restricted offers visible and inspectable, with their price or barter requirements visible. Disable the purchase control and label it **NLCKD**. On hover, show **Already unlocked** on the first line and **Spawn it from equipment or modding screens** on the second. Preserve EFT’s existing availability checks for permitted offers. Refresh visible rows on catalogue changes. Keep the button wrapper and its original caption together while the button is marked. Restore it when the row becomes eligible again or the screen closes.

Enforce the setting locally. Recheck the current setting and the exact offers at final confirmation, before spending currency or handing over barter items. For a multi-offer purchase, identify any blocked offer and decline the whole confirmation so the player can revise it. EFT’s normal quantities and pack sizes apply to allowed offers. SPT continues to process direct submissions and record gear delivered to the PMC.

Reuse the active PMC’s catalogue. Allow browsing during the initial read and hold purchase confirmation until it completes. If the first read fails, allow the normal deal. If a later read fails, use the last successful snapshot for that PMC. During a refresh, check each offer’s root template. A purchase containing any covered offer waits as a whole. Purchases entirely outside the catalogue proceed immediately. [Purchase checks](../Client/GearClient.Items.cs) · [Catalogue refresh](../Client/GearClient.cs)

### Flea purchase acceptance checks

- Find the same spawnable rifle with the same still-locked optic listed by a simulated seller and a trader on the flea. Both offers should allow purchase. Buy from the simulated seller and verify one charge and one delivery. Once the catalogue refreshes, matching offers from both seller types should be restricted. A rifle with another missing part stays purchasable. A failed purchase earns nothing.
- Exercise the cases in the table for cash and barter. Try a mixed multi-offer confirmation and verify that it consumes no payment and delivers no items. Retry with only permitted offers.
- Set the trader and flea switches to opposite values in both combinations and check the same trader item through both screens. Check direct Fence purchases separately. Toggle the flea setting or unlock the item while confirmation is open and verify the final decision uses the current state.
- Check an initial read failure, a delayed post-purchase refresh, and a switch to another PMC. Scroll a blocked row offscreen and reuse it for locked ammo to verify EFT restores the purchase control. Verify direct SPT purchases still follow native rules.

## PMC sale restrictions

Trader sales and flea listings have independent F12 switches under **Trading**. Each enabled switch covers every template in the PMC’s issuable catalogue. Every physical copy receives the same treatment, including Found in Raid gear. A receiver without an issuable build can be sold when its fitted parts and contents also pass. [Client sale checks](../Client/GearSales.cs)

This covers firearms, melee weapons, attachments, magazines, armor, removable plates and wearable equipment. Unlocked supplies and their corresponding ammo boxes receive the same protection. Special weapons, built-in inserts, quest-only items and barter goods keep their usual sale rules.

| Where the player sells | Default sale behavior |
| --- | --- |
| Trader **Sell** tab | All traders, including Fence, decline covered gear. A blocked item has no sell quote and cannot be staged through drag, quick-sell or multiselect. |
| Flea **Add Offer** | Prevent selecting covered gear for a player listing, whether it is offered singly, in a batch or as a pack, for currency or barter. Purchases from traders and simulated sellers follow the separate flea purchase setting. |
| Post-raid Scav **Sell All** | Fence buys the remaining Scav loadout at the normal quote, including weapons and equipment. Gear transferred to the PMC stash follows the PMC sale rule if the player later tries to sell it. |

For a PMC sale, check each offered item and everything that would go with it, including fitted parts and nested cargo. A magazine inside an otherwise saleable case blocks the sale until the PMC removes it. Reject a mixed submission as one sale so the player can remove the restricted item and retry. On the **Buy** tab an unlocked rig can pay for a medkit the PMC has yet to unlock. Quest hand-ins can also accept covered gear.

### Sale enforcement

- **Client checks.** The client returns an empty trader quote for a restricted tree. The flea checks selection eligibility and the final offer. A catalogue read supplies which models the PMC can issue. [Client sale checks](../Client/GearSales.cs)
- **Direct submissions.** SPT handles requests that reach the server. Each local sale preference applies in its respective EFT screen.
- **Scav payout.** The transfer screen uses `Trader.GetItemPriceOnScavSell` and can also call `Assortment.PrepareToSell` while submitting the loadout. Allow this path for the whole loadout. SPT already routes `SellAllFromSavage` to its separate Fence payout handler. [Scav payout tests](../Tests/SaleTests.cs)
- **Existing flea offers.** Apply the restriction when adding a new offer. SPT handles pending listings, including purchases, renewals, cancellation and expiry.

### Sale acceptance checks

- With trader protection on and flea listing protection off, a spawnable magazine gets no trader quote and can be selected for an otherwise valid listing. Reverse the switches and verify the opposite result. Enable the corresponding protection after staging and check that confirmation rejects the sale.

- Try a free magazine and a looted Found in Raid magazine at a regular trader, Fence and the flea, including with the flea’s Found in Raid requirement disabled. Check an unissuable receiver with a test profile. Check a locked ammunition sale and a still-locked medkit listing at their normal price and fee.
- Stage a mixed trader batch or flea pack with an unlocked magazine inside a case. Confirmation must preserve the items and cash. Unpack the case and retry. Submit the same gear directly to SPT and verify its native handlers receive the request.
- After a successful Scav run, sell a rifle and its attachments with **Sell All** and verify Fence mails the full normal payout. Repeat with a partial transfer. Gear kept by the PMC must be refused at Fence’s regular Sell tab and on the flea. Only gear transferred to the PMC earns unlocks.

## Server and client design

The server owns unlocks and item creation. The [client plugin](../Client/Plugin.cs) requires SPT Core and Custom. It registers injected types before enabling patches. Core supplies Unity’s synchronization context for managed continuations.

- **Screen lifetime.** The equipment picker and Modding capture the current visit’s cancellation token. Closing the window invalidates the visit even if EFT immediately reuses the window and slot. The client rechecks the session and inventory controller before submission and when resolving issued IDs. After acknowledgement it compares the native identities of the slot, occupant and owner. [Selectors](../Client/Selectors.cs) · [Spawn transport](../Client/GearClient.cs) · [Native identity](../Client/NativeIdentity.cs)
- **Cleanup.** Profile and screen hooks use `AddDisposable(destroy: ...)` to select the action overload. The [contract checks](../Tests/Test-Contracts.ps1) reject calls compiled as `AddDisposable<System.Action>`.
- **Badge pooling.** Each [badge](../Client/ItemUnlockTab.cs) reuses its placement and hover callbacks. On disable it cancels pending canvas work, ends hover and releases the UI context. The view and child survive until destruction because EFT can show the panel again without calling `UpdateInfo`. Reusable empty IL2CPP nullable values let EFT choose the tooltip offset and width.

### Concrete IL2CPP callers

- **Equipped gear.** On EFT 48982, Modding and Edit Build share a menu check. After checking Workbench access, EFT reports `You can't edit equipped armor` for armor holders, including armored helmets, and `You can't edit equipped weapon` for other equipped items. Modding accepts either key. Edit Build requires the weapon key and a weapon. The current PMC must have the item directly equipped outside a raid, with both the item and its equipment slot unlocked. EFT keeps its slot checks for armor and helmets. [Menu rules](../Client/EquippedGear.cs) · [Hooks](../Client/EquippedGear.Patches.cs)
- **Weapon slots.** Inspect reports editable vital slots on an equipped weapon as `RaidLock` even outside raids. The Inspect and Modding hooks apply only to unlocked slots on an editable weapon. Inspect keeps the part name and clears the lock tooltip. Edit Build receives the original weapon and a separate preview. EFT retains that original as the assembly body. Standalone Builds keeps its usual receiver list. [Weapon slot hooks](../Client/EquippedGear.Patches.cs) · [Assembly](../Client/BuildAssembly.cs)

- **Insurance eligibility.** EFT 48982 inlines `ItemTypeAvailableForInsurance(Item)` into `IsInteractive`. Catalogue checks the button and F12 switch at the caller. Other mods calling the raw `Item` helper directly get EFT’s own answer. The wrapped `InsuredItem` overload has native callers and keeps its own check. [Insurance patches](../Client/Insurance.cs)
- **Workbench taskbar.** `InitBonusController` inlines `BonusChangedHandler` and calls the patched `HasBonus(UnlockWeaponModification)` to set the initial **Builds** button state. A postfix subscribes after EFT’s handler. If a later event removes the bonus while early access is enabled out of raid, Catalogue asks EFT’s handler to re-enable the button and update its tooltip. The taskbar disposes both subscriptions when it rebinds. [Workbench hooks](../Client/WorkbenchAccess.cs) · [Native call-site checks](../Tests/Test-Contracts.ps1)
- **Edit Build slots.** Edit Build and live Modding inherit `CreateModSlotViews` from the generic `ItemObserveScreen`. Harmony rejected the inherited lookup and patching the declaring type would intercept both editors. Catalogue scopes each draw to the concrete `WeaponPreview` completion method that invokes `onFinished`, or to `DropDownMenu.Show`. The first eligible row creates a supply count after resolving the native Edit Build screen from its selection context. Each row checks the editor and slot, and the finalizer restores the enclosing draw. [Edit Build hooks](../Client/EditBuildCarts.cs)

### Why the catalogue lives in the profile

The server stores `net.liquidwarp.catalogue` in `SptProfile.SptData` extension data. It includes the schema version, earned template IDs, revision and latest spawn and cleanup receipts. Backups, restores and wipes keep inventory and unlocks together. The server retains IDs for missing templates in case they return.

### Discovering and issuing gear

1. **Discover ownership.** On a profile read, hold the inventory gate through discovery and SPT’s synchronous profile clone. Release it in the finalizer even if cloning throws. Check ownership before each inventory action and after each success. This catches direct grants discarded in the same batch and mail transfers that reuse IDs. The preliminary scan and the ownership walk share the same quantity and condition checks. Only the ownership walk can grant an unlock. [Profile tests](../Tests/ProfileLoadTests.cs) · [Inventory hooks](../Server/Lifecycle.cs)
2. **Refresh the client.** Reconnect loads the full catalogue and latest spawn receipt. Later reads send the cached revision. Both `ReadCatalogue` and `ReadReceipts` wait for the profile gate, retry pending saves and check restored weapon unlocks for new standard parts. Only the catalogue read scans inventory. [Routes](../Server/Routers.cs) · [Gear service](../Server/GearService.cs)
3. **Validate the request.** Out of raid, recheck the snapshot before submitting. If a reset removed a selection, cancel the whole request. Group copies by template ID in ordinal order. For ammo the quantity counts rounds, with one receipt root per loose stack. The server checks supply unlocks, including the source magazine and rounds for loaded spares. Ordinary equipment grants still trust the client’s unlock decision. Standalone assembly checks the saved unlocks and slot compatibility for the requested build. [Submission](../Shared/SpawnSession.cs) · [Wire format](../Shared/GearProtocol.cs)
4. **Stage the batch.** `CatalogueSpawn` and `CatalogueAssemble` both use [SpawnBatch.Stage](../Server/SpawnBatch.cs). Presets use `bareWeapon` for bare receivers. Standalone assembly supplies ordered template, parent and slot data in `buildParts`. The server creates fresh IDs, remaps parent links and adds [locked integral inserts](../Server/GearDefinitions.cs). A single consumable or throwable with a `target` must fit in that grid. Only requests without a target use the ordinary stash placement helper. A failure leaves the entire batch unissued.
5. **Save and acknowledge.** Save the ordered receipt and inventory together under the PMC’s inventory gate. Return SPT’s `ProfileChanges` delta. The [client](../Client/GearClient.cs) parses the shared command into a native `JObject` and uses `SendOperationRightNow` because a queued callback can precede transmission. Once EFT applies the delta, read `/catalogue/receipt` and resolve the issued root IDs in the main stash and, for a grid request, equipped gear. The requested grid and cell participate in receipt matching.
6. **Recover lost replies.** An identical sequence and payload return the original receipt without issuing anything. Reject older or conflicting requests. If the result is uncertain, read the receipt before retrying. An advanced sequence stops the retry. If items are missing, prompt the player to reopen the profile. Only acknowledged items can enter equip, install or assembly operations.

### Selector hooks

- **Equipment.** During `EquipItemWindow.RefreshItemViews`, append previews to `ItemManipulator.GetItemsForAddress` before grid layout, only for the drawing window’s address and inventory controller. `ItemSelectedHandler` handles clicks. [Picker patches](../Client/Selectors.cs)
- **Modding.** On EFT 48982, hover and click inline the dropdown helpers and call the virtual `WeaponModdingManipulation.Select` override. Simulate with a preview, then fit the issued stash item. Moving a preview from its synthetic `HideoutProduction` owner causes inventory error 228 when the queue flushes. [Selector patches](../Client/Selectors.cs)
- **Edit Build.** `GetMissingBuildItems` and `TryToAssembleBuild` handle shortages and assembly. [Build hooks](../Client/BuildAssembly.cs)

## Weapon builds and selector behavior

### Weapon recipes from trader offers

For any weapon missing a usable default, use the simplest complete build a non-Fence trader sells. Consider cash and barter offers in the baseline trader assortments. Match the offer's root to the exact receiver template and follow its fitted slots. Keep eligible mounted attachments, including an empty magazine if one is fitted. Omit ammunition, loose contents, barter ingredients, and merchant stock or condition data. Reject a candidate if the resulting tree is malformed, incompatible, or missing a vital part.

Rank the valid builds by **fewest fitted parts**, then **lowest listed trader loyalty level** (unspecified levels sort last). Break any remaining tie by comparing the sorted pairs of full slot path and template ID in ordinal order. This gives identical builds the same result regardless of offer IDs or load order. Cache the winner for the loaded content set so a restock or price change does not reroll it. If neither a complete offer nor a functional bare receiver exists, keep the receiver unlock and omit the standard-copy option.

Before the first restock, the server puts the selected weapon builds in one in-memory recipe cache shared by all PMCs. The full catalogue carries each earned, issuable weapon's template IDs, parent indices, and slots. The picker creates detached EFT items from that tree. The grant uses the same recipe with fresh inventory IDs. This also covers usable bare weapons and published defaults. A player who acquires the receiver by any qualifying route earns the standard build and its eligible fitted parts immediately. The full catalogue read credits missing standard parts for previously earned receivers, including receivers the player no longer owns.

The recipe tests compare the preview recipe with the issued tree and check that changing offer IDs or row order preserves the selected build. [Weapon recipe tests](../Tests/WeaponRecipeTests.cs)

### Receiver selection and attachment swaps

With an unlocked receiver and no body selected, Catalogue enables Assemble and skips the automatic body picker. If attachments are locked, the missing-items window lets the player search the flea or continue with available parts. Continuing omits locked parts and their children. If that leaves only the receiver while parts are missing, the client stops. The server checks slot compatibility but allows a standalone plan to omit vital parts. [Standalone plan](../Client/StandaloneBuild.cs) · [Validation](../Server/WeaponRecipes.cs)

Explicit body selection opens EFT’s picker. Opening Edit Build on an owned weapon selects that receiver. [BuildSupplies](../Client/BuildSupplies.cs) accounts for fitted and loose copies. [GroupMissingParts](../Shared/GearProtocol.cs) groups the remaining shortages by template in ordinal order. When the client issues missing parts, it refreshes the screen’s player-item list, calls `UpdateManipulationItems()` and checks shortages again. If none remain, it calls `PerformAssemble()`. Remaining locked parts open EFT’s missing-items window. An unlocked part that EFT still cannot use stops assembly with a warning.

[AssembleStandalone and AssembleOwned](../Client/BuildAssembly.cs) share the same busy flag. Both recheck the screen lifetime, selected receiver, plan identity and plan hash before continuing after a catalogue read or a missing-items prompt.

**Verification.** Open an unlocked weapon preset from the bottom menu with no matching weapon, then repeat with a matching stash weapon carrying a distinctive optic. Opening the plan should create nothing. In each case, click **Assemble** once and check that the preset uses a new receiver ID and that any pre-existing weapon keeps its fittings. Repeat with only a shallow gap for the bare AK-74N near the top of the stash and a larger opening farther down. The new rifle should arrive with its 6L20 already fitted, even if the completed weapon fills the last opening. Check that loose copies of its attachments keep their original IDs and positions. Fill that opening and verify that neither a receiver nor loose parts appear on a failed click. Open **Edit Build** on the existing copy and check that assembling changes that receiver. [Stash placement fixtures](../Tests/ProgressionTests.cs) · [Owned weapon assembly](../Client/BuildAssembly.cs)

Live Modding handles replacements in the dropdown’s availability check and click handler. Empty-slot installs and removals that stow the part use EFT’s selector. If either item has lost its inventory address, hover and click report the stale row before EFT reads its parent. [Live Modding patches](../Client/Selectors.cs)

In live Modding, catalogue previews run EFT’s move or swap simulation for both hover and click. A failed simulation returns the same error as an owned attachment. Only a successful click requests a part. After acknowledgement the client verifies the screen’s selector, displayed item, slot parent and previous occupant. If any check fails, [the selection helper](../Shared/SpawnSession.cs) leaves the new part in the stash. When all checks pass, the client calls `Select(item, slot, simulate: false, out _)` with the issued stash item and refreshes the weapon on success.

For a loaded magazine or with automatic discard disabled, live Modding simulates a swap directly into the main stash. It can use the cell freed by the incoming part in that grid. If the displaced part cannot fit, the swap fails and the original stays fitted. When the displaced part is due for discard, the client first tries the sorting table. If the table has no usable space, it tries a stash cell or the incoming part’s grid position. Once EFT completes the swap locally, the client queues a normal discard of the displaced tree if it is still at that address. Locked contents block the replacement. Choosing **NONE** simulates a discard directly from the slot and submits it on a successful click. This needs no free storage space. A loaded magazine or a disabled discard setting uses EFT’s ordinary move to storage.

At the start of `WeaponAssembler.Assemble`, Catalogue records the selected weapon’s fitted attachments by physical copy and excludes loaded magazines and cylinders. EFT needs its usual space to place the parts. Only a successful result triggers cleanup. Before each discard, Catalogue checks that the original part is loose in the main stash, its tree contains only recorded parts, and it has no locks or loaded magazines. This preserves a refitted optic, a child stripped from an incoming mount, and unrelated sorting-table items EFT returns to the stash. A cylinder that started loaded survives even if EFT stows its rounds separately. [Build assembly](../Client/BuildAssembly.cs)

Test an owned and an unlocked replacement on a weapon, helmet and plate carrier. Hovering and blocked clicks preserve both items. Swap out a magazine with one round and confirm that the same magazine and round are in the stash after reopening the profile. Repeat with an empty magazine and a mount with an optic and confirm that both displaced trees are gone. Repeat by choosing **NONE** for each fitted part. Disable automatic discard and confirm that **NONE** stows the mount with its optic. Try an owned replacement with a full stash. A catalogue grant still needs stash space for the new part. Closing the screen before acknowledgement leaves any issued part in the stash.

**Check Assemble** with a build that drops a mount and refits its optic. The optic should move to the new mount. The old mount and an empty removed magazine should disappear with automatic discard on and stay in storage with it off. In both cases, keep parts stripped from an incoming mount and unrelated items returned from the sorting table. Try a full stash, verify that placement fails, then free space and retry. Account for the magazine and all rounds when removing a loaded cylinder.

### Attachment previews

Each catalogue preview has a detached EFT item controller and address. EFT binds that owner to the native item view, which handles hover and Ctrl comparison. [Preview construction](../Client/PreviewRows.Factory.cs)

The `DropDownMenu.Show` postfix checks the editor type to distinguish Modding from Edit Build. It reads EFT’s `_itemsCollection`, so an empty owned list still admits compatible catalogue previews. When unlocks change, it leaves the open dropdown in place until the player opens it again. [Dropdown integration](../Client/Selectors.cs)

Modding and Edit Build read the catalogue when the editor opens. Inventory deliveries and catalogue commands can update it during a visit. The next slot opening uses the updated cache. Reopening the editor also picks up newly acquired gear.

Unlock a compatible part while a slot is open. Reopen the slot and verify that the new part appears once. Browsing the choices should issue no items.

### Picker rows

The equipment picker enumerates owned choices first. When a catalogue row is the only choice, the final picker refresh hides EFT’s empty-list message and labels the row **Spawn**. [Owned and catalogue rows](../Client/PreviewRows.cs) · [Picker tag](../Client/Selectors.cs)

Catalogue skips missing root templates silently and logs exceptions during preview creation. In either case it caches the failed preview until the cache resets. Other choices remain available. [Preview cache](../Client/PreviewRows.Factory.cs)

## Verification

Run [`./build.ps1 -Test`](../build.ps1) from the repository root. [NUnit](../Tests/Catalogue.Tests.csproj) uses the installed SPT data and temporary profiles to exercise stock inventory, trade and save handlers. Client tests simulate delayed, lost and rejected acknowledgements. [Binding tests](../Tests/ClientPatchTests.cs) resolve the [patch inventory](PATCHES.md) against generated wrappers. [Contract checks](../Tests/Test-Contracts.ps1) inspect compiled hooks and native calls. Recheck the native caller before changing expected instructions.

The scenarios below combine offline assertions with manual checks in the game.

| Coverage | Assertions |
| --- | --- |
| Trader purchases | Trader stock and loyalty changes alone grant no unlocks, including at Fence. A failed purchase earns nothing. Buying a rig credits the rig and its packed magazine, charges the price once, and leaves other stock unearned. After the purchase, an open Buy tab waits for a fresh catalogue before accepting another deal. |
| Acquisition | Check retained PMC equipment, Scav transfers, nested gear, crafts, partial mail claims and a claim followed by a discard in one request. |
| Supply transactions | [Supply tests](../Tests/SupplyTests.cs) check quantities across ownership roots, in-place stack changes, full-use thresholds, atomic placement, loaded spare retries and mixed loads during cleanup. [Inventory tests](../Tests/InventoryRestorationTests.cs) check that a batch refills only the affected copies. |
| Supply actions | [Client tests](../Tests/SupplyActionTests.cs) check menu eligibility, compatibility, magazine loading and cell selection against [managed inventory fixtures](../Tests/SupplyInventory.cs). [Server tests](../Tests/SupplyTests.cs) cover placement, rotations, separate rig pockets and rejection even with free stash space. Check actual menu presentation and delivery [in game](#supplies). |
| Persistence | Earn an optic, issue a copy and discard both physical copies. A separate process runs SPT’s stock profile loader and saver with the Catalogue server assembly absent. It changes an ammo stack and saves to disk. On reload, Catalogue must see the changed stack and the historical unlock, preserve the spawn and discard receipts, and issue exactly one optic for the next request. Other fixtures compare an earlier snapshot and a fresh character. [Integration test](../Tests/IntegrationTests.cs) · [Stock save process](../Tests/StockProfileSave.cs) |
| Spawn and sale policy | A customized weapon yields one factory build plus its earned parts. Check fresh IDs and empty magazines. Verify Found in Raid defaults to off and enabling it marks new gear and fitted parts in the inventory response and saved profile. Direct trader sales pay the quoted price and direct flea listings reach SPT. |
| Placement and retries | A reset during receipt recovery cancels a stale client selection before submission. A direct request for an unearned model with a usable build succeeds. A missing build or lack of space in every eligible destination leaves the entire batch unissued. Replaying the same request after profile reload creates zero additional copies. A deliberate second request creates a distinct copy. |
| Equipment preset switches | The [offline preset tests](../Tests/EquipmentPresetTests.cs) compile the client’s matching, preview and supply logic against [managed inventory fixtures](../Tests/PresetInventory.cs). The IL2CPP wrappers require Unity for item construction, pointer identity and physical transfers. Check those with EFT’s planner in-game. Alternate the stock and Magpul Mossbergs three times and verify both receivers and their fitted part IDs. Check reversed plates, backpack grid positions and rotations, and mixed magazines, including equivalent runs split into separate stacks. An incomplete rig receives zero parts. Providing loose ammunition allows a second rig to be assembled and reused. |
| Inventory unlock tabs | [Badge tests](../Tests/InventoryBadgeTests.cs) cover shared template IDs, changing unlocks, stash and derived slot overrides, and managed allocations over 100 warmed scans. Contract checks verify the public properties and array reuse. Verify [badge placement and hover](#placement-and-hover) in game. |
| Spare magazines | Try equipped and stashed weapons with empty, partial, mixed and fully locked loads. Verify a single action, the number of copies for each footprint, the order and count of unlocked rounds, and the unchanged original. With room in worn gear but too little stash space, verify that only the stash-space warning appears. Check dismissal, a same-model swap before clicking, and eligibility with a fixed, missing, or locked magazine. |
| Equipment, Modding, and Edit Build | Check owned and preview rows and the `RefreshItemViews` tag hook in grid and list views. Check catalogue and owned attachment choices in live Modding and Edit Build. Check vital-slot hover on equipped weapons and weapons in the stash. Check access to both editing menus with the Workbench bonus active and inactive, including raid and Hideout contexts. Previewing, saving, cancelling, and clicking a conflicting attachment send zero spawn requests. A build needing two identical parts with one already owned requests exactly one. After acknowledgement, equip uses the returned ID. Closing the screen after a valid request leaves the issued item in the stash. |
