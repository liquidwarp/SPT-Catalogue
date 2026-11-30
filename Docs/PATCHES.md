# Harmony patch inventory

Catalogue patches up to **52 runtime targets** (including **4 mod compatibility patches**). The player plugin patches 46 EFT targets, including one for text-row compatibility, and 3 additional targets when Choo² Trader Modding is installed. The server patches 3 SPT targets. A target with multiple hooks counts once. Compatibility-only rows are marked **Mod compatibility**. [Client registration](../Client/Plugin.cs) · [Server registration](../Server/Lifecycle.cs)

## Server ownership scans

Gear earns unlocks when a scan finds it in the PMC’s equipment, stash, sorting table, or supported hideout displays, including nested contents. Each new unlock also examines the template for the PMC and Scav. Scav loot qualifies after transfer to the PMC. Catalogue reads also trigger a scan. The client checks that it is out of raid before sending a spawn request, and the server handles the grant through an SPT item-event route. [Lifecycle patches](../Server/Lifecycle.cs) · [Discovery](../Server/Discovery.cs) · [Gear service](../Server/GearService.cs) · [Routes](../Server/Routers.cs)

| Patch | Target | Hook | Feature |
| --- | --- | --- | --- |
| `ProfilePatch` | `ProfileCallbacks.GetProfileData` | Prefix | Scans the PMC’s holdings before SPT clones the profile for the client. [Source](../Server/Lifecycle.cs) |
| `InventoryBatchPatch` | `ItemEventCallbacks.HandleEvents` | Prefix + postfix | Acquires the profile lock before an inventory command batch and releases it when the asynchronous batch finishes. Catalogue reads and other batches wait until the inventory changes are complete. |
| `InventoryActionPatch` | `ItemEventRouter.HandleItemEvent` | Prefix + postfix | Scans ownership before each command and again after a warning-free result. Associates spawn, cleanup and catalogue warnings with their commands. [Source](../Server/Lifecycle.cs) |

## Client inventory unlock tabs, Workbench access, and spare magazines

The main menu loads the PMC’s catalogue for inventory tiles in and out of raid. The Workbench and magazine actions apply out of raid. [Unlock tabs](../Client/ItemUnlockTab.cs) · [Workbench access](../Client/WorkbenchAccess.cs) · [Spare magazines](../Client/SpareMagazines.cs)

| Patch | Target | Hook | Feature |
| --- | --- | --- | --- |
| `MenuCataloguePatch` | `MainMenuShowOperation.InventoryController` setter | Postfix | Preloads the PMC catalogue and subscribes to inventory additions and screen changes. Editor entry binds the current dropdown and starts a catalogue read. Opening mail or receiving gear that could unlock refreshes visible **+** tabs. An open non-Fence Buy tab waits for the delivery read. [Menu hook](../Client/ItemUnlockTab.cs) · [Catalogue refresh](../Client/GearClient.cs) |
| `ItemUnlockTabPatch` | `GridItemView.UpdateInfo` | Postfix | Shows **+** when the item or an eligible fitted part is missing from the PMC’s spawnable catalogue. Hover shows the base item’s unlock status and, when present, the count of fitted attachments not yet unlocked. [Source](../Client/ItemUnlockTab.cs) |
| `ItemUnlockTabPatch.Mastery` | `SlotItemView.ValidateMastering` | Postfix | Repositions the tab after layout when the equipment slot shows or hides its weapon mastery bar. [Source](../Client/ItemUnlockTab.cs) |
| `WeaponModificationBonusPatch` | `BonusController.HasBonus` | Postfix | With early access enabled, grants the weapon-modification bonus for the stash context menu, making Modding and Edit Build available before Workbench construction. |
| `EditBuildTaskBarPatch` | `MenuTaskBar.BonusChangedHandler` | Prefix | Supplies the same active bonus to the taskbar’s separate event handler so the bottom-menu Edit Build button is available. |
| `SpareMagazines` | `InventoryItemContextInteractions(ItemContext, ItemUiContext, CompoundItem[], Action)` constructor | Postfix | Adds **Spawn spare magazines** to an owned weapon with an unlocked detachable magazine fitted. Rechecks the fitted model on click and issues empty copies to the main stash. A 1×1 gives three, a 1×2 or 1×3 gives two in either orientation, and other shapes give one. |

