# Testing Catalogue

## Build and offline tests

[Directory.Build.props](../Directory.Build.props) enables nullable reference checks for the client, server, and tests. Shared sources inherit the same setting wherever they compile. Release builds map the checkout root to `/_/` in compiler-generated paths. Debug builds retain local paths. Run `./build.ps1 -Test` to check all three projects. Keep the Unity `== null` checks for objects that can be destroyed while a managed wrapper still exists.

Use the .NET 10 SDK and an SPT installation with generated wrappers in `BepInEx/interop`. The client references those wrappers and the installation’s BepInEx loader. The server references the assemblies under `SPT_Runtime`. [Client project](../Client/Catalogue.Client.csproj) · [Server references](../Server/ServerReferences.props)

The client build restores `SPTushonka.Analyzers.IL2CPP` from the [SP-Tushonka feed configured in this repository](../nuget.config). Review `SPT` diagnostics in the build output and IDE alongside the patch binding tests. The analyzer runs at compile time and stays out of the mod package.

For a shared IDE and build default, create `SPT.5.0.local.props` in a parent folder of the checkout. Set `SPTPath` to the absolute installation root. [Directory.Build.props](../Directory.Build.props) imports the nearest matching file when `SPTPath` is unset. Reload the solution after changing the file.

```xml
<Project>
    <PropertyGroup>
        <SPTPath>D:\SPT\5.0 BE 48982-ec4e26d-20261218</SPTPath>
    </PropertyGroup>
</Project>
```

From the checkout root, run `./build.ps1 -Test` with the shared default, or pass `-SPTPath` to choose an installation for one run. This builds both components, runs NUnit against the installed assemblies and database with temporary profiles, then runs the PowerShell contract checks. The build installs the mod only when an install switch is supplied. [Build script](../build.ps1) · [NUnit project](../Tests/Catalogue.Tests.csproj)

On BE `ec4e26d`, the profile-load tests pass `Globals` from the fixture to `QuestHelper` immediately before `Cloner`. The profile-load test deliberately uses catalogue schema 99, and the purchase test starts with an out-of-stock offer. Both log errors while exercising recovery or rejection. A missing `location` message during stash placement indicates a fixture issue. Give each seeded stash item a non-overlapping grid position so SPT counts its occupied cells. On BE `c8ab681`, wrap the grid position in `new ItemLocationOrIndex(grid)` and read it back through `item.Location?.Value`. [Profile-load test](../Tests/ProfileLoadTests.cs) · [Purchase test](../Tests/SaleTests.cs) · [Stash fixture helper](../Tests/ServerFixture.cs)

The [server fixture](../Tests/ServerFixture.cs) loads item templates from the selected installation. The [stock save process](../Tests/StockProfileSave.cs) reads and saves a temporary profile without loading Catalogue.

NUnit verifies that the client requires SPT Core and checks the 50 client `ModulePatch` classes for parameterless constructors and SPT hook attributes. It calls `GetTargetMethod()` for each patch, checks for native method pointer fields on all 46 EFT targets and binds each hook to its target overload. It flags inherited lookups, generic targets and methods marked as inlined. The target table checks the insurance and equipped gear hooks independently because both use `IsInteractive`. [Binding tests](../Tests/ClientPatchTests.cs) · [Patch inventory](PATCHES.md)

The [preview tag tests](../Tests/PreviewTagLayoutTests.cs) run the [layout code](../Client/PreviewTagLayout.cs) with a managed panel and item context. They resize the same preview twice, restore its original anchors, size and position on disposal or reuse, and check that a late disposal leaves the next item alone. These checks cover saved layout state. Visual placement still needs an in-game check.

### Client contract checks

The build supplies `-SPTPath` and `-ClientAssembly`. To run the checks independently after a build, restore the pinned PowerShell host and run the script from the repository root.

~~~powershell
dotnet tool restore
$client = 'Client/bin/Release/net10.0/Liquidwarp-Catalogue.Client.dll'
dotnet tool run pwsh -- -NoProfile -File Tests/Test-Contracts.ps1 -SPTPath $sptPath -ClientAssembly $client
~~~

The script round-trips profile data with SPT’s serializer, checks the installed wrapper signatures, and verifies native call sites for profile activation, inventory delivery, picker rows and trader payment. With a client DLL, it flags cleanup callbacks compiled as `AddDisposable<System.Action>` and checks the grid-address filter for loose spares, native container casts in preset matching, compiled preset hooks, F12 configuration and insurance eligibility. [Contract script](../Tests/Test-Contracts.ps1)

