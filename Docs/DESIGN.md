# Catalogue design

The server records which templates each PMC has earned and creates physical items. The client uses a snapshot of what the server can issue to extend EFT’s menus. Losing the last copy leaves the unlock intact.

[Unlocks](#what-earns-an-unlock) · [Inventory changes](#inventory-changes) · [Equipment](#equipment-and-weapon-builds) · [Supplies](#supplies) · [Trading](#trading) · [Verification](#verification) · [Patch inventory](PATCHES.md)

## What earns an unlock

[Discovery](../Server/Discovery.cs) starts at PMC equipment, the stash, sorting table, weapon stands, equipment preset stand and Place of Fame. It follows fitted and packed items through nested containers, even when a container’s category is disabled. Pending mail and Scav gear qualify only as items transfer to the PMC. A scan during transit can credit items carried between maps.

The [server hooks](../Server/Lifecycle.cs) scan on profile reads, before each inventory command and after each warning-free result. This captures a claim followed by a discard in the same batch. Catalogue reads also pick up direct grants. The preliminary scan can overestimate ownership, so ordinary discovery credits only items reachable from those roots and their eligible recipe parts.

### Item categories

[Server settings](../Server/settings.json) apply at startup, before [gear definitions](../Server/GearDefinitions.cs) cache eligibility. Each [category](../Shared/GearCategories.cs) defaults to enabled. Both sides exclude quest items, built-in inserts and weapons with `weapClass` set to `specialWeapon`. The class check distinguishes special weapons from ordinary launchers with the same parent.

| Category | Requirement in one inventory snapshot |
| --- | --- |
| `gear` | One weapon, melee item, attachment, magazine, removable plate or wearable, in any condition. A weapon also earns the eligible parts of its standard build. |
| `ammunition` | `ammoStacks × StackMaxSize` grenades or rounds of the same template. Stock grenades stack to one. Rounds count across loose stacks, magazines and chambers. Sealed boxes and their contents contribute nothing. A box with one unambiguous cartridge type inherits that round’s unlock and examination. |
| `consumables` | `consumableStacks × StackMaxSize` pristine units of the same medical item, food or drink. Each full-condition stack contributes its actual quantity. Missing resource data means full. [Condition checks](../Server/GearDefinitions.Condition.cs) exclude used items, including drinks with the `Resource` values Fence can supply. |

[Server settings](../Server/ServerSettings.cs) require positive integers under `unlockThresholds`. Each omitted threshold defaults to 5. The server sends both counts with every catalogue read so the [unlock hints](../Client/ItemUnlockTab.cs) reflect the current requirements even when the ledger revision stays the same. Changes affect discovery and manual resets. Existing unlocks and spawn quantities stay unchanged.

Disabling a category suspends discovery, issuance, restoration and cleanup for those items. Existing unlocks survive. With gear disabled an owned weapon can still offer ammunition. With ammunition disabled spare magazines arrive empty.

### Earned and issuable items

The [ledger](../Server/UnlockLedger.cs) stores earned template IDs, a revision and the latest spawn and cleanup receipts under `net.liquidwarp.catalogue` in `SptProfile.SptData`. This keeps unlocks with the inventory through saves, restores and wipes. It retains IDs for missing templates.

The [catalogue response](../Server/GearService.cs) lists only enabled unlocks with a usable recipe in `Templates`. A receiver without a viable build stays earned but unavailable. `Examined` can include it. New unlocks that need examination get unread PMC and Scav handbook entries. The client learns missing entries without awarding examination XP.

[Weapon recipes](../Server/WeaponRecipes.cs) prefer a usable SPT default preset, then a complete cash or barter offer from a non-Fence trader, then a functional bare receiver. Rank trader builds by fewest fitted parts, lowest loyalty level, then ordinal slot paths and template IDs. This keeps the result independent of offer IDs and restocks. Standard builds require compatible parts and all vital slots, with empty magazines, chambers and grids.

The server caches one standard build per receiver and sends its template IDs, parent indices and slots for previews. Restoring a ledger or requesting a full catalogue reconciles new standard parts for earned weapons. [Item creation](../Server/GearDefinitions.cs) supplies locked integral armor inserts with their carrier and writes repair data only for positive maximum durability. Removable plates need separate unlocks and start unfitted.

## Inventory changes

### Synchronization and receipts

1. [GearService](../Server/GearService.cs) serializes profile reads, catalogue reads and inventory batches per session. The gate spans the synchronous profile clone and waits for asynchronous batches to finish. SPT’s save lock protects changes to the live profile.
2. [GearClient](../Client/GearClient.cs) preloads the PMC snapshot at menu entry and refreshes it on relevant screen changes and deliveries. Predicted mail moves and changes to rounds, stackable grenades or stackable consumables require a queue flush before reading. A new session clears cached choices. An unchanged revision skips template lists, but changed categories force a full read before [replacing the snapshot](../Client/GearClient.Items.cs).
3. [SpawnSession](../Shared/SpawnSession.cs) allows one pending grant and rechecks each requested unlock. The [server](../Server/SpawnBatch.cs) checks eligibility and recipes for every line. **Ordinary gear grants trust the client’s unlock check.** Supplies, copied magazine loads and explicit weapon builds also undergo server-side unlock checks.
4. [Spawn and assembly](../Server/Routers.cs) stage the entire batch with fresh IDs. Unless targeting a specific supply grid, every item must fit in the main stash. A placement failure publishes nothing. `spawnedGearFoundInRaid` defaults to false. SPT applies it to new gear and fittings and omits the flag for rounds. Grid grants set it directly.
5. The server saves inventory and receipt together before acknowledging. The client uses `SendOperationRightNow` because a queued callback can precede transmission. After EFT applies `ProfileChanges`, the client compares [request data](../Shared/GearProtocol.cs) against `/catalogue/receipt` and locates the returned IDs before equipping or fitting anything.
6. An identical sequence and payload reuse the last receipt. Stale or conflicting requests fail. After an uncertain result, check the receipt before retrying. An advanced sequence stops the retry. Missing IDs require a profile reload. Receipt reads retry pending saves without scanning inventory.

The revision advances when the earned set changes, even at the same count. The [F12 Debug actions](../Client/Settings.cs) run through the inventory queue for the confirmed PMC out of raid. **Unlock all eligible** bypasses supply thresholds without creating items. **Reset unlocks** replaces the entire set, including disabled categories, with one ownership scan. It preserves handbook entries and receipts. Reset remains available with all categories disabled and invalidates the client revision until a full read succeeds.

### Restoration

With `restoreUnlockedItems` enabled, discovery sees the original condition first. [Restoration](../Server/GearDefinitions.Condition.cs) repairs issuable unlocks and matching integral panels, clears face shield hits and refills remaining uses. It preserves round counts, fire modes and Found in Raid status.

- **Full pass** after successful login and after final PMC raid losses, before the raid save. Map transfers, Scav raid results and ordinary profile reads preserve condition.
- **Inventory batches** restore only surviving PMC items in the new or changed lists and successful predicted uses or transfers. The [action hook](../Server/Lifecycle.cs) captures transferred trees immediately because later moves can change their contents. The output hook merges corrections before SPT clones the response.

Buying a full kit unlocks its model. An earlier partial kit waits until affected by a later action or a full pass. Consumed and discarded items stay gone.

### Stash cleanup

The [broom](../Client/StashDiscardButton.cs) requires an enabled category and confirmation in the active PMC stash. [Cleanup](../Server/StashCleanup.cs) searches main stash grids recursively. EFT locks protect an entire subtree. If a container must stay, its grids can still yield individual items. Fitted parts stay with their parent.

Each discarded root counts once. The entire tree must be issuable except for matching integral inserts and loaded rounds. Cleanup removes issuable rounds and returns other loaded rounds from chambers, cartridge slots and cylinders to the main stash. Loose unearned rounds protect their container.

Ordinary discards free space first. Each loaded tree gets a trial removal, grouping returned rounds by state, including Found in Raid, up to stack limits. If any stack fails to fit, that tree and its insurance stay intact. The cleanup receipt records a sequence, request ID, deleted roots and returned stack IDs. Replay uses those deletions and surviving returned stacks, so it cannot discard later acquisitions or unload twice.

## Equipment and weapon builds

[Previews](../Client/PreviewRows.Factory.cs) use detached EFT owners for hover, comparison and simulation. Moving a preview directly would submit an invalid source owner. [Selectors](../Client/Selectors.cs) simulate again on click, request a real stash copy and verify the screen lifetime, slot and previous occupant by [native identity](../Client/NativeIdentity.cs). If the visit ends or installation fails, the new copy stays in the stash.

[Duplicate filtering](../Client/PreviewRows.cs) preserves EFT’s choices and appends compatible previews.

| View | What hides a preview |
| --- | --- |
| Equipment picker | A matching item in the selected slot. A stash copy remains available alongside **Spawn**. |
| Live Modding | A matching fitted item in that slot or a matching loose stash choice. Plates must match current and maximum durability. Magazines always offer an empty copy. |
| Edit Build | The template already appears in the slot or dropdown. Reopening a dropdown picks up catalogue changes. |

### Matching and equipment presets

[SameBuild](../Client/PresetItems.cs) compares quantities, fitted slots, grid positions and rotations, and round order recursively. Identical adjacent rounds can span multiple stacks. An empty plan chamber accepts a chambered round, including in a fitted launcher. A specified round must match. Magazines and cylinders keep their exact load checks. Condition and Found in Raid stay with the physical item.

[Preview and Equip](../Client/EquipmentPresets.cs) use the same [search and transfer rules](../Client/PresetItems.Patches.cs) for covered stash entries. Move a complete match intact. Leave differently configured gear assembled. Loose supplies may come from the stash, sorting table or storage cases within either. EFT handles disabled entries and mannequin storage.

Equip simulates the loadout and offers shopping for locked shortages before issuing anything. **Equip available** supplies only entries it can complete. The batch includes bare receivers and assigns new bodies to specific entries, even for duplicate templates. A catalogue refresh redraws the idle preset and restores its tab. During application EFT’s input lock prevents a redraw.

### Edit Build

Browsing and saving a plan create nothing. [Assembly](../Client/BuildAssembly.cs) checks the current screen, body, plan and plan hash after waits. The two paths share a busy flag.

- **No body selected, receiver unlocked.** Skip the automatic body picker. Explicit selection still works. [Standalone assembly](../Client/StandaloneBuild.cs) requests one fresh fitted weapon. The player can search for locked parts or omit them and their children. Stop if omissions leave only the receiver. The server validates compatibility but permits missing vital parts in an explicit plan.
- **Owned body selected.** [Supply counting](../Client/BuildSupplies.cs) consumes installed parts first, then usable loose stash copies in assembly order. Only a chosen copy can supply its children. Each copy counts once. Issue unlocked shortages, refresh EFT’s available parts and check again. Remaining locked parts open the missing-items prompt. An unusable issued part stops assembly with a warning.

[Availability icons](../Client/EditBuildCarts.cs) consider unlocks alone for a new standalone weapon. For an owned body, substituting a dropdown choice reserves copies needed elsewhere in the plan. Only a missing, locked part needs EFT’s trader availability check.

### Replaced parts

Unlike stash cleanup, automatic discard can remove an unearned part. It requires gear support and a ready catalogue.

- [Live Modding](../Client/Selectors.cs) stows a loaded magazine or a part being kept. A swap can use the incoming part’s freed stash cell. With discard enabled, try the sorting table, stash or incoming grid address, then discard only if the removed part is still there and eligible. **NONE** can discard directly from the slot. Locked contents block a swap.
- [Owned assembly](../Client/BuildAssembly.cs) records the original fittings, excluding loaded magazines and cylinders. Only after success can it discard a loose part in the main stash whose entire tree consists of those recorded parts and contains no locks or loaded magazines. This protects refitted optics and unrelated items returned from the sorting table.

## Supplies

The [grid menu](../Client/SupplyMenu.cs) captures an empty cell, grid identity and visit lifetime. [Categories](../Client/SupplyMenu.Choices.cs) follow localized handbook ancestry with a template fallback. [Choices](../Client/SupplyMenu.Presentation.cs) use template keys so duplicate captions remain selectable. Only Catalogue’s supply and weapon ammo menus balance choices into [columns](../Client/SupplyColumns.cs) of up to 12 rows.

[Grid requests](../Client/Supplies.cs) specify one consumable or throwable, parent ID, grid slot and cell. The client checks compatibility and secure-container perks. [Server placement](../Server/SupplyPlacement.cs) checks ownership, locks, filters and capacity per grid. It tries the clicked origin in both orientations, then the nearest fitting footprint, preferring one that covers the click. If nothing fits, the request fails without switching grids.

| Action | Grant and follow-up |
| --- | --- |
| [Spawn ammunition](../Client/Ammunition.cs) | Three full stacks of a compatible unlocked round in the main stash. |
| [Load ammo](../Client/Ammunition.Loading.cs) | Fill the remaining capacity. Recheck magazine lock, compatibility, space and availability of each delivered loose stash stack before loading. |
| [Magazine presets](../Client/MagazinePresets.cs) | Filter unlocked rounds only while shopping. Evaluate a separate selection for loading. Supply exact shortages only if every missing round is unlocked, then let EFT check stock again. |
| [Spare magazines](../Client/SpareMagazines.cs) | Recheck the fitted detachable magazine’s ID. Issue three copies for 1×1, two for 1×2 or 1×3 in either orientation, otherwise one. The server preserves unlocked round order, compacts cartridge indices per slot and retains cylinder slot IDs. |

## Trading

The [client switches](../Client/Settings.cs) default to on and apply across profiles on that installation. The four market protections operate independently in EFT’s UI. SPT handles direct submissions, existing listings, quest hand-ins and Scav **Sell All**. [Quest objectives](../README.md#quest-notes) that require a trader sale still depend on that sale passing the client checks.

| Decision | Which items matter |
| --- | --- |
| [Inventory **+**](../Client/ItemUnlockTab.cs) | Show after the first snapshot if the searched item or any eligible fitted part is missing. Hover counts missing fitted copies. Skip packed cargo, loaded rounds and integral inserts. PMC and Scav raids use the cached PMC snapshot. |
| [Trader](../Client/TraderPurchases.cs) or [flea](../Client/FleaPurchases.cs) purchase | Block when the root and all eligible fitted parts are issuable. Ignore barter payment. Direct Fence purchases are exempt. Flea protection covers all sellers. Traders replace the price with **NLCKD**. The flea keeps the price and marks the purchase button. |
| [PMC sale or new listing](../Client/GearSales.cs) | Reject the whole batch if any item, fitting or packed content is issuable. Include Fence. Check originals behind staged trader clones and retry later if eligible gear awaits a catalogue read. |

Purchases wait during the initial read. Later reads hold offers with [covered roots](../Client/GearClient.Items.cs). A failed first read permits normal purchases. Later failures retain the last snapshot. Recheck before currency conversion and submission, rejecting the entire flea selection if any offer is blocked. A later refusal cannot reverse an earlier conversion.

[Trader loyalty](../Server/ServerSettings.cs) is independent. By default the server sets `MinSalesSum` to zero on all loaded tiers, including custom traders. Level, standing, quest gates and recorded turnover remain intact. Restoring thresholds can lower a tier on recalculation.

## Client compatibility

The [plugin](../Client/Plugin.cs) requires SPT Core and Custom and registers injected types before patching. When changing these hooks on EFT 48982, check the [native call sites and compiled code](../Tests/Test-Contracts.ps1).

- EFT inlines the inventory menu constructor, magazine shopping helper and live dropdown helpers. Check the native menu type in the shared base constructor, filter `FindAmmo` only during shopping and intercept the concrete `WeaponModdingManipulation.Select` override for both hover and click.
- Edit Build and Modding share a generic screen base. Scope supply counts to the concrete preview completion callback or dropdown draw. Resolve the editor from each row and restore the enclosing draw in a finalizer.
- [Early Workbench access](../Client/WorkbenchAccess.cs) supplies the weapon modification bonus out of raid and listens for later bonus loss on the taskbar. [Equipped editing](../Client/EquippedGear.cs) overrides only equipped-item denials for directly worn, unlocked gear in an unlocked slot. Edit Build requires a weapon. [Inspect and live Modding](../Client/EquippedGear.Patches.cs) also clear weapon slot restrictions while respecting explicit slot locks.
- EFT inlines the raw item insurance check. [Disable insurance](../Client/Insurance.cs) covers the menu caller, wrapped item overload and pre-raid screen. Existing policies remain with SPT.
- Use `AddDisposable(destroy: ...)` for screen cleanup. Restore pooled controls on reuse. EFT retains button delegates after the [missing-items prompt](../Client/MissingItemsPrompt.cs) closes, so each prompt releases its own actions on close.

## Verification

Run [`./build.ps1 -Test`](../build.ps1) from the repository root for [NUnit](../Tests/Catalogue.Tests.csproj), [patch binding](../Tests/ClientPatchTests.cs) and [native contracts](../Tests/Test-Contracts.ps1). Recheck the native caller before changing expected instructions. Supplement the offline tests with these in-game checks.

| Area | Check |
| --- | --- |
| [Progression](../Tests/ProgressionTests.cs) and [categories](../Tests/CategoryTests.cs) | Claim a modified weapon and verify actual and [standard](../Tests/WeaponRecipeTests.cs) parts. Reset with a disabled category, re-enable it and check that only owned items return. Switch PMCs during a pending read. |
| [Persistence](../Tests/IntegrationTests.cs) and [restoration](../Tests/InventoryRestorationTests.cs) | Lose a grant reply, reconnect and verify a single copy. Check a partial kit, a damaged Scav transfer and wear across PMC transit and [final raid save](../Tests/ProfileLoadTests.cs). |
| [Cleanup](../Tests/StashCleanupTests.cs) | Cancel, then confirm with a locked case, mixed loaded rounds and insufficient space. Verify retained trees, returned round counts and Found in Raid flags after reload. |
| [Badges](../Tests/InventoryBadgeTests.cs) and menus | Fit and remove the last missing optic. Reuse the tile with a mastery bar. Check hover, drag and right-click. Try Workbench, equipped editing and insurance switches independently. |
| [Selectors](../Tests/ClientDecisionTests.cs) and [presets](../Tests/EquipmentPresetTests.cs) | Block an equip, then close a picker during delivery. Alternate two builds of one receiver and check IDs and chambered rounds. Compare standalone and owned assembly with repeated parts, a full stash and both discard settings. |
| [Supplies](../Tests/SupplyTests.cs) and [menus](../Tests/SupplyMenuTests.cs) | Unpack a box across the unlock threshold. Test duplicate captions, a scrolled grid, separate pockets and a restricted nested case. Apply a mixed magazine preset with one locked shortage from both entry points. |
| [Sales](../Tests/SaleTests.cs) and [loyalty](../Tests/TraderLoyaltyTests.cs) | Compare fitted and packed items, Fence and flea offers. Change protections during approval and after staging a mixed sale. Check Scav payout and a trader with positive turnover requirements. |