## Client equipment-slot picker

The picker displays a catalogue entry as a preview. Selecting it requests a real item for the main stash, then equips that copy. [Selector patches](../Client/Selectors.cs)

| Patch | Target | Hook | Feature |
| --- | --- | --- | --- |
| `StashPatch` | `InventoryScreen.Show(InventoryScreenController)` | Postfix | Refreshes the catalogue on entry. Places the **Discard unlocked gear** white broom tab directly below Lock in the accessible out-of-raid PMC stash and updates its visibility when the F12 setting changes. [Stash hook](../Client/Selectors.cs) · [Discard tab](../Client/StashDiscardButton.cs) |
| `EquipRowsPatch` | `EquipItemWindow.GetAvailableItems` | Postfix | Refreshes the catalogue when opening the picker. Appends compatible unlocked previews after all owned choices, including matching stash copies. A matching item already equipped in the selected slot hides its preview. Weapons use their standard build, and an equipped round may occupy an empty preview chamber. [Row filter](../Client/Selectors.cs) · [Matcher](../Client/PresetItems.cs) |
| `EquipPreviewTagPatch` | `EquipItemWindow.RefreshItemViews` | Postfix | Places the full-size **Spawn** tag at the upper left of grid and list previews in EFT’s native draw order. Restores the tag panel when EFT releases the row and hides the empty-list message when previews are available. [Source](../Client/Selectors.cs) |
| `TextOnlyPickerRowPatch` | `TextOnlySelectableSlotItemView.NewTextOnlySelectableSlotItemView` | Prefix + finalizer | **Mod compatibility** (Foldables and other item-view hooks). Always registered on EFT. Supplies an inactive image to mod callbacks while EFT binds a text row that lacks artwork and clears it when binding exits. [Source](../Client/TextOnlyPickerRowPatch.cs) |
| `EquipAvailabilityPatch` | `EquipItemWindow` implementation of `SelectableItemContext.ISelectionContext.IsActive` | Prefix | Disables previews until the catalogue is ready for this inventory. EFT checks equip availability and provides the conflict tooltip for ready previews. [Source](../Client/Selectors.cs) |
| `EquipSelectionPatch` | `EquipItemWindow.ItemSelectedHandler` | Prefix | Rechecks catalogue readiness and simulates equipping the preview on click. A successful check requests one copy, then passes it to EFT’s equip action if the window, slot, and previous item still match. [Source](../Client/Selectors.cs) |

## Client Modding and Edit Build

Live Modding fits a physical attachment. Edit Build lets the player plan a weapon and request a fully fitted new weapon in standalone Builds or supply missing unlocked parts for an owned weapon when they click **Assemble**. Both editors append compatible catalogue rows in EFT’s native dropdown-open event. Live Modding keeps EFT’s owned choices and skips a duplicate catalogue build when the fitted part or an offered stash copy matches it. For removable armor plates, a match requires both current and maximum durability to match the preview. Unlocked magazines always have an empty catalogue choice. Edit Build checks the template. [Selector patches](../Client/Selectors.cs) · [Assembly patches](../Client/BuildAssembly.cs)