NUnit exercises the equipped gear rules with both EFT rejection keys, including helmet cases, weapon-only Edit Build, Workbench denial, locked slots and nested items. It also spawns a 6B43 and an A18 with their front plates unlocked, checks the integral panels and requests the plates separately. The contract script checks that a saved gear preference takes precedence over the former weapon preference. [Menu tests](../Tests/ClientDecisionTests.cs) · [Spawn tests](../Tests/ProgressionTests.cs) · [Config tests](../Tests/Test-Contracts.ps1)

The contract checks also trace the native preview completion delegate through to the fitted slot draw. The row postfix must check the native editor type. In a requested UI session, open the same item in Edit Build and live Modding. Check fitted slots and dropdown rows in each screen. Only Edit Build should change availability icons. [Edit Build hooks](../Client/EditBuildCarts.cs)

If a later build changes a checked RVA or instruction, inspect the new native call path before updating its expected bytes. [Native call-site checks](../Tests/Test-Contracts.ps1)

Use in-game checks for Harmony detours, Unity layout and F12 controls, native loadout planning, slot conflicts, network acknowledgements and cleanup after assembly.

## In-game verification

With **Modify equipped gear** enabled, equip a rifle and keep a second copy in the stash. Remove and refit a vital part in Inspect, swap it in Modding, then open Edit Build from the equipped rifle and assemble a compatible preset. Check that the same receiver stays equipped and the spare remains untouched. [Equipped gear hooks](../Client/EquippedGear.Patches.cs)

Quick-spawn body armor with a removable front plate slot. Open Modding while wearing it, fit an unlocked plate and swap it for a loose spare. Confirm the same carrier stays equipped and integral panels stay locked. Repeat with an armored rig. Fit a compatible visor to an equipped helmet in Modding. Verify that only the rifle offers Edit Build. Disable **Modify equipped gear** and reopen each menu to check EFT’s restrictions. Check item and slot locks, an in-raid inspection and a PMC without Workbench access when early access is disabled.

