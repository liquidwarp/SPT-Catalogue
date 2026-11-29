# Lootprint UI test plan

Use a disposable **stock SPT 4** installation compatible with the Lootprint build under test. Install Lootprint’s server mod and player plugin. The baseline covers menus, raids and saved progression. For startup, profile changes, shutdown and log capture, use the session runner or operate the stock launcher and player client. [Session instructions](../Skills/spt-ui-session/SKILL.md) · [Player guide](../README.md)

## Choose cases and fixtures

- **Smoke** — “SPT is at the main menu. Run the smoke cases in `Docs/TESTING.md`.” Run UI-01 through UI-03. They browse, inspect and cancel. Leave the player's settings as found.
- **Fresh SPT regression** — Run UI-01 through UI-26 with Lootprint installed. UI-01–22 exercise the menus, UI-23–24 need a PMC and a Scav raid, UI-25 uses an unfamiliar mail item, and UI-26 checks a backed-up disposable PMC. The automated suite covers removing and restoring Lootprint. Use separate PMCs for Debug unlocks, progression, and cases that need unearned gear. Record which PMC ran each case.
- **Patch consolidation** — Run UI-18 through UI-22 for the changed editor, trader, acquisition and preset paths. Use a separate PMC for UI-14 and UI-15. The design notes record observations from the author’s modded installation. [Progression fixture](#progression-fixture) · [Compatibility findings](DESIGN.md#installed-mod-compatibility)
- **Optional compatibility** — Run a row in [Optional mod checks](#optional-mod-checks) only when its named mods are installed on the indicated client or server. On fresh SPT, omit that section from the baseline results.

Keep one report folder per suite in the checkout’s gitignored `reports/` directory. The runner prints the path to `report.md` and the current session folder. Use the same report folder for every PMC in the suite. Record the PMC nickname, SPT version, client/server mod versions when known, UI language, relevant F12 switches and the run start time. The English labels below are reference text. Read the matching localized EFT control on other clients. All five Lootprint switches default to on. Record their original values and restore any changed value at the end of its case. The settings apply to every profile played on that client. [Record results](#record-results)

For a first regression run, use an owned weapon with a detachable magazine, a spare magazine, one loose round, some cash and free stash space. Find one eligible offer with a price and another marked **Unlckd** on a regular trader's Buy tab. Note the two model names so the same items can be found again. Use the normal UI to arrange items for each case. Leave a priced model available for UI-10. The mail, quest and server-setting variants can be picked up on runs that already have those starting conditions.

| Stock fixture | How to use it |
| --- | --- |
| Fresh Standard USEC | At Ragman, compare the starter USEC baseball cap (Coyote) with the priced Tactical glasses. Before the browse-only armor check in UI-03, prepare a separate PMC by claiming a Module-3M and discarding its last copy. Use Commando’s `spt give 59e7635f86f7742cbf2c1095 1` or the UI-15 craft. |
| SPT Messenger → Commando | Use the two stock item commands in UI-20 on an independent PMC to prepare UI-04. Commando sends the gear through system mail. Open the combined transfer for the **SPT GIVE DELIVERY** messages to compare both models in one view. An unclaimed reward stays outside PMC ownership. |
| Spare magazines | Fit the stock Makarov PM 8-round magazine (1×1), Colt STANAG 30-round (1×2), PMAG 40 GEN M3 (1×3), or PM 84-round drum (2×2) to its compatible weapon for UI-09. |
| Flea and progression | Use a PMC with ordinary flea access for simulated-seller purchases and player listings. Stock SPT unlocks the flea at level 15. Use the progression fixture below for Circulate and the finished craft. |
| Cleanup | In a populated starter stash, lock one of two matching items and place a loaded magazine beside an empty one. Compare each item with its original location. Use UI-16’s isolated stash for the exact 2/2 count. |

Before a transaction, record the model, number of copies, fitted parts, magazine load, balance or quest counter that will distinguish success from failure. Capture the result after the UI settles. Keep mail and flea views open for in-place updates. If a specialized fixture is unavailable, record the missing condition and continue with independent cases.

### Progression fixture

Run these commands from the Lootprint checkout root. Set the path to your stock test installation, seed a disposable Standard USEC and wait for preparation to finish. Set `$run` to the printed run directory. On a newly installed copy that still needs launcher preparation, add `-UseLauncher` to the resume command.

```powershell
$testInstance = 'D:\SPT\Testing\Stock' # Replace with your test install
$runner = './Skills/spt-ui-session/scripts/Invoke-UiSession.ps1'
& $runner -SPTPath $testInstance -PrepareOnly
$run = 'reports/ui-<timestamp>/<printed session folder name>'
./Tests/Initialize-UiProgression.ps1 -RunDirectory $run
& $runner -SPTPath $testInstance -ResumeRun $run
```

The fixture gives the identified PMC credit for **The Invisible Hand**, 49 distinct models on Ragman’s list and Lavatory 1 with one finished **BNTI Module-3M**. The **Pilgrim tourist backpack** is reserved as model 50. Quest acceptance, the objective counter, craft collection and turn-in all happen through the game. Run UI-14 and UI-15 on this PMC before using catalogue Debug actions. The resumed session’s `profile-before.json` captures the prepared fixture. Resume the same PMC for persistence checks. To start another PMC in this suite, pass `-OutputRoot (Split-Path -Parent $run)` to the runner. [Fixture setup](../Tests/Initialize-UiProgression.ps1)

## Smoke

| ID | Actions | Pass criteria |
| --- | --- | --- |
| UI-01 · Stash discard and Cancel | In **Character → Gear**, note the Lock state and a visible item. With **Show stash discard button** on, inspect the icon immediately below Lock with the pointer away. Hover it, click once, read the dialog, then click **No (N)**. Reopen it and press Escape. | The stock order is **Lock → trash can → Sort**. The trash can appears once before hover and after reopening Gear. Tooltip and dialog title both read **Discard unlocked gear**. Both dismissal paths preserve the item and the original Lock state. |
| UI-02 · Trader labels and selection | Open a non-Fence trader's **Buy** tab with buy protection on. Find an issuable model the PMC has unlocked and an ordinary priced item, such as loose ammo. Select the priced offer, then click the unlocked one. Inspect the unlocked item, hover its tile, then reselect the priced offer. Switch to Fence and back. | The earned offer reads **Unlckd**. Clicking it selects the unlocked offer and disables **Deal**. Selecting the priced offer again restores its normal deal. Inspect opens and hover shows the usual trader tooltip. Fence shows native prices. Returning restores the label on the original offer. End without buying. |
| UI-03 · Preview without issuing gear | In the stash, record a weapon's fitted part and the loose count of an earned alternative. Open **Edit Build**, preview the alternative and leave without assembling. In the body-armor picker, compare an owned row with an earned model absent from inventory, such as the Module-3M. Filter to the latter, inspect it in grid and list views, restore the original view, then dismiss without selecting. | The eligible Edit Build part has one **Unlckd** label. The weapon keeps its original part and the loose count stays the same. The catalogue-only result has the **Unlckd** tag and appears without an empty-list message. Partial overlap with the artwork or item name is accepted. |

## Inventory, equipment and builds

### UI-04 · Earn gear and clear NU in place

Use an unclaimed mail transfer with two different unearned eligible models. Open the transfer screen, hover a gold **NU** tab and then the item art. The tab reads **This item or one of its attachments is not yet unlocked!** and the art restores the native tooltip. Right-clicking from the tab opens the item's normal menu. Dismiss it. Claim one item and leave the transfer screen open. Its stationary stash tile loses **NU** after the catalogue updates. The unclaimed model keeps **NU**. Choose **Receive All** and verify the remaining successfully claimed model clears. With another message, claim a single item and immediately close the window. Reopen mail and inspect both sides. The stash should contain one claimed copy with its badge cleared, and any unclaimed model should still be in mail. Repeat **Receive All** with room for only some of the gear and account for each model.

Repeat on the flea using a marked offer with other identical offers still visible. Buy one, stay on the results, and verify matching tiles lose **NU**. A build with another unearned fitted part keeps its tab. Record the delivered item and price. A rejected purchase leaves the tab and inventory as before. [Acquisition and tile checks](DESIGN.md#inventory-tabs-for-gear-still-to-unlock)

Run the purchase once from a trader listing and once from a simulated flea seller, using a different unearned item for each. Record seller, quantity, amount paid and matching rows still visible. A sold-out row disappearing provides no evidence about badge refresh on surviving offers.

Scroll a marked offer out of view and back, then reuse the same visible row for an earned model. The badge and hover text follow the current item. Compare a 1×1 attachment at the UI scales available on the test client. The mid-left badge, Found in Raid icon, wishlist and insurance indicators remain legible wherever EFT displays them. Check a selected offer and an out-of-stock offer.

### UI-05 · Equipment picker and standard copies

1. Use an earned headset with no physical copy, an empty compatible slot and room in the main stash. Select its **Unlckd** row. One headset equips. The balance stays the same, the new copy has no Found in Raid mark, and reopening that slot hides its duplicate **Unlckd** row.
2. Equip an earned helmet with a fitted face shield. With no exact stash copy, its bare catalogue helmet remains selectable. Move an identical bare helmet into the stash and reopen. The owned bare row now covers the catalogue choice. A different durability or Found in Raid status still counts as a match.
3. Use an earned customized weapon whose recovered optic differs from its known standard build. With no matching owned copy, preview and equip its catalogue row. Compare the fitted slots with the standard build. The new weapon is in factory condition with empty chambers and magazines. The recovered optic and the eligible standard parts are available individually in Modding. Check an unfamiliar earned part in the handbook after reload. An unrelated unfamiliar model still needs examination.
4. Repeat the headset selection with an empty slot, no owned match and a main stash that cannot fit it. Free space in worn gear is sufficient to distinguish the two locations. Expect **Not enough stash space**, an empty slot and zero new copies. [Selector behavior](DESIGN.md#using-unlocked-gear-in-efts-menus)

In the gear picker, filter to one catalogue-only model, switch between the list and grid, then clear and re-enter the filter. Pause with the filter in place. The result should stay visible with one **Unlckd** tag. Dismiss the picker, reopen the same slot, and select that model once. Inspect the slot and stash for a single new copy.

Issue a stock rig or backpack whose last owned copy carried cargo. The copy has empty grids. Issue armor with integral soft inserts and removable plate slots. Inspect the new copy for its integral inserts, empty removable slots and factory condition. A removable plate earned from the original can be selected separately in Modding. For a weapon, compare the issued build to its stock default even if the recovered weapon had different furniture. The automated recipe fixtures exercise fallback to the simplest complete non-Fence offer, the loyalty tie-break, a functional bare receiver and an earned body without a usable recipe. [Issuance](../Server/GearDefinitions.cs) · [Recipe fixtures](../Tests/WeaponRecipeTests.cs)

### UI-06 · Live Modding swaps and conflicts

Open Modding from a stash weapon, then repeat in Edit Build. Choose a slot with a known unlocked alternative and no matching stash copy. Open its dropdown twice. In Edit Build, visit the flea through Find Parts and use Back to return. Repeat from the Hideout Workbench when available. Each visit should show one catalogue row for the alternative, one **Unlckd** badge on that row, and the same fitted part until you make a selection.

Use a test weapon with a detachable magazine containing one known round, a compatible replacement, and stash space. In **Modding**, replace the magazine. Inspect the weapon and stash. The replacement is fitted and the old magazine retains its round. Repeat from the same starting load with an owned row and an **Unlckd** row. A matching loose stash part hides its catalogue duplicate. A loaded magazine in the stash still leaves the empty catalogue version available.

With **Automatically discard replaced parts** on, replace an empty magazine and then a mount carrying an optic. Each displaced tree disappears after the successful swap. Explicitly remove a part instead and find it in storage. Turn the switch off, reopen Modding and repeat the mount swap. The old mount and its optic are stowed together. Restore the switch.

Hover and click an incompatible choice that the dropdown displays as blocked. The conflict is visible, the fitted part stays put and the loose count stays the same. If an inventory update removes an owned row while the dropdown is open, expect **This item is no longer available.** Reopen the dropdown and check that the stale choice is gone. Repeat a compatible slot swap on a stock helmet or plate carrier. Compare an unlocked vital slot on the same weapon while equipped and while stashed. Both should respond to hover and permit a valid replacement out of raid. [Live selection](../Client/Selectors.cs)

Use two identifiable weapons with the same empty, compatible attachment slot and no loose copy of an earned part. On weapon A, click the part’s **Unlckd** row once, immediately press Escape, and open Modding on weapon B. Once the screens settle, inspect both weapons and the stash. If the install finished on A, the part should be there. If the editor closed first and a copy was issued, it should be in the stash. B’s slot must stay empty, and the total should increase by at most one.

### UI-07 · Edit Build assembly

| Starting inventory | Actions and expected result |
| --- | --- |
| Test weapon with two compatible slots for the same earned part and one loose copy | Plan both parts, record cash and counts, then **Assemble**. Both slots are filled, the owned copy is used, and exactly one extra copy was supplied. Cash stays the same. A second assembly of the same plan produces no extras. |
| Saved plan for an earned weapon, with no owned body | Open the plan and try Assemble. The stash gains zero receivers. Get a standard copy from the equipment picker, open Edit Build on that physical weapon, and assemble the plan. |
| Plan requiring an earned missing part and one unearned missing part | Assemble and read the missing-items window. Only the unearned shortage goes to EFT's purchase flow. Dismiss it and account for any free parts already issued into the stash. |
| Owned receiver and a loose mount with an earned optic attached | Plan that mount and optic, then assemble. Inspect the finished weapon and stash. The mount brings its optic along and no extra optic appears. Repeat with a matching bare mount already fitted to the receiver and the optic still on a spare mount in the stash. The receiver gets one optic and the spare mount keeps its own. |
| Fitted mount and optic, a loose copy of the old mount, and a preset that reuses the optic on a new mount | With automatic discard on, try assembling with too little room to stow the old mount. Check the original build, free room and retry. The optic moves to the new mount, the stripped mount returns to storage and the loose copy survives. Repeat with an empty magazine and a loaded cylinder. Account for both magazines and the rounds, including any stowed loose. Repeat with automatic discard off and restore the switch. |

### UI-08 · Equipment presets and chamber matching

Use a saved factory Mossberg 590A1 loadout, **Shotgunner**, earned alternative parts, loose shells and room for a second build. Note the factory stock and handguard. Preview each preset on the Equipment and Pouches tabs. **Equip** Shotgunner, equip the factory loadout, then equip Shotgunner again. Expect two intact configurations, the intended one equipped each time, no loose factory furniture and no third shotgun. Distinguish physical copies by visible wear or contents where possible.

Repeat with two rigs of the same model that have different plates or cargo. The selected preset uses the matching rig and preserves the other. Preview a preset with an earned missing rig and unavailable ammunition. The ammo shortage is visible. Cancel at the missing-items window and check that no rig appeared. Choose the partial-equip option on a second attempt. An incomplete rig receives no free parts. On a mannequin storage preset, shortages should reflect the gear it can actually transfer. UI-17 covers a catalogue reset while the Pouches tab is visible.

Choose a fully owned preset that changes several equipment slots. Click **Equip** once and watch the button and tabs while the loadout changes. If the move is visible long enough, try switching tabs while it is in progress. Input should stay locked until the screen closes. Reopen the preset and inspect the equipped items, stash and sorting table. Record the final loadout even if the transition was too fast to see the controls lock.

Save a preset with an empty chamber and equip an otherwise matching owned weapon with a known chambered round. Equip twice and inspect the chamber each time. The same load remains and no extra weapon appears. A preset specifying a particular round requires that round. Repeat with a different load in the magazine or cylinder to check those loads still distinguish builds.

### UI-09 · Spare magazine batches

Right-click an owned weapon in the stash or on the PMC with an unlocked detachable magazine fitted. Count loose copies in the main stash, note the rounds in the fitted magazine, then choose **Spawn spare magazines**. Read the notification and recount. A 1×1 magazine adds **3**, a 1×2 or 1×3 adds **2**, and another footprint such as 2×2 adds **1**. Each copy is empty and the fitted load is intact. Check the available footprints separately.

Repeat with room for only part of the batch in the main stash and ample room in worn gear. Expect the stash-space warning, zero new magazines and no success notification. Open the menu on a weapon with a fixed or missing magazine. The action is absent.

Dismiss the context menu once before spawning. The loose count should stay at baseline. Repeat a successful batch with the weapon on the PMC and in the stash, and verify that both batches arrive in the main stash.

## Trading, settings and progression

### UI-10 · Buy protection, barter and discovery

Use a non-Fence trader with an unearned eligible cash offer, enough funds and stock remaining. Record the price, balance and owned count. Buy one at the displayed price. The delivery adds one and charges once. Stay on Buy until that model's offers show **Unlckd**. Select another **Unlckd** offer. Its details appear and **Deal** stays disabled. Switch back to a priced offer and verify that EFT enables a valid deal. Check both directions of a barter where available. An unlocked reward cannot be bought with the offered payment. An unlocked item can still pay for an ordinary reward.

Turn **Prevent buying unlocked gear from traders** off and reopen the trader. The same offer is selectable at its cash or barter price. Buy one and verify the payment and item delta. Restore the switch and reopen. An already-earned item at Fence remains purchasable at Fence's quote. [Trader acceptance checks](DESIGN.md#trader-acceptance-checks)

If the trader offers currency exchange, record the rouble and foreign-currency balances. Select a priced offer that needs conversion, click **Deal**, and cancel the exchange prompt. Both balances and the item count should match the starting values. Select an **Unlckd** offer in the same shop. Its details should open with **Deal** disabled. Return to the priced offer and verify the valid deal is available again.

Use two offers with the same freely issuable weapon body and different fitted parts. Earning the body should block both paid offers. On the offer with a still-unearned optic, the root price reads **Unlckd** and the build still shows **NU**. Inspecting or waiting for a restock preserves that optic’s unearned state. At Fence, purchase an unearned fitted item and verify the delivered root and eligible attachments become available in their pickers. A rejected deal leaves the wallet, inventory and catalogue at their starting values. [Buy rules](DESIGN.md#trader-purchase-controls)

On a separate Debug PMC, leave the currency approval prompt open for an eligible, still-priced reward. If F12 can be opened over the prompt, unlock the reward with **Unlock all**, wait for the acknowledgement, then accept the conversion. Neither currency balance nor the owned count should change. Record a blocked prompt interaction separately from the cancellation check above.

### UI-11 · PMC sales and flea listings

On stock SPT, use a PMC with **Add Offer** available, a flea-eligible Found in Raid item, and enough roubles for the listing fee.

Use a trader who normally buys the test items. With **Prevent selling gear you can spawn** on, try staging an issuable magazine, a Found in Raid copy, and an otherwise saleable container holding one. The trader declines to quote them. Repeat at Fence and in **Flea → Add Offer**. Restricted items cannot be selected for a listing. Remove the magazine from the container and check its ordinary eligibility. An allowed consumable still receives the trader's normal quote.

Turn the switch off, reopen Sell, and stage both covered gear and an ordinary saleable item. Turn it back on before confirming the staged deal. Expect **This sale contains gear you can spawn.** Both items remain and cash stays the same. Remove the covered item from the sale, sell the ordinary item by itself and verify the quoted payment. With protection off, check an otherwise flea-eligible covered item's listing selection and fee, then cancel. Restore the original setting.

For a staging control at Fence, use a single loose stack of M882 rounds. Record its stack size, quoted total and wallet. If dragging fails, try the configured quick-transfer gesture while the **Sell** tab is active. Verify the rounds appear in the sale table before clicking Deal. A completed sale removes that stack and increases the wallet by the quote. If the allowed stack never enters the table, mark staging and payout blocked and report the quote separately.

On the disposable PMC, stage a mixed flea pack with protection off, including a flea-eligible covered item. Record the displayed fee. Turn protection on before final submission. The pack should be refused, with every item and the fee still in the stash. For an existing-listing control, list a covered item with protection off and re-enable protection. Verify that the accepted listing remains under **My offers** or completes normally if bought. Record the sale proceeds or the normal return on cancellation or expiry. A saleable Found in Raid medkit should still be listable at the ordinary fee with protection on. [Flea submission checks](../Client/GearSales.cs)

### UI-12 · Workbench access and stash button settings

- With **Workbench level 0** and **Allow Modding and Edit Build before constructing the Workbench** on, open both editors from a stash weapon and open Edit Build from the bottom menu. Turn the switch off and reopen the context menu. Early access is gone. Reload the profile before comparing the bottom shortcut. Restore the switch and reload. With a constructed Workbench, both entries follow the earned bonus even with the switch off.
- Open the stash discard confirmation. In **F12 → Lootprint → Stash**, turn **Show stash discard button** off. Both the control and the open confirmation disappear immediately and the stash contents stay intact. Turn it on and reopen Gear. Exactly one trash can appears. Restore the starting value.

### UI-13 · Loyalty without trader turnover

Use a PMC with level 15, at least 0.20 Prapor standing and turnover below the usual LL2 threshold. With the server's default `disableTraderCurrencyRequirements` enabled, open Prapor on login. Verify LL2 stock is accessible and inspect the next-tier requirements in the panel or tooltip. Make an allowed purchase, note the turnover increase, then reconnect and check the tier and turnover. A paired profile one level or 0.01 standing short of LL2 stays at LL1.

For the off case, set the server’s `disableTraderCurrencyRequirements` to `false` on the disposable install and restart. Revisit the same below-spend PMC. Its recorded turnover survives and the native spending gate applies again. Restore the original setting and restart. Check one quest-gated stock offer on either side of its quest, and Fence on either side of 6.00 standing. Neither gate should be waived by the turnover setting. [Loyalty rules](DESIGN.md#trader-loyalty-progression)

### UI-14 · Circulate

Use Ragman's available **Circulate** quest and a PMC with a known number of different qualifying backpack or tactical rig models already earned. Accept and open the objective. With 12 qualifying models it reads **12/50**, including historical models the PMC no longer owns. Acquire another copy of one of the 12 or spawn one. The counter stays at 12. Acquire a previously unearned model from the quest list and reopen the objective. It reads **13/50**.

On a prepared 49/50 PMC, acquire the fiftieth distinct model. **50/50** enables turn-in. Complete with Ragman once and check the completed task and normal rewards. On a legacy test profile, an active partial sale objective uses the catalogue count, and an already-earned turn-in remains available.

With the progression fixture, accept **Circulate** at Ragman and read **49/50**. Issue an already-earned backpack and check the count again. Exit through the main menu and resume the same PMC. Open Tasks directly after login and check **49/50** again. In Messenger send Commando `spt give 59e763f286f7742ee57895da 1`. Having the Pilgrim waiting in mail should leave the count at 49. Claim it, reopen the objective, and check **50/50**. Record the reward shown before turning in. Verify completion and a single reward after reconnecting. This covers acceptance and the profile-load prefix on separate visits. [Profile and inventory hooks](../Server/Lifecycle.cs) · [Quest progress](../Server/CirculateQuest.cs)

On a second prepared PMC, claim the Pilgrim **before** accepting. Accept at Ragman and verify immediate 50/50 and turn-in availability. Record this separately from crossing the threshold while the quest is active.

### UI-15 · Hideout craft collection

Use a finished craft for an unearned eligible model sold by a regular trader. Screenshot its priced offer and note the owned count. Collect the craft in the Hideout and find the same offer again. The stash count should rise by the quantity collected, the tile should change to **Unlckd**, and selecting it should leave **Deal** disabled with buy protection on. Reload the profile and check the offer again.

With the progression fixture, look for **Skier → Buy → BNTI Module-3M**. With buy protection on, record its price, zero owned copies and the wallet. Visit **Hideout → Lavatory**, confirm one finished Module-3M is available, and leave without collecting. Skier should still quote the price. Return to the Lavatory, collect once and verify one armor in the stash, the same wallet and the blocked offer at Skier. If Skier does not stock the offer, record the trader assertion as blocked. After verifying the crafted copy survived reload, discard that copy on the test PMC and check for an **Unlckd** Module-3M in the body-armor picker.

### UI-16 · Confirmed stash cleanup

Use an isolated test stash. For an exact count, the only eligible gear in its grids must be one unlocked rig containing one loaded magazine with a known round, one empty unlocked magazine and one unlocked pistol. Record the grid, loads and equipped gear. Click **Discard unlocked gear** and confirm. Expect **Discarded 2 items, skipped 2**. Inspect the retained rig. Only the loaded magazine and its round remain inside. Equipped items stay put. Reload the profile and verify the result. Spawn the discarded pistol from its usual picker to check that the unlock survived.

For a second cleanup, use a fully issuable weapon with only a chambered round. Cleanup removes the whole weapon as one root. Repeat with a round in the fitted magazine too. The weapon and both rounds survive. Repeat with an EFT-locked item or a backpack containing medicine and an empty unlocked magazine. The lock protects its item. The backpack retains the medicine and loses the removable empty magazine. Check that an item set aside on the sorting table stays outside cleanup.

Double-click Confirm on the isolated 2/2 fixture. Expect one notification and one removal of each eligible item. With all eligible items outside the stash, confirm again and check for **Discarded 0 items, skipped 0**. On separate passes check a locked nested optic, a loaded revolver cylinder, and armor with integral soft inserts. Each protects its parent. Unlock the optic or unload the cylinder and retry on an otherwise fully issuable tree. Load a round into an empty magazine immediately before confirming another cleanup. The completed load protects that magazine. Gear on a built hideout display stays in place. [Cleanup traversal](../Server/StashCleanup.cs)

### UI-17 · Debug catalogue actions and profile isolation

Use a disposable PMC with one identifiable historical unlock absent from all owned storage, one eligible item nested in a case, and one unearned issuable model. Record their trader labels or picker entries, stash counts, handbook state and any active Circulate count. Open each **F12 → Lootprint → Debug** action and cancel once. The confirmation names the active PMC and cancelling leaves the baseline intact.

1. With buy protection on, select a priced offer for the unearned model at a non-Fence trader. Confirm **Unlock all eligible gear** in F12 and return to the open Buy tab. The same offer stays selected, its tile reads **Unlckd**, and **Deal** is disabled. Check that cash and stash counts are unchanged and active Circulate progress reflects the expanded catalogue.
2. Preview a standard or custom equipment preset whose only absent item is the unlocked, unowned model. It should show ready with zero visible shortages. Select **Pouches**, confirm **Reset catalogue to currently owned gear**, and return to the preview. The same preset and tab remain selected, the revoked item is missing, and the ready icon changes. The historical-only model also loses its catalogue choice. Verify that the nested item, standard parts earned from a retained weapon, and any eligible rack or sorting-table items stay earned. Previously examined items remain identified after reload.
3. On PMC A, unlock a model a fresh Standard PMC lacks and record its **Unlckd** label. Request a fresh Standard PMC B on the same client. Visit the same trader and verify that B sees the price. Return to A and verify the **Unlckd** label. Both profiles should show the same saved F12 settings.

## Patch consolidation

### UI-18 · Dropdown rows after changing editor or loadout

Use a physical M4A1 with a loaded STANAG, a loose STANAG and free stash space. Put at least one round in every physical STANAG of that model. In **live Modding**, open the magazine dropdown twice. The loaded copies offered by EFT keep their round counts and the empty catalogue choice appears once. Close Modding, unload one spare completely into the stash, reopen the same slot, and verify the physical empty magazine now covers the catalogue choice. The fitted magazine stays loaded throughout.

Open **Edit Build** on the same weapon. In each availability mode, open the magazine slot, select the earned model in the plan, visit **Find Parts**, then go Back. Count the matching model rows and badges after each return. An EFT row already offering that model receives one **Unlckd** label and the fitted preview has one label. Switch to an unearned compatible part in a slot that offers it and inspect its fitted preview for a stale label. Exit without assembling. Compare the physical build and loose inventory with their values after unloading the spare. [Dropdown and fitted-slot handling](../Client/Selectors.cs)

For the idle-read check, open the equipment picker and let the entry requests settle. Record the start and end of a 15-second interval with the same filter and no input or deliveries. Close and reopen the picker. In the archived server log, check for zero requests to `/lootprint/catalogue` during the idle interval and a new request on reopening. The filtered item should remain selectable throughout the pause. [Picker binding](../Client/Selectors.cs) · [Catalogue reads](../Client/GearClient.cs)

### UI-19 · One purchase while the selected offer becomes unlocked

Use a fresh PMC with buy protection on and enough money, carry space and stock for **two** single-unit cash purchases of an unearned item. Ragman’s Tactical glasses worked on the reviewed installation. Record the price, balance, owned count and personal purchase count if shown. Select one unit, click **Deal** and immediately try the same button again as the UI allows. Keep the Buy tab open. Expect one delivered item, one price deducted, a single increment to any personal purchase count, and **Unlckd** with Deal disabled on the same selection. If the UI only accepted one click, record the delivery and repaint separately from the rapid second-click check.

Switch to Sell and back, then to Fence and back to the original trader. An affordable ordinary offer can still complete a deal in the regular shop, Fence quotes its own prices, and the earned offer stays protected on return. Record both purchases separately if exercising the ordinary deal. [Acquisition queue](../Client/GearClient.cs) · [Purchase and exchange guards](../Client/TraderPurchases.cs)

### UI-20 · Single mail transfer followed immediately by a trader visit

On a fresh PMC, find two unearned LL1 offers at regular traders. The stock examples are Ragman’s Tactical glasses and Prapor’s Axion Kobra shade. Check both prices first. In Messenger, send Commando `spt give 557ff21e4bdc2d89578b4586 1` and `spt give 591c4e1186f77410354b316e 1` as separate messages. Inspect the attachments and leave the shade unclaimed. Open the glasses transfer and use EFT’s quick transfer (default Ctrl-click), or drag the glasses to a known free stash cell. Close the window as soon as the transfer registers and go straight to Ragman.

With buy protection on, select the glasses. After the catalogue settles, Deal is disabled. Inspect the stash and mail for exactly one pair delivered, one shade still claimable and no change to the wallet. Prapor still quotes the shade. Claim the shade, repeat the immediate trader visit at Prapor, then revisit Ragman. Both earned offers should be blocked. If the gesture leaves the item in mail, record the input and mark the immediate-close variant blocked. **Receive All** has its own assertion in UI-04. [Mail acknowledgement and screen changes](../Client/GearClient.cs)

### UI-21 · Edit Build quantities, cancellation and retry

On a disposable PMC, use a physical 590A1 with the MOE forestock and two empty slots accepting the same short rail. Earn the rail, keep exactly **one loose** in the stash, and check that the target has zero fitted. Empty or set aside other sources of that rail outside the available stash parts. Keep one compatible, unearned tactical device available in the plan (the DBAL-PL worked on the reviewed installation). Record loose and fitted counts, device count and wallet. Save a plan using both rails and the device.

1. Assemble once. The purchase dialog should list just the device. Cancel. Both rails are now accounted for loose, the target still has two empty slots, the device count is zero and cash is unchanged.
2. Remove only the unearned device from the plan and assemble on the same body. The two rails end up fitted, zero remain loose, and cash is unchanged. Reopen the weapon and apply the same plan again if EFT enables Assemble. The total stays two.
3. Use a second saved plan whose body and parts are all unlocked, and remove all physical receivers of that model. Attempt Assemble and check the receiver count and wallet. Once EFT offers body selection or prevents assembly, issue one standard copy through the equipment picker and open Edit Build on that weapon. Complete the plan and verify there is exactly one receiver. [Shortage accounting and EFT handoff](../Client/BuildAssembly.cs)

### UI-22 · Preset dialog after cancel, switch and reopen

Save two distinct stash-backed presets. For A, save a rig containing a known stack of rounds. Give B a different rig and keep its loadout fully owned. Remove the only physical A rig and that ammunition type from owned storage. The rig remains earned. Put B’s rig in the stash so that equipping B requires a visible move. Record A’s missing items, the number of physical copies of A’s rig and the wallet. Select A, click **Equip**, inspect the purchase prompt for the ammo, then cancel. No free rig should have appeared. Switch to B on the same screen and equip it once. Check B’s loadout, the stash and the wallet for any item or debit from A.

Close and reopen equipment presets. Select A again, switch to **Pouches**, and confirm **Reset catalogue to currently owned gear** on this disposable PMC. The same preset and tab should stay selected and A’s unowned piece should join its ammo in the shortages. Switch to B and verify it is still ready. Reopen once more and confirm both previews agree with their physical holdings. Use default or custom stash-backed loadouts for this case. The mannequin storage comparison remains in UI-08. [Preset preview and equip callbacks](../Client/EquipmentPresets.cs)

## Raids, examination and profile persistence

### UI-23 · PMC raid badges and retained loot

Use a PMC with an earned weapon, mount and backpack. Identify a compatible optic the PMC has never owned and a trader or Modding slot where its unlock can be checked after extraction. Start a normal progression-saving PMC raid. Enter directly from the main menu on at least one run. Use searched loot to exercise each comparison as it becomes available.

| Action | What to observe |
| --- | --- |
| Compare a fully earned build with the same model carrying an unearned optic on a nested mount. Remove and refit the optic where EFT permits. | The marked build and loose optic show **NU**. Removing the only unearned fitted part clears the parent tile. Packing the loose optic in the earned backpack marks only the optic. A removable unearned plate marks its carrier while fitted. An integral insert or loose rounds alone leave an otherwise earned item clear. |
| Rotate a marked item, inspect its normal tooltip and hover the badge. Compare a marked weapon in a grid and in its equipment slot. | The upright badge stays legible alongside native indicators, including Found in Raid, wishlist and the slot mastery bar when present. Starting a context menu or drag on the badge acts on the item. Inspect retains EFT’s localized description. |
| Extract with a marked model and leave a second unearned model in the raid. On another run, compare an unearned item lost on death with one actually retained in the secure container. | After returning to the PMC, retained eligible gear earns its unlock and loses **NU**. The model left behind or lost stays unearned. Discard the last kept copy, reconnect and verify that its catalogue choice still issues one free copy. |

During the raid, verify that the stash cleanup control, free-spawn actions and catalogue Debug confirmations are unavailable. A visible **NU** uses the PMC’s pre-raid catalogue. Score each loot or layout comparison separately when a particular raid cannot supply it. [Ownership rules](DESIGN.md#what-earns-an-unlock) · [Tile rendering](../Client/ItemUnlockTab.cs)

### UI-24 · Scav transfer and Fence Sell All

Start a Scav raid from a profile whose PMC has earned at least one identifiable stock model. Check the Scav’s searched gear against that PMC catalogue. Extract with two previously unearned models. On the transfer screen move one to the PMC stash and leave the other on the Scav, ideally as part of a fitted weapon. With PMC sale protection on, record Fence’s **Sell All** quote for the remaining loadout, confirm, and compare the roubles in Fence’s message to that quote.

Open the PMC stash and the appropriate trader or picker. The kept model is owned and unlocked. Fence’s regular Sell tab refuses it. The sold-only model is still unearned and has no free catalogue choice. Repeat with **nothing transferred** on another Scav run. The full quoted payout arrives and none of those newly encountered models unlock. [Scav and PMC sale rules](DESIGN.md#pmc-sale-restrictions) · [Payout fixture](../Tests/SaleTests.cs)

### UI-25 · Automatic examination without XP or Intellect

On an independent PMC, find an unfamiliar, unearned stock item. The Mystery Ranch Terraplane backpack is a stock candidate. In Messenger request it from Commando with `spt give 56e294cdd2720b603a8b4575 1`. Verify the attachment is still unfamiliar before claiming. Record the PMC’s XP and Intellect progress. Leave a second unfamiliar model unclaimed as a control. Claim the backpack without manually examining it, close the transfer, and inspect its identified name and handbook entry. XP and Intellect progress should match the baseline. A previously read entry should keep its read state.

Reconnect and verify that the named item remains identified for both PMC and Scav. The saved profile’s two `Encyclopedia` dictionaries, checked after logout, are an alternative when the Scav UI cannot show the same item. The unclaimed, unexamined control stays unfamiliar. Repeat UI-05’s customized-weapon check with an unfamiliar standard part absent from the recovered build. That part becomes identified as well. [Examination rules](DESIGN.md#what-earns-an-unlock) · [Progression fixtures](../Tests/ProgressionTests.cs)

### UI-26 · Existing holdings, backup restore and wipe

Use a disposable copy of an existing stock PMC on its first login with Lootprint. Start with identifiable worn gear, an eligible item inside a stash container, and a different unearned model in mail. Check that current holdings, including the nested item, are earned. The unclaimed item should still show **NU**. With a built weapon rack, include a rack-only weapon in the holdings check.

Earn a distinct model through play, discard its last physical copy and confirm its free choice. Exit normally, stop the server and back up the saved profile. Resume, issue the historical model once, and check for exactly one copy.

For the backup check, earn a second distinct model after that backup and record its inventory location. On the stopped disposable install, restore the backup and reload. Its original inventory and catalogue should return together. For the wipe check use a throwaway copy of the test account, wipe through the launcher, and verify the historical-only item starts unearned on the new character. [Profile changes](../README.md#profile-changes) · [Persistence design](DESIGN.md#why-the-catalogue-lives-in-the-profile)

## Optional mod checks

Each row names its prerequisite. Installations with just SPT and Lootprint can skip every row. Record the versions and relevant mod settings when running a row. A row naming two mods exercises their combined behavior.

| Run condition | Repeatable UI check |
| --- | --- |
| Optional if **Unload All Magazines** is installed | Repeat UI-01. The stock toolbar gains the unload control in the order **Lock → trash can → Unload → Sort**. Reopening Gear keeps one of each. |
| Optional if **Equip From Weapon Rack** is installed | Repeat UI-03/UI-05 with a rack-only exact match. The rack row and free catalogue row both appear. Owned rows retain the mod’s **Stash** or **Rack** tags in both layouts. |
| Optional if **UI Fixes** is installed | For UI-07, open a saved plan with no body selected and put one loose and one EFT-locked receiver of the right model in the stash. The body picker offers the loose one and excludes the locked one. Repeat the occupied-slot swaps in UI-06 and the stripped-mount assembly in UI-07. In UI-10 use the UI Fixes Buy-tab shortcut to select an unlocked offer and check that Deal stays disabled. |
| Optional if **Choo² Trader Modding** is installed | In Edit Build, enable price tags. An earned part has one **Unlckd** badge in the dropdown and on the plan. Rebind that slot to an unearned part and check that Choo²’s price returns. Repeat with tags off. From equivalent inventories, Assemble supplies the earned shortage for free and **Quick Buy Items** makes the paid purchase. Record both wallet and part-count deltas. |
| Optional if **WeaponBuilderSearch** is installed | In a long attachment dropdown, type a partial query, then finish it without refocusing. With the owned/available filter set, enter a zero-result query for a compatible unowned part. Use the catalogue Debug unlock on a disposable PMC while the list remains open. On return, the query survives and typing continues at the caret. Reopen the slot and search again. The newly earned part appears once. Repeat after Back and with a short list where the search field stays hidden. Browsing issues zero items. |
| Optional if **Modding Stats Helper** is installed | Hover owned and catalogue rows and use Ctrl comparison over empty and occupied slots. Switch slots and reopen the editor. The tooltip follows the currently bound part. Compare any generic-tooltip error against the same gesture with Stats Helper alone on a disposable install. |
| Optional if **Make Shotguns Great Again** is installed | Earn an MP-700 or Shorty and remove the last physical copy. Equip its **Unlckd** row. Compare vital parts with the complete Jaeger offer for that receiver. |
| Optional if **Foldables** is installed | Equip a preset containing folded wearable gear. The item follows Foldables’ usual unfold behavior and its contents survive the preset switch. |
| Optional if **TraderSearch** is installed | Filter stock to an unlocked offer using TraderSearch. Select and inspect it, clear the filter, and select an affordable priced offer. Selection and Deal state follow the visible offer. |
| Optional if both **TraderSearch** and **UI Fixes** are installed | Use UI Fixes’ Buy-tab shortcut on a filtered TraderSearch result. The unlocked offer stays selected with Deal disabled. A priced result restores ordinary buying. |
| Optional if **Improved Tab UI** is installed | Repeat the UI-17 reset on **Pouches**. Reopen presets, switch tabs and select another preset. The preview and selected tab follow the current selection. |
| Optional if **Item Valuation** is installed | Inspect earned and unearned items in the current UI language. EFT’s description and Item Valuation’s addition remain visible. **NU** stays on the tile. |
| Optional if **WTT-Armory** is installed | Use the WTTBot welcome transfer containing the Hi-Point C-9 when available. Run UI-04 on the gift and UI-09 on its fitted 1×1 magazine. Three empty spare magazines arrive. |
| Optional if **WTT-CAG** is installed | In the expanded catalogue, browse carriers, switch layouts and reopen. With the missing default plate in 1.1.0, Lootprint skips the Perun-6 (MaWka) row and logs its missing plate once per preview cache. Another valid carrier still previews and equips. On corrected item data the Perun-6 itself should preview. |
| Optional if **FeatureTweaks** is installed | With `disableFleaSelling` enabled, **Add Offer** stays unavailable. Exercise trader sales and flea purchases. Record the stock UI-11 listing assertions as blocked on that configuration. |
| Optional if **Server Value Modifier (SVM)** is installed | On a test server, compare Prapor’s LL2 turnover target with SVM’s currency waiver alone, with both waivers on, and with both off. The first two give zero. With both off, stock SPT requires ₽750,000. Keep level and standing waivers off and restore the original settings afterward. |
| Optional if **Scorpion** is installed | With his offer-tier override off, repeat UI-13 at PMC level 15 and 0.30 standing with zero turnover. LL2 offers unlock. A PMC just below either requirement stays at LL1. Repeat UI-10 with one of his issuable reward offers, then UI-11 with gear he normally buys. Check the protected price or quote and the result after reopening with protection off. |
| Optional if both **SVM** and **Scorpion** are installed | With the reviewed SVM 2.2.3 and Scorpion 1.1.1, compare Prapor and Scorpion after each server restart. SVM’s currency waiver alone reaches Prapor but leaves Scorpion’s ₽500,000 LL2 threshold. Enabling Lootprint’s waiver gives both a zero threshold. |
| Optional if **Epic’s All In One** is installed with Badger enabled | Badger stays unavailable until **Stranded** unlocks him. A qualifying level 28 PMC with 0.13 standing and zero turnover can access his LL2 stock. |
| Optional if **Hideout Harry** is installed | Check Harry’s original single zero-turnover tier with UI-13. His tier count and available stock stay intact. |
| Optional if **Fika** is installed | With two player clients on the same server, use opposite sale settings and different earned models. Each PMC keeps its own catalogue and follows its own client’s sale setting. Take a freely issued item into a shared raid and verify both players see the ordinary item. Include a headless host only when that setup is available. |
| Optional if **a server-side stash-grant mod** is installed | Record the mod name and the action that silently grants into the active PMC’s stash. Grant an unearned model while a picker, editor or trader is open. Reopen that view and check that the newly earned model is available. Repeat by entering mail and checking the matching badge before claiming anything. A normal Commando mail delivery exercises UI-04/UI-20 instead. |

## Coverage against the player guide and design

The case IDs below cover the player-facing outcomes. The linked automated fixtures exercise internal state and timing that are difficult to observe in EFT. [Player guide](../README.md) · [Design notes](DESIGN.md)

| Expected behavior | Interactive cases | Additional verification |
| --- | --- | --- |
| Ownership, historical unlocks, standard parts, automatic examination | UI-04–05, UI-14–15, UI-20, UI-23–26 | Existing receipts and backfilled weapon parts after upgrade. [Integration tests](../Tests/IntegrationTests.cs) |
| NU on fitted items, packed items, stock trader and flea offers, and raid loot | UI-03–04, UI-10, UI-17, UI-20, UI-23–25 | Delayed first catalogue and earned but unissuable receivers. [Client contracts](../Tests/Test-Contracts.ps1) |
| Equipment picker, free issue, recipe choice and insufficient room | UI-03, UI-05, UI-09, UI-18 | Recipe ranking, bare fallback and invalid builds use controlled item data. [Weapon recipe tests](../Tests/WeaponRecipeTests.cs) |
| Live Modding, Workbench access, Edit Build and spare magazines | UI-06–07, UI-09, UI-12, UI-18, UI-21 | Delayed grants, stale selections and exact attachment quantities. [Client decisions](../Tests/ClientDecisionTests.cs) · [Editor fixtures](../Tests/Test-EquipmentPresets.ps1) |
| Equipment presets, chamber matching, containers and partial equip | UI-08, UI-17, UI-22 | Item IDs, packed positions, plate slots and mixed round order. [Preset fixtures](../Tests/Test-EquipmentPresets.ps1) |
| Stash cleanup, locks, retained contents and counts | UI-01, UI-12, UI-16 | A replayed confirmation removes only its original item IDs. [Cleanup tests](../Tests/StashCleanupTests.cs) |
| Trader prices, barter, currency approval, sales, listings and Scav payout | UI-02, UI-04, UI-10–11, UI-19–20, UI-24 | Delayed purchase/auto-exchange guards and direct SPT sales and listings. [Client contracts](../Tests/Test-Contracts.ps1) · [Sale tests](../Tests/SaleTests.cs) |
| Loyalty, Circulate, settings, Debug reset and per-PMC isolation | UI-10–14, UI-17, UI-22, UI-26 | Loyalty boundaries, legacy quest counters and unchanged catalogue revisions. [Loyalty tests](../Tests/TraderLoyaltyTests.cs) · [Quest tests](../Tests/CirculateTests.cs) |
| Historical unlocks, profile restore and wipe | UI-17, UI-25–26 | `HistoricalUnlockSurvivesAStockSaveWithoutLootprint` runs stock SPT’s profile load and save in a separate process, then verifies the historical unlock, receipts and next grant on reinstall. [Integration test](../Tests/IntegrationTests.cs) · [Stock save process](../Tests/StockProfileSave.cs) |

Run the automated fixtures with `./build.ps1 -Test -SPTPath $testInstance` in PowerShell 7.6+. They can supply invalid recipes, delayed replies and duplicate requests deterministically. The installed-definition tests for Make Shotguns Great Again, Scorpion and Badger skip their optional fixtures when the corresponding mod is absent. [Automated suite](DESIGN.md#automated-test-suite)

## Record results

Complete the suite’s `report.md` with **Pass**, **Fail**, **Blocked** or **Not run** for each requested stock variant. Record the case ID, PMC, session folder and time beside the before-and-after observations. For a failure, give the starting screen and items, the input, the expected result and what appeared instead. Save screenshots in that session folder and link them from the case, or quote the visible message. For **Blocked**, name the missing fixture, control or input. For an optional compatibility row whose mod is absent, record **N/A — mod absent** and exclude it from the stock totals. Record changed settings and the inventory or progression left on the test PMC.

Each runner session keeps its resume record (`test-profile.json`), the verified account’s full SPT saves (`profile-before.json` and `profile-after.json`), and the captured logs with `log-index.txt`. Keep any additional case evidence there, including the checkpoint used for UI-26. Summarize relevant log findings with relative links to the files. For a partial run, record which saves, logs or observations were available and why the run ended.

When operating an existing client manually, create `reports/ui-<timestamp>/report.md` and a session subfolder for each launch. Collect the same available logs, screenshots and saves for each identified disposable PMC. For a remote game host, copy the session evidence into the checkout before finishing. Open the report’s links from its folder and give the user the path to the completed Markdown report.