| Patch | Target | Hook | Feature |
| --- | --- | --- | --- |
| `EquippedModdingSlotPatch` | `ModdingScreenSlotView.Show` | Postfix | Restores hover and click on editable vital slots of equipped weapons. [Source](../Client/Selectors.cs) |
| `EditBuildCarts.Draw` | `ItemObserveScreen<EditBuildScreenController, EditBuildScreen>.CreateModSlotViews` and `DropDownMenu.Show` | Prefix + finalizer | Shares one supply count across each batch of Edit Build rows and releases it when the draw ends. [Source](../Client/EditBuildCarts.cs) |
| `EditBuildCarts` | `ModdingSelectableItemView.NewModdingSelectableItemView` | Postfix | Sets the green card or red cart only for short, locked attachments in Edit Build. Checks unlocks for a fresh standalone build and counts physical parts for an owned receiver. [Row binding](../Client/EditBuildCarts.cs) · [Supply count](../Client/BuildSupplies.cs) |
| `ReplaceModdingPartPatch` | `DropdownManipulation.SelectCheck(Item, Slot, out Error)` | Prefix | Checks live Modding rows for detached items and simulates a swap or a direct discard for **NONE**. Loaded magazines need storage space. [Source](../Client/Selectors.cs) |
| `InstallPatch` | `DropdownManipulation.Select(Item, Slot, out Error)` | Prefix | Rejects stale rows, checks catalogue previews before issuing a copy, and submits one swap for an owned replacement. After a swap it stows loaded magazines and applies the discard setting to other displaced parts. Choosing **NONE** discards the fitted part directly when eligible. [Source](../Client/Selectors.cs) |
| `MissingBuildItemsPatch` | `EditBuildScreen.GetMissingBuildItems` | Postfix | Corrects shortage quantities for unlocked parts, accounting for installed parts, loose copies, and children fitted to those copies. Each physical part counts once. |
| `BuildAssembly.Availability` | `EditBuildScreen.CheckForVitalParts` | Postfix | Enables Assemble for an unlocked plan with no selected receiver after EFT checks the plan. [Source](../Client/BuildAssembly.cs) |
| `BuildAssembly.BodyPicker` | `EditBuildScreen.OpenSelectBodyWindow` | Prefix | Skips the automatic body picker for an unlocked receiver. A pending catalogue read resolves before the automatic prompt. Explicit selection goes through EFT. [Source](../Client/BuildAssembly.cs) |
| `BuildAssembly` | `EditBuildScreen.TryToAssembleBuild` | Prefix + finalizer | With no selected body, sends the standalone plan for a single fitted stash grant. For an owned body, counts available parts and supplies unlocked shortages before EFT assembles it. [Click handling](../Client/BuildAssembly.cs) · [Standalone plan](../Client/StandaloneBuild.cs) · [Stash placement](../Server/SpawnBatch.cs) |
| `DiscardUnfittedParts` | `WeaponAssembler.Assemble` | Prefix + postfix | Records attachments fitted to the selected Edit Build weapon when automatic discard is enabled. Awaits successful assembly before discarding eligible original parts left loose in the main stash. [Source](../Client/BuildAssembly.cs) |

### Choo² Trader Modding compatibility

| Patch | Target | Hook | Feature |
| --- | --- | --- | --- |
| `TraderModding.ShowPrice` | `TraderModdingUtils.AddItemPriceTag` | Prefix | **Mod compatibility**. Skips the price tag on unlocked dropdown and fitted parts in Edit Build. [Source](../Client/TraderModding.cs) |
| `TraderModding.ExcludeUnlocked` | `TraderModdingUtils.GetColorForItem` | Postfix | **Mod compatibility**. Clears the purchase flag for an unlocked template before Choo² adds the slot to its Build Cost and Quick Buy list. [Source](../Client/TraderModding.cs) |
| `TraderModding.AllowQuickBuy` | `TraderModdingScript.TryToBuyItems` | Prefix | **Mod compatibility**. Checks the active PMC, catalogue read and shopping list before a paid order can start. [Source](../Client/TraderModding.cs) |

## Client equipment presets

These hooks serve stash-backed loadouts. Preview and Equip share the same search for matching physical gear. [Equipment preset patches](../Client/EquipmentPresets.cs) · [Preset item matching](../Client/PresetItems.cs)

| Patch | Target | Hook | Feature |
| --- | --- | --- | --- |
| `EquipmentPresets.Preview` | `EquipmentBuildsScreen.UpdatePreview` | Prefix | Binds each visit to the real inventory and catalogue on the first non-storage preview. Removes issuable gear from shortages and updates the ready icon. A revision redraws the idle preset and restores the selected tab. EFT holds the screen’s input lock while applying a loadout. [Source](../Client/EquipmentPresets.cs) |
| `PresetItems.Find` | `ItemManipulator.FindUserItems` | Postfix | Filters candidates to loose supplies and complete matching builds. Checks fitted slots, packed positions and ammunition. An empty preset chamber accepts an owned round. Reserves each newly issued body for its intended preset entry. [Source](../Client/PresetItems.cs) |
| `PresetItems.Transfer` | `ItemManipulator.TransferItemsFromPreset` | Prefix | Moves a complete matching item intact, preserving condition, fitted parts, and contents across preset switches. |
| `EquipmentPresets` | `EquipmentBuildsScreen.EquipBuild` | Prefix | Simulates the loadout, offers to buy locked shortages, and batches missing unlocked supplies, including bare weapon bodies. **Equip available** issues supplies only for entries it can complete. |