For a requested UI check, pass the target SPT installation’s root to the session runner with `-SPTPath`. The runner installs Catalogue there and uses that installation for the session. Installation preserves an existing server [settings.json](../Server/settings.json) and the client’s F12 configuration. Before a default-settings run, compare the server file with the linked copy and check the [F12 defaults](DESIGN.md#gameplay-switches). [SPT UI session skill](../Skills/spt-ui-session/SKILL.md)

To check an unlocked holographic sight, use an MPX Gen 1 upper with an empty optic slot and an earned EOTech XPS3-0. Remove the last loose copy of the sight, then open that slot in **Modding**. Expect one XPS3-0 choice and no new item from browsing. Select it and verify that one copy is fitted. Reopen the slot to check that the fitted sight suppresses its duplicate. In **Edit Build**, selecting the same sight for an empty slot should change only the plan until assembly.

For a weapon in the main stash with three compatible mounts, fit an unlocked laser to the first mount and remove any loose spares. Open the second mount and verify the laser shows its usual name with no **Spawn** prefix. Select it, then select the same model on the third mount. Verify three distinct item IDs are fitted and the first laser retains its ID and mount. Repeat with the weapon equipped. With one matching loose spare available, select its ordinary row and verify its ID moves from the stash to the empty mount while the fitted lasers stay in place.

Repeat the live Modding check by replacing a fitted handguard with a catalogue handguard. Close Modding, reload the profile and verify that both the sight and replacement handguard persist. The inventory queue should move or swap the issued stash IDs. A move from Catalogue’s synthetic `HideoutProduction` owner indicates a preview reached the queue.

For a delayed replacement, fit a mount with an optic and request an unlocked replacement. Change **Automatically discard replaced parts** while the grant is pending. Test both directions. Each time, verify the original mount and optic remain fitted and the new mount stays in the stash. Repeat with an unchanged setting to check the usual swap.

## Automated UI smoke tests

Run the seven menu checks below when an automated UI suite is requested, or just the named cases for a narrower request. Use default Catalogue client and server settings throughout.

Use a verified disposable PMC with room in the main stash. For the equipment and build cases, acquire the listed gear and compatible parts ahead of time. The [gear delivery helper](../Skills/spt-ui-session/scripts/Send-UiTestGear.ps1) can supply missing fixture gear. Claim it to earn the unlocks. Leave the weapon and armor slots free to equip the chosen models. For purchases, use a PMC with access to the relevant market and enough money to buy twice. Reserve a different unearned, spawnable single-item model for each market, with stock and purchase allowance remaining after the first buy. A **+** alone is insufficient because a weapon without a usable standard build keeps that badge even after purchase.

| Case | Action | Pass when |
| --- | --- | --- |
| SM-01 · Spawn-equip a weapon and swap an attachment | From **Character → Gear**, choose **Spawn** for an unlocked weapon with a fitted non-magazine attachment. In **Modding**, replace that attachment with a compatible loose stash part. | The spawned weapon is equipped with the replacement. The stash has one fewer loose replacement, no additional loose copy of the displaced part and no extra weapon. |
| SM-02 · Spawn-equip armor and swap a plate | From the body armor slot, choose **Spawn** for unlocked armor with a removable plate slot. Verify the slot starts empty. Open **Modding** while wearing the armor, fit a plate and replace it with a different compatible loose stash plate. | The spawned armor is equipped with the replacement plate. Compared with immediately before the swap, the stash has one fewer loose replacement and no additional loose copy of the displaced plate. |
| SM-03 · Assemble an owned weapon | Open **Edit Build** on a weapon in the main stash. Replace one fitted non-magazine attachment in the plan with a loose compatible stash part and click **Assemble**. | The same stash weapon now has the planned part fitted. There is one fewer loose replacement, no additional loose copy of the displaced part and no additional weapon. |
| SM-04 · Spawn a standalone weapon build | From bottom-menu **Builds**, open an unlocked weapon plan such as the default M9A3. Leave the receiver unselected and click **Assemble**. | The main stash contains one additional weapon matching the plan, with its planned parts fitted. |
| SM-05 · Buy an unlock from a trader | At a non-Fence trader, buy one unearned item marked **+**. Select the same in-stock offer again. | One item arrives. The offer shows **NLCKD** and **Deal** is disabled for a second purchase. |
| SM-06 · Buy an unlock from the flea | On the flea, buy one unearned item marked **+** from a simulated seller. Check a remaining offer for the same model. | One item arrives. The remaining offer shows **NLCKD** and its purchase button cannot open a second purchase. |
| SM-07 · Spawn spare magazines | Count loose M9A3 17-round magazines in the main stash. Fit an unlocked one to a stashed M9A3. Right-click the pistol, check for **Spawn spare magazines**, then dismiss the menu. Equip the pistol, reopen its menu and choose the action once. | The action appears in both menus. Dismissing it leaves the count unchanged. Choosing it adds three empty magazines of the fitted model to the main stash and leaves the original fitted. |

## Record results

Check the affected gear and loose stash counts in the game before and after each action. Record one row per selected case in the runner’s report with **Pass**, **Fail** or **Blocked** and the observation. If the PMC lacks a required item or market, record the missing prerequisite and continue independent cases. Use the runner’s archived saves or logs to investigate an unclear result. [Session reporting](../Skills/spt-ui-session/SKILL.md#finish-the-suite-report)

The [session runner](../Skills/spt-ui-session/scripts/Invoke-UiSession.ps1) counts `Native crash` and `Unhandled exception, the process is ending` as possible errors even on warning lines. After an unexpected exit, inspect the end of the archived `BepInEx/LogOutput.log` for the faulting module and offset. If the client exited before BepInEx logged anything, check `tushonka.log` in the run folder. The runner collects changes to the startup log from the game root with the same redaction and diagnostic counts as the other logs.

## Manual menu checks

The following scenarios are available for targeted manual verification.

### UI-16 · Insurance

Use one uninsured, normally insurable starter item, such as the M9A3. Equip it so the same item appears in the pre-raid equipment list. Use the same PMC, map and raid settings for both passes. Pick an insurance-enabled map such as Customs.

1. Record the original value of **F12 → Catalogue → Insurance → Disable insurance**, then turn it **off**. Reopen the item’s context menu. **Insure** should be available. Dismiss the menu.
2. From the main menu, choose the PMC and advance through raid preparation using **Next**. The insurance screen should appear. Select the item, verify that it offers an insurance quote, then deselect it. Choose **Next** and record the title of the following pre-raid screen. Back out to the main menu before starting a raid.
3. Turn **Disable insurance** **on**. Reopen the same item’s menu and verify the **Insure** row is absent. Repeat the same raid preparation. **Next** should take you directly past insurance to the screen recorded in step 2. Verify its title and that you can back out.
4. Record the item, the **Insure** action state, and the observed screen sequence for each setting in the suite report. Restore the original F12 value.

### UI-09 · Trader sales and flea listings

Use an unlocked, otherwise listable item such as an empty M9A3 magazine, plus an ordinary saleable item such as loose M882 ammunition. Use Found in Raid copies if the installation requires them. Choose a trader who buys both. Verify that both Catalogue sale switches start on under **F12 → Trading**. Reopen the affected screen after changing a switch so EFT binds fresh quotes and selection states.

| Trader sales protection | Flea listing protection | Trader Sell tab | Flea Add Offer |
| --- | --- | --- | --- |
| On | Off | The trader refuses the magazine and quotes the ammunition. | The magazine and ammunition can each be selected. |
| Off | On | The trader quotes the magazine and ammunition. | The magazine cannot be selected. The ammunition can. |

Check the trader quote by trying to stage each item, then clear the sale table. In Add Offer, check which item EFT selects. Cancel the offer, leave the items in the stash and restore both switches to on. Record each market independently if the installation disables player listings.

### UI-12 · Craft fixture

For a manual craft unlock check, note the price of an unearned Module-3M at Skier. Collect the prepared armor at the Lavatory and return to Skier. One armor should arrive and the same offer should show **NLCKD** with **Deal** disabled.

From the checkout root in PowerShell 7.6+, set `$sptPath` to the target installation’s root. Preparation stops the server before the fixture edits the seeded PMC. Use the printed session folder for `$run`. [Craft setup](../Tests/Initialize-UiCraft.ps1)

```powershell
$runner = './Skills/spt-ui-session/scripts/Invoke-UiSession.ps1'
& $runner -SPTPath $sptPath -PrepareOnly
$run = 'reports/ui-<timestamp>/<printed session folder>'
./Tests/Initialize-UiCraft.ps1 -RunDirectory $run
& $runner -SPTPath $sptPath -ResumeRun $run
```

## Checks covered by fixtures

The following checks run as part of the [offline test suite](#build-and-offline-tests).

| Feature | Offline verification |
| --- | --- |
| Purchases and sales | The contract script verifies EFT’s native validation, currency exchange and purchase call sites. Server tests use the stock battle-pass helper when resolving trader offers and check Fence’s payout for a Scav loadout. [Client contracts](../Tests/Test-Contracts.ps1) · [Sale tests](../Tests/SaleTests.cs) |
| Stash and progression | NUnit exercises ownership, rollback, replay, examination and saving. The loyalty test uses the installed Prapor definition. The profile-list tests pause a clone during a concurrent inventory request, exercise the reverse order and check gate release after a clone failure. Progression tests measure allocations across 100 unchanged scans of 300 optics, then replace one optic to check direct grants. [Profile list](../Tests/ProfileLoadTests.cs) · [Progression](../Tests/ProgressionTests.cs) · [Cleanup](../Tests/StashCleanupTests.cs) · [Persistence](../Tests/IntegrationTests.cs) |
| Replacements and inserts | The delayed grant test checks both directions of a discard setting change and the two unchanged cases. A modded attachment fixture compares standalone issuance with the standard recipe, including the locked insert and its parent. [Client decisions](../Tests/ClientDecisionTests.cs) · [Weapon recipes](../Tests/WeaponRecipeTests.cs) |
| Presets and assembly | NUnit checks matching receivers, chambered rounds, packed layouts, plate condition, mixed magazine loads, incomplete rigs, assigned bodies, loose mounts, shopping carts and standalone slot trees. The contract script checks the preset hooks and requires a successful slot simulation before a preview click requests gear. Verify actual transfers and armored rig conflicts in-game. [Preset cases](../Tests/EquipmentPresetTests.cs) · [Inventory fixtures](../Tests/PresetInventory.cs) · [Client contracts](../Tests/Test-Contracts.ps1) · [Batch supplies](../Tests/ClientDecisionTests.cs) · [Placement](../Tests/ProgressionTests.cs) |

## Human raid checks

Record requested PMC and Scav raids, including their post-raid screens, as **Skipped** in automation with the reason **Human raid required**. Exclude them from automated pass and fail totals.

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
