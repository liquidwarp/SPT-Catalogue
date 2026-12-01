# Catalogue UI test plan

Use NUnit and the managed client fixtures for routine testing. Run EFT only for an explicitly requested UI check, on a disposable SPT 4 installation with Catalogue’s server mod and player plugin. The session skill delegates the suite to one GPT-6.1 Terra worker at Medium effort from any calling model. [Automated suite](DESIGN.md#automated-test-suite) · [SPT UI session skill](../Skills/spt-ui-session/SKILL.md)

## Choose a run

At the start of each test session, the runner builds the current checkout and installs both the Catalogue client plugin and server mod into the selected instance before launching SPT or EFT. This also applies when preparing or resuming a profile. [Build script](../build.ps1)

| Request | Run |
| --- | --- |
| **Smoke** | Run UI-01 and UI-04 on a verified disposable PMC. A level 1 Standard USEC has both trader offers and the loaded rifle for the swap. |
| **Fresh SPT regression** | Run UI-01 → UI-02 → UI-03 → UI-07 (free equip) → UI-04 → UI-19 on one fresh Standard USEC in one launch. Use default Catalogue settings and leave room in the main stash for the magazine swap and one pistol. |
| **A specific change or case** | Run just the matching check. The focused checks below cover features that need their own screen or fixture. |

## Stock menu checks

For UI-02, send Tactical glasses to the fresh PMC from a second PowerShell window while the test server is running. Set `$run` to the runner’s printed session folder. The helper queues one unclaimed system delivery.

```powershell
./Skills/spt-ui-session/scripts/Send-UiTestGear.ps1 -RunDirectory $run -TemplateId '557ff21e4bdc2d89578b4586'
```

| ID | Action | Pass when |
| --- | --- | --- |
| UI-01 · Trader selection | On Ragman’s **Buy** tab, select the starter Coyote USEC cap, then the affordable Tactical glasses. Leave without buying. | The cap reads **NLCKD** and disables **Deal**. The glasses show a price and enable **Deal**. |
| UI-02 · Mail unlock | Open the glasses delivery, check its **+**, then use **Receive All** once. Stay on the transfer screen. | One pair arrives in the stash and its tile loses **+** in place. |
| UI-03 · Equipment picker | In **Character → Gear**, discard the only pair. With the eyes slot empty, open its picker in list view, filter to Tactical glasses and select the **Spawn** row once. Reopen the picker and restore the starting layout. | The filtered list offered one spawnable pair. One pair is now equipped, none are in the stash, cash is unchanged and the reopened picker has no **Spawn** row for those glasses. |
| UI-07 · Equipment preset free equip | Save the current loadout with UI-03’s glasses equipped. Discard the only pair, then click **Equip** on the saved preset. | Exactly one pair returns to the eyes slot. There is no purchase prompt, no loose pair and no charge. |
| UI-04 · Magazine swap in live Modding | Open **Modding** on a starter stash M4A1 with a loaded Colt STANAG fitted and all matching spares loaded. Select the empty Colt STANAG once. | The dropdown offers the loaded choices and one empty copy. The rifle shows the replacement at **0/30**. Exactly one magazine was issued and the original is loose in the main stash with its rounds intact. |
| UI-19 · Standalone weapon assembly | From bottom-menu **Builds**, open the default M9A3 weapon build. Leave the receiver unselected and click **Assemble** once. Return to the main stash. | One additional M9A3 appears with the planned parts fitted, including a fresh empty 17-round magazine. The original pistols keep their fitted parts and rounds, the loose M9A3 magazines stay in the stash, and cash is unchanged. |

The filtered list and loaded-magazine dropdown both exposed failures in an earlier run. UI-03 can run independently using any earned, unowned eyewear or headset. For a **Foldables** regression, discard the starter PMC’s remaining Razor headsets, clear the earpiece slot and use that model in UI-03 to exercise the affected row. [Picker compatibility](DESIGN.md#other-installed-overlaps)

## Record results

Show **X of N cases complete** in the user's chat as the suite runs. Count two cases for smoke and six for the fresh regression. For focused runs count the selected IDs and name the variant tested. When comparing builds, identify the client and server DLLs by their embedded commit or file hash and give each build its own count. [Live progress instructions](../Skills/spt-ui-session/SKILL.md#report-progress-during-the-suite)

If a desktop action hangs for 60 seconds, recover the worker on the same PMC and check whether the action took effect before sending it again. [UI worker recovery](../Skills/spt-ui-session/SKILL.md#report-progress-during-the-suite)

Use the runner’s `profile-before.json` and `profile-after.json` at logout for item identity. For UI-04, match the rifle by ID. Its magazine slot should hold the sole new Colt STANAG. Find the original in the stash with its rounds. For UI-19, compare the M9A3 receiver IDs. Find one new stash receiver with fresh part IDs in the planned slots. Check that each original pistol still has its original parts and rounds and that the original loose magazine IDs are still in the stash. Use the same two saves for both cases.

Read visible assertions from the same view. Refresh the game view after a screen or dialog change or uncertain input. A passing run needs **zero saved screenshots**. For a visual failure, save one frame showing the mismatch. Add a second only if the transition is needed to explain it.

Use the runner’s `reports/ui-<timestamp>/report.md`. Record the build, PMC, session and any relevant nondefault settings once. Add one row per requested check with **Pass**, **Fail**, **Blocked** or **Not run** and the observation, e.g. “Seven physical STANAGs showed 30/30. The empty row was missing.” For a blocker, name the missing condition and continue independent rows. For an interrupted run, record where to resume. On shutdown check the runner’s exit statuses and `log-index.txt`. Read around relevant entries and link evidence relative to the report. The runner already archives both profile saves and the session logs.

## Focused menu checks

Pick the row for the changed interaction. UI-01 through UI-03 and UI-07 have additional focused variants here. Restore any client-wide setting you change.

| When the change affects | Smallest useful UI check |
| --- | --- |
| UI-01 · Trader tooltips | Hover the blocked cap, then disabled **Deal**. Both show **Already unlocked** on the first line and **Spawn it from equipment or modding screens** on the second. Select the priced glasses and check that their usual tooltip returns and the Deal hint clears. |
| UI-02 · Fitted-part and mail tooltips | On a fresh stock 4.1.6 Standard USEC, inspect Mechanic LL1’s suppressed MP5 barter. Its barter requirement stays visible, and **+** shows **Unlocked** followed by **4 attachments not yet unlocked**. Before claiming the glasses delivery, hover its **+** for **Not yet unlocked**, then move onto the artwork for the ordinary item tooltip. |
| UI-03 · Picker tag layout | Before selecting the filtered glasses, check both grid and list. Each shows one result with a full-size **Spawn** tag at the upper left and the name drawn in front where they overlap. |
| UI-05 · Spawn spare magazines | Right-click a starter stash M9A3 with its **17/17** magazine fitted and three free stash cells. Choose **Spawn spare magazines** once. The notification reads **Spawned 3 spare magazines in your stash.** Compare the saved inventories by ID. All three new magazines are empty and loose in the main stash, and the pistol retains its original loaded magazine. |
| UI-06 · Edit Build preview or assembly | On an owned 590A1 with a MOE forestock and two empty rail slots, plan the same earned rail twice with one loose copy available. Both the dropdown choice and the two fitted rails should be free of cart icons. For preview, check the native captions and exit with the physical build intact. For assembly, click **Assemble** once. Both rails fit, zero remain loose and cash stays the same. |
| UI-07 · Equipment preset cancellation | Use preset A with an earned missing rig and unavailable ammo, and fully owned B with a different rig. Cancel A’s ammo prompt and equip B. B’s rig equips and no A rig appears. |
| UI-08 · Paid trader or flea refresh | With buy protection on, buy one previously unearned item with more stock visible. For the flea case use a flea-enabled disposable PMC and an affordable **+** offer from a simulated seller. Record the wallet, price and owned quantity. Buy one and keep the results open. The wallet drops by one price and one item arrives. Surviving matching offers lose **+** and their purchase buttons show **NLCKD**. Hover the disabled button and verify **Already unlocked** on the first line and **Spawn it from equipment or modding screens** on the second. Try the button and verify no second purchase dialog opens. Switch off only flea buy protection in F12. The spawn hint clears and the same offer opens its normal purchase confirmation. Cancel and restore the switch. For the direct trader variant, the selected offer becomes **NLCKD** with **Deal** disabled. |
| UI-09 · PMC sale controls | Run the trader and flea checks below on the same flea-enabled disposable PMC. |
| UI-10 · Stash toolbar or cleanup | For the toolbar, click the white broom below Lock and cancel **Discard unlocked gear**. The visible item stays. For confirmed cleanup, use a disposable stash with a locked and an unlocked empty magazine of the same issuable model. Confirm once. The unlocked copy disappears, the locked copy remains and the completion notice appears. |
| UI-11 · Workbench shortcut | At Workbench 0, **Edit Build** opens with early access enabled and is unavailable with it disabled. For the bottom-menu shortcut, reload the PMC after each setting change, including restoration. |
| UI-12 · Craft collection | Use the fixture below. With buy protection on, note Skier’s price for the unearned Module-3M, collect it once at the Lavatory, then return to Skier. One armor arrives and the same offer reads **NLCKD** with **Deal** disabled. |
| UI-13 · Debug and preset refresh | On a disposable PMC, select **Pouches** on a ready preset that needs one historical-only item. Confirm **Reset catalogue to currently owned gear**. The tab and preset stay selected, the item becomes missing and the ready icon changes. |
| UI-16 · Insurance | On a disposable PMC, check the stash **Insure** action and pre-raid navigation with **Disable insurance** off and on. Follow the steps below. |

UI-08’s flea case needs generated offers. On a disposable installation with FeatureTweaks, check `disableFleaGeneratedOffers` before launch. If it is on, turn it off for this case, restart the test server, and restore it after the run.

### UI-16 · Insurance

Use one uninsured, normally insurable starter item, such as the M9A3. Equip it so the same item appears in the pre-raid equipment list. Use the same PMC, map and raid settings for both passes. Pick an insurance-enabled map such as Customs. If FeatureTweaks is installed on the disposable copy, record its `disableInsurance` setting and turn it off before launching the client so the Catalogue setting can be tested independently.

1. Record the original value of **F12 → Catalogue → Insurance → Disable insurance**, then turn it **off**. Reopen the item’s context menu. **Insure** should be available. Dismiss the menu.
2. From the main menu, choose the PMC and advance through raid preparation using **Next**. The insurance screen should appear. Select the item, verify that it offers an insurance quote, then deselect it. Choose **Next** and record the title of the following pre-raid screen. Back out to the main menu before starting a raid.
3. Turn **Disable insurance** **on**. Reopen the same item’s menu and verify **Insure** is unavailable. Repeat the same raid preparation. **Next** should take you directly past insurance to the screen recorded in step 2. Verify its title and that you can back out.
4. Record the item, the **Insure** action state, and the observed screen sequence for each setting in the suite report. Restore the original F12 value. After shutdown, restore the disposable FeatureTweaks setting if you changed it.

### UI-09 · Trader sales and flea listings

Use an unlocked, otherwise listable item such as an empty M9A3 magazine, plus an ordinary saleable item such as loose M882 ammunition. Use Found in Raid copies if the installation requires them. Choose a trader who buys both. Verify that both Catalogue sale switches start on under **F12 → Trading**. Reopen the affected screen after changing a switch so EFT binds fresh quotes and selection states.

| Trader sales protection | Flea listing protection | Trader Sell tab | Flea Add Offer |
| --- | --- | --- | --- |
| On | Off | The trader refuses the magazine and quotes the ammunition. | The magazine and ammunition can each be selected. |
| Off | On | The trader quotes the magazine and ammunition. | The magazine cannot be selected. The ammunition can. |

Check the trader quote by trying to stage each item, then clear the sale table. In Add Offer, check which item EFT selects. Cancel the offer, leave the items in the stash and restore both switches to on. Record each market independently if the installation disables player listings. The managed sale fixture covers all four combinations and changes to the switches after staging. [Client fixture](../Tests/Test-Contracts.ps1)

### Craft fixture

From the checkout root in PowerShell 7.6+, set `$testInstance` to the stock test installation. Preparation stops the server before the fixture edits the seeded PMC. Use the printed session folder for `$run`. [Craft setup](../Tests/Initialize-UiCraft.ps1)

```powershell
$runner = './Skills/spt-ui-session/scripts/Invoke-UiSession.ps1'
& $runner -SPTPath $testInstance -PrepareOnly
$run = 'reports/ui-<timestamp>/<printed session folder>'
./Tests/Initialize-UiCraft.ps1 -RunDirectory $run
& $runner -SPTPath $testInstance -ResumeRun $run
```

## Checks covered by fixtures

Run `./build.ps1 -Test -SPTPath $testInstance` for these checks. NUnit prints a `Passed` line for each passing case. Both PowerShell client fixtures then print their own `PASS` lines. These checks run without launching EFT.

| Omitted from the stock UI run | Existing coverage |
| --- | --- |
| Stash insurance action | The managed client fixture asks EFT’s item menu whether **Insure** is actionable for eligible and ineligible items under both F12 settings. UI-16 covers the visible menu and pre-raid navigation. [Client contracts](../Tests/Test-Contracts.ps1) |
| Mail timing, rapid repeat deals, barter and exchange guards | The client fixtures control delayed acknowledgements, queue flushes and purchase guards. The stock handler checks the items and price of the first paid deal. [Client contracts](../Tests/Test-Contracts.ps1) · [Sale tests](../Tests/SaleTests.cs) |
| Flea purchase buttons and confirmation | The fixture reuses one EFT purchase button for simulated and trader offers, delivers a missing unlock, and checks its caption and enabled state. It exercises a missing fitted part, a mixed cart, an in-flight catalogue read and both F12 settings at dialog, exchange and payment time. [Flea UI fixture](../Tests/Test-Contracts.ps1) |
| Other magazine footprints, full stash, cleanup counts and retries | The fixtures assert exact batch sizes, placement failure, loaded or locked contents and replayed requests against inventory state. [Client contracts](../Tests/Test-Contracts.ps1) · [Progression](../Tests/ProgressionTests.cs) · [Cleanup](../Tests/StashCleanupTests.cs) |
| Receiver recipes, mount and chamber variants, repeat assembly and preset switches | The fixtures compare fitted parts, quantities, packed contents and physical item IDs after applying the build. [Weapon recipes](../Tests/WeaponRecipeTests.cs) · [Editor and preset fixtures](../Tests/Test-EquipmentPresets.ps1) |
| Loyalty boundaries, examination, profile load and persistence | Fixtures check trader requirements, both characters’ examination records, existing holdings at login and historical unlocks across a stock SPT save without Catalogue. Launcher wipe, profile-switch UI and server-setting restarts are reserved for investigations of those paths. [Loyalty](../Tests/TraderLoyaltyTests.cs) · [Progression](../Tests/ProgressionTests.cs) · [Profile load](../Tests/ProfileLoadTests.cs) · [Persistence](../Tests/IntegrationTests.cs) |

## Optional mod checks

Run a compatibility check when the named integration is in scope and its mod is installed. Use the same menu visit where possible. [Compatibility findings](DESIGN.md#installed-mod-compatibility)

| Integration | What to observe |
| --- | --- |
| Foldables, Equip From Weapon Rack, or Unload All Magazines | Use the Razor list check above for Foldables. With Equip From Weapon Rack, a rack-only match keeps its **Rack** row alongside the catalogue choice. With Unload All Magazines, UI-10 shows **Lock → broom → Unload → Sort**. |
| Choo² Trader Modding | UI-17 checks the paid total and actual purchases. UI-18 checks repricing when the catalogue changes in the editor. [Fixtures and steps](#trader-modding-in-edit-build) |
| WeaponBuilderSearch or Modding Stats Helper | For WeaponBuilderSearch, keep typing a query through a catalogue refresh and reopen the slot to see the newly earned row. For Stats Helper, hover an owned row and a catalogue row and check which part its tooltip describes. |
| Mod Source | Hover a blocked trader offer with a known item or offer origin. Verify the origin tab appears above the two-line spawn hint. Move to a priced offer and verify its price and its own origin. A vanilla offer with no known origin should have no tab. |
| UI Fixes, TraderSearch, or Improved Tab UI | Use UI-01 through the installed trader shortcut or search filter. With both UI Fixes and TraderSearch, use the shortcut on a filtered result. Use UI-13 for a reset on **Pouches** with Improved Tab UI. |
| Installed traders, SVM, or item packs | Use the named trader’s tier and access prerequisites, or the affected item’s picker or delivery. For SVM with Scorpion, compare Prapor and Scorpion at LL2 against the reviewed settings. [Trader examples and thresholds](DESIGN.md#installed-trader-examples) · [Mod-specific cases](DESIGN.md#installed-mod-compatibility) |
| Fika | For a menu isolation change, have two clients with different catalogues and sale settings inspect the same gear. Each sees its own unlocks and sale eligibility. A shared raid requires human players. |

### Trader Modding in Edit Build

Use a disposable PMC and Choo² Trader Modding 2.1.2. Enable its build cost, price tags, fitted-item price tags and coloured borders. Use full prices and record balances in each offer’s currency. Restore changed F12 settings after the cases.

**UI-17 · Quick Buy and Assemble**

1. Pick an owned weapon and compatible missing parts with affordable, in-stock cash offers. Use one historically unlocked part and two distinct locked parts that can all fit together. Check that the unlocked part has no remaining physical copies and the locked parts have never been owned. Record each trader price and the starting wallet.
2. In Edit Build, plan only the unlocked part. Check its dropdown row and fitted preview for a price tag. Both should be unpriced, and Build Cost should show no payable amount. Click **Quick Buy Items**. The wallet and inventory counts should stay at their starting values.
3. Keep the unlocked part in the plan and add both locked parts. Each should show its own price in the dropdown and on the build. Build Cost should equal the two locked offers. Click **Quick Buy Items** once. Verify one copy of each paid part arrives, both quoted amounts are deducted, and zero copies of the free part arrive. Check that both purchases complete even if the first delivery refreshes the catalogue.
4. Click **Assemble** once. Verify all three parts are fitted, exactly one copy of the free part was issued, and the wallet is unchanged from step 3. Compare the saved weapon, remaining loose copies and wallet after logout.

**UI-18 · Repricing and reused rows**

1. On a disposable PMC, plan a single missing, trader-buyable part with a locked template. Use a model outside the standard builds of this PMC’s owned weapons so a reset can revoke its unlock. Record its quote in the dropdown, on the fitted preview and in Build Cost.
2. With its dropdown open, confirm Catalogue’s F12 **Unlock all eligible gear** action and dismiss F12. If WeaponBuilderSearch is present, first enter a matching search and verify the query survives. Close the dropdown. The same plan should lose its fitted price and payable total. Reopen the dropdown and verify the price is gone there too. Click Quick Buy and verify no wallet or inventory change.
3. With the menu closed and the unowned part still selected, confirm **Reset catalogue to currently owned gear**. The original price and total should return. Reopen the slot, switch between the locked part and a compatible unlocked part, and check the dropdown and fitted tags each time. Toggle Choo²’s price-tag settings off and rebind the slot. Tags should disappear while Build Cost still follows the selected paid parts. Cancel the plan.

## Human raid checks

Record requested PMC, Scav and shared Fika raids, including their post-raid screens, as **Skipped** in automation with the reason **Human raid required**. Exclude them from automated pass and fail totals.

### UI-14 · PMC raid badges and retained loot

**Skipped in automated testing. Human raid required.**

Use a PMC with an earned weapon, mount and backpack. Identify a compatible optic the PMC has never owned and a trader or Modding slot where its unlock can be checked after extraction. Start a normal progression-saving PMC raid. Enter directly from the main menu on at least one run. Use searched loot to exercise each comparison as it becomes available.

| Action | What to observe |
| --- | --- |
| Compare a fully earned build with the same model carrying an unearned optic on an earned mount. Remove and refit the optic where EFT permits. | Hovering **+** on the rifle shows **Unlocked** on the first line and **1 attachment not yet unlocked** on the second. Removing the optic clears the rifle’s tab. The loose optic shows only **Not yet unlocked**, including in an earned backpack. A removable unearned plate marks its carrier while fitted. An integral insert or loose rounds alone leave an otherwise earned item clear. |
| Rotate a marked item, inspect its normal tooltip and hover the badge. Compare a marked weapon in a grid and in its equipment slot. | The upright badge stays legible alongside native indicators, including Found in Raid, wishlist and the slot mastery bar when present. Starting a context menu or drag on the badge acts on the item. Inspect retains EFT’s localized description. |
| Extract with a marked model and leave a second unearned model in the raid. On another run, compare an unearned item lost on death with one actually retained in the secure container. | After returning to the PMC, retained eligible gear earns its unlock and loses **+**. The model left behind or lost stays unearned. Discard the last kept copy, reconnect and verify that its catalogue choice still issues one free copy. |

During the raid, verify that the stash cleanup control, free-spawn actions and catalogue Debug confirmations are unavailable. A visible **+** uses the PMC’s pre-raid catalogue. Score each loot or layout comparison separately when a particular raid cannot supply it. [Ownership rules](DESIGN.md#what-earns-an-unlock) · [Tile rendering](../Client/ItemUnlockTab.cs)

### UI-15 · Scav transfer and Fence Sell All

**Skipped in automated testing. Human raid required.**

Start a Scav raid from a profile whose PMC has earned at least one identifiable stock model. Check the Scav’s searched gear against that PMC catalogue. Extract with two previously unearned models. On the transfer screen move one to the PMC stash and leave the other on the Scav, ideally as part of a fitted weapon. With PMC trader sale protection on, record Fence’s **Sell All** quote for the remaining loadout, confirm, and compare the roubles in Fence’s message to that quote.

Open the PMC stash and the appropriate trader or picker. The kept model is owned and unlocked. Fence’s regular Sell tab refuses it. The sold-only model is still unearned and has no free catalogue choice. Repeat with **nothing transferred** on another Scav run. The full quoted payout arrives and none of those newly encountered models unlock. [Scav and PMC sale rules](DESIGN.md#pmc-sale-restrictions) · [Payout fixture](../Tests/SaleTests.cs)