## Client trader and flea purchases

With buy protection enabled, the price label, Deal validation, currency exchange and purchase submission all check the offered root and its eligible fitted parts, including nested parts. A single part not yet unlocked keeps the offer purchasable under the trader’s usual terms. Unlocked gear can still serve as barter payment. Fence uses ordinary purchase prices. [Trader purchase patches](../Client/TraderPurchases.cs) · [Slot traversal](../Client/GearClient.cs)

| Patch | Target | Hook | Feature |
| --- | --- | --- | --- |
| `TraderPurchases` | `TraderDealScreen.Show` | Prefix + postfix | Establishes which open shop the sale checks apply to, including Fence. Watches catalogue changes and refreshes sell quotes. With buy protection on, repaints non-Fence offers and updates Deal for the selected item. |
| `TraderPurchases.Price` | `TradingItemView.SetPrice` | Postfix | Replaces the cash price or barter requirement on a freely issuable offer with **NLCKD**. [Source](../Client/TraderPurchases.cs) |
| `TraderPurchases.OfferTooltip` | `TradingItemView.ShowTooltip` | Postfix | Writes the spawn hint into the open tooltip for blocked stock and clears the price. Preserves the Mod Source origin tab. [Source](../Client/TraderPurchases.cs) |
| `TraderPurchases.DealTooltip` | `TraderDealScreen.UpdateDealButton` | Postfix | Applies the same hover hint to disabled Deal for a blocked selection. [Source](../Client/TraderPurchases.cs) |
| `TraderPurchases.Validate` | `TraderDealScreen.IsValidDeal` | Prefix | Disables Deal and automatic exchange while the relevant catalogue read is pending, the selection is empty, or the selected offer is unlocked. |
| `TraderPurchases.Exchange` | `AutoExchange.ExchangeCurrency` | Prefix | Refuses conversion on the active non-Fence Buy tab if the catalogue read is pending or the selected offer is empty or unlocked. |
| `TraderPurchases.Purchase` | `Assortment.Purchase` | Prefix | Rechecks the active Buy assortment immediately before submitting a purchase. [Source](../Client/TraderPurchases.cs) |
| `FleaPurchases` | `RagfairScreen.Show` | Postfix | Refreshes the catalogue on entry, binds the screen’s currency converter, and repaints visible offers on catalogue or F12 changes. [Flea purchase patches](../Client/FleaPurchases.cs) |
| `FleaPurchases.Button` | `OfferView.AvailableOfferStatus` | Postfix | Marks an otherwise available purchase button **NLCKD** for a fully unlocked offer. Shows the spawn hint on the disabled button. Restores the native caption, control and hover behavior on reuse. [Source](../Client/FleaPurchases.cs) |
| `FleaPurchases.OpenPurchase` | `RagfairScreen.OfferPurchaseHandler` | Prefix | Checks every selected offer before opening EFT’s cash or barter dialog. |
| `FleaPurchases.Exchange` | `AutoExchange.ExchangeCurrency` | Prefix | Rechecks the goods in the flea cash dialog immediately before its converter spends roubles. |
| `FleaPurchases.Purchase` | `RagfairScreen.PerformPurchase` | Prefix | Rechecks the final offers before the screen submits payment for either kind of deal. |

## Client PMC trader sales and flea listings

Trader sales and flea listings each have a default-on switch. Each enabled switch checks for issuable unlocks in the offered item and its fitted and packed contents. Scav **Sell All** pays normally and direct server submissions use SPT’s own rules. [Sale patches](../Client/GearSales.cs)

| Patch | Target | Hook | Feature |
| --- | --- | --- | --- |
| `GearSales.OpenOffer` | `AddOfferWindow.Show` | Prefix | Refreshes the PMC catalogue when opening a flea listing. [Source](../Client/GearSales.cs) |
| `GearSales.SellQuote` | `Trader.GetUserItemPrice` | Prefix | With trader sale protection on, the current trader (including Fence) declines to quote a price for a restricted item or container. |
| `GearSales.Sell` | `Assortment.Sell` | Prefix | Reads the trader sale switch at confirmation. When enabled, checks the originals behind the staged copies and cancels the whole sale if any contains covered gear. |
| `GearSales.SelectOffer` | `RagFair.CanBeSelectedAtRagfair` | Prefix | With flea listing protection on, blocks selecting a restricted item for a listing and supplies the reason to the UI. |
| `GearSales.ConfirmOffer` | `AddOfferWindow.CheckRestrictions` | Prefix | Reads the flea listing switch at confirmation. When enabled, checks every selected item for restricted contents. |

## Client insurance

| Patch | Target | Hook | Feature |
| --- | --- | --- | --- |
| `InsuranceEligibilityPatch` | `InsuranceCompany.ItemTypeAvailableForInsurance(Item)` | Postfix | Marks the item ineligible when **Disable insurance** is on. [Source](../Client/Insurance.cs) |
| `InsuranceEligibilityPatch` | `InsuranceCompany.ItemTypeAvailableForInsurance(InsuredItem)` | Postfix | Applies the same switch to the wrapped item. [Source](../Client/Insurance.cs) |
| `SkipInsuranceScreenPatch` | `InsuranceScreenController.ShowScreen(EScreenState)` (inherited) | Prefix | Advances past the insurance screen when the switch is on. Other controllers proceed normally. [Source](../Client/Insurance.cs) |

## Test-only hooks

- Prefixes on `EquipSelectionPatch.Equip` and `Slot.SlotBlockedError.GetLocalizedDescription` count equipment picker requests and supply the blocked-slot tooltip in the managed fixture. [Equipment picker fixture](../Tests/Test-EquipmentPresets.ps1)
- The trader fixture intercepts `SimpleTooltip.SetText` to capture the two-line hint. With Mod Source installed it also registers the trader tooltip transpiler and display postfix from Mod Source to check compatibility. [Contract tests](../Tests/Test-Contracts.ps1)
- With Choo² installed, the managed fixture registers the three production compatibility hooks against its DLL. It checks price and purchase decisions, detach eligibility, and Quick Buy with current, stale and pending quotes. The shared `GearClient.Warn` test prefix captures refusals. [Contract tests](../Tests/Test-Contracts.ps1)

- `ItemController.TryRunNetworkTransaction` executes transactions against an in-memory inventory for live Modding and Edit Build discards. A test prefix on `WeaponAssembler.Assemble` controls when assembly succeeds or fails while the fixture applies EFT’s planned moves. [Contract tests](../Tests/Test-Contracts.ps1)
- Prefixes on `WeaponModdingManipulation.Select`, `DropdownManipulation.PlayUseSound` and `PlayInstallationSound` count native selections and sound requests. The audio prefixes skip playback in the fixture. [Contract tests](../Tests/Test-Contracts.ps1)
- `RequestHandler.GetJsonAsync` and `RequestHandler.PostJsonAsync` record catalogue requests and return fixture replies. Prefixes on `Assortment.Purchase` and `AutoExchange.ExchangeCurrency` supply controlled outcomes when the trader guards allow the call. [Contract tests](../Tests/Test-Contracts.ps1)
- `ClientBackendSession.FlushOperationQueue` holds the mail transfer acknowledgement until the fixture releases it. [Contract tests](../Tests/Test-Contracts.ps1)
- Prefixes on `RagfairScreen.OfferPurchaseHandler` and `PerformPurchase` count allowed dialogs and payments. A prefix on `GearClient.Warn` captures the refusal message. The row fixture uses a real `DefaultUIButton` and substitutes its `UpdateText`, `UpdateFontSize` and `Interactable` setter to exercise pooled controls without Unity layout or animation. [Flea purchase fixture](../Tests/Test-Contracts.ps1)
- `EquipmentBuildsScreen.TryApplyBuild` counts simulations. `EquipmentBuildsScreen.ApplyBuild` counts applications and skips the real submission so the fixture can exercise transfers in memory. [Equipment preset tests](../Tests/Test-EquipmentPresets.ps1)
- Prefixes on `EditBuildScreen.SetItemReadyToAssembleActive` and `BuildAssembly.Assemble` capture standalone button availability and the click with no selected receiver. The fixture checks the slot tree and locked parts directly. `BuildAssembly.Missing` counts shortage calculations and `EditBuildScreen.PerformAssemble` captures the native assembly handoff for a fully supplied owned weapon. [Edit Build fixture](../Tests/Test-EquipmentPresets.ps1)
