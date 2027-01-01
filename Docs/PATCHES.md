# Harmony patch inventory

Catalogue patches **57 runtime targets** across 51 EFT client methods and 6 SPT server methods. The client registers 55 `ModulePatch` classes through SPT’s `PatchManager`. The equipment picker, modding dropdown, context menu interaction check and currency exchange each have two patches on one method. A target with multiple hooks counts once. [Client registration](../Client/Plugin.cs) · [Server registration](../Server/Lifecycle.cs)

[Binding tests](../Tests/ClientPatchTests.cs) verify the generated signatures. [Contract checks](../Tests/Test-Contracts.ps1) verify the compiled hooks and native call sites, including the [concrete callers](DESIGN.md#concrete-il2cpp-callers) used on EFT 48982.

## Server ownership scans

The server filters discovery and restoration by [enabled item categories](DESIGN.md#item-categories). The client uses the same switches for badges, supply actions and automatic disposal of replaced parts. No additional patch targets are needed.

Gear earns unlocks when a scan finds it in the PMC’s equipment, stash, sorting table, or supported hideout displays, including nested contents. Each new unlock adds any required examination to the PMC and Scav handbooks. Scav loot qualifies after transfer to the PMC. Catalogue reads also trigger a scan. The client checks that it is out of raid before sending a spawn request, and the server handles the grant through an SPT item-event route. [Lifecycle patches](../Server/Lifecycle.cs) · [Discovery](../Server/Discovery.cs) · [Gear service](../Server/GearService.cs) · [Routes](../Server/Routers.cs)

| Patch | Target | Hook | Feature |
| --- | --- | --- | --- |
| `GameStartPatch` | `GameController.GameStart` | Postfix | Awaits successful login before [full PMC restoration](DESIGN.md#keep-unlocked-items-at-full-condition). [Source](../Server/Lifecycle.cs) · [Tests](../Tests/ProfileLoadTests.cs) |
| `PostRaidPmcPatch` | `LocationLifecycleService.HandlePostRaidPmc` | Postfix | Skips map transfers. Restores the surviving PMC inventory after raid losses and before SPT saves. Scav raids follow a separate path. [Source](../Server/Lifecycle.cs) · [Tests](../Tests/ProfileLoadTests.cs) |
| `ProfilePatch` | `ProfileCallbacks.GetProfileData` | Prefix + finalizer | Holds the inventory gate through discovery and SPT’s synchronous profile clone. Releases it on return or exception. Profile reads preserve item condition. [Source](../Server/Lifecycle.cs) · [Tests](../Tests/ProfileLoadTests.cs) |
| `InventoryBatchPatch` | `ItemEventCallbacks.HandleEvents` | Prefix + postfix | Acquires the profile lock before an inventory command batch and releases it when the asynchronous batch finishes. Catalogue reads and other batches wait until the inventory changes are complete. |
| `InventoryOutputPatch` | `EventOutputHolder.UpdateOutputProperties` | Postfix | Restores surviving unlocked PMC items listed as new or changed or recorded by the action patch. Merges corrections before SPT clones the batch response. [Source](../Server/Lifecycle.cs) · [Tests](../Tests/InventoryRestorationTests.cs) |
| `InventoryActionPatch` | `ItemEventRouter.HandleItemEvent` | Prefix + postfix | Scans ownership before each command and again after a warning-free result. Records partial uses and the IDs of transferred items and their contents. Sets the last warning’s command index for ordinary spawns, cleanup and both Debug actions. Standalone assembly keeps SPT’s warning index. The [queue test](../Tests/IntegrationTests.cs) checks a rejected assembly after two commands. [Source](../Server/Lifecycle.cs) |

**Test-only hooks.** [Profile tests](../Tests/ProfileLoadTests.cs) use two prefixes on `GameController.GameStart` and `LocationLifecycleService.HandlePostRaidPmc` to supply a controlled login task and post-raid inventory while exercising Catalogue’s installed postfixes.

## Client inventory unlock tabs, Workbench access, and spare magazines

The main menu loads the PMC’s catalogue for inventory tiles in and out of raid. The Workbench and magazine actions apply out of raid. [Unlock tabs](../Client/ItemUnlockTab.cs) · [Workbench access](../Client/WorkbenchAccess.cs) · [Spare magazines](../Client/SpareMagazines.cs)

| Patch | Target | Hook | Feature |
| --- | --- | --- | --- |
| `MenuCataloguePatch` | `MainMenuShowOperation.ActivatePreparedProfile` | Prefix | Preloads the PMC catalogue and subscribes to inventory additions, ammo stack refreshes and screen changes. Registers `LeaveMenu` through the profile’s action overload to release those subscriptions on disposal. Editor entry starts a catalogue read. Opening mail or receiving gear that could unlock refreshes visible **+** tabs. Covered offers on an open non-Fence Buy tab wait for the delivery read. [Menu hook](../Client/ItemUnlockTab.cs) · [Catalogue refresh](../Client/GearClient.cs) |
| `ItemUnlockTabPatch` | `GridItemView.UpdateInfo` | Postfix | Shows **+** when the item or an eligible fitted part is missing from the PMC’s spawnable catalogue. Hover shows the base item’s unlock status and, when present, the count of fitted attachments not yet unlocked. Ammo, boxes, medicine and provisions explain their acquisition rules. [Source](../Client/ItemUnlockTab.cs) |
| `ItemUnlockTabPatch.Mastery` | `SlotItemView.ValidateMastering` | Postfix | Repositions the tab after layout when the equipment slot shows or hides its weapon mastery bar. [Source](../Client/ItemUnlockTab.cs) |
| `WeaponModificationBonusPatch` | `BonusController.HasBonus` | Postfix | With early access enabled, grants the weapon-modification bonus for the stash context menu and initial Edit Build button state before Workbench construction. [Source](../Client/WorkbenchAccess.cs) |
| `EditBuildTaskBarPatch` | `MenuTaskBar.InitBonusController` | Postfix | Listens for weapon modification bonus loss and restores early access to Edit Build for the lifetime of this taskbar binding. [Source](../Client/WorkbenchAccess.cs) |
| `InventoryActions` | `BaseInventoryItemContextInteractions(ItemContext, ItemUiContext, Il2CppReferenceArray<CompoundItem>, Il2CppSystem.Action)` constructor | Postfix | Offers ammunition on owned weapons when ammunition is enabled. Unlocked magazines offer spares even when ammunition is disabled, in which case spares arrive empty. [Inventory actions](../Client/SpareMagazines.cs) · [Ammunition](../Client/Ammunition.cs) |
| `SupplyMenu.GridMenu` | `GridView.Show` | Postfix | Adds a right-click handler once per grid view. Empty cells offer localized handbook categories with native hover submenus. Captures the cell in grid coordinates and checks the grid’s identity and UI cancellation token on hover and selection. [Menu](../Client/SupplyMenu.cs) · [Cell lookup](../Client/Supplies.cs) · [Categories](../Client/SupplyMenu.Choices.cs) |
| `SupplyMenu.Columns` | `SimpleContextMenu.CorrectPosition(MarginsRect)` | Prefix | Arranges more than 12 supply or weapon ammunition choices in balanced columns before EFT measures and positions the popup. Only runs for the popup Catalogue is opening. [Layout](../Client/SupplyMenu.Layout.cs) |
| `Ammunition.LoadMenu` | `LoadMagContextInteractions(Magazine, ItemContext, ItemUiContext)` constructor | Postfix | Appends compatible unlocked options and removes the no-ammo placeholder when a choice exists. [Source](../Client/Ammunition.cs) |
| `MagazinePresets.Shopping` | `MagPreset.FindAmmo` | Postfix | Filters the active editor selection’s shopping list only while `_loadingInProgress` is false. EFT inlines `FindMissingItems` in this window. [Source](../Client/MagazinePresets.cs) |
| `MagazinePresets` | `ItemUiContext.ApplyMagPreset` | Prefix | Supplies the exact shortage only if every missing round is unlocked. This applies to both the editor and context menu. Resumes EFT’s application on a separate selection so it checks real stock. [Source](../Client/MagazinePresets.cs) |

## Client equipment-slot picker

The picker displays a catalogue entry as a preview. Selecting it requests a real item for the main stash, then equips that copy. [Selector patches](../Client/Selectors.cs)

| Patch | Target | Hook | Feature |
| --- | --- | --- | --- |
| `StashPatch` | `InventoryScreen.Show(InventoryScreenController)` | Postfix | Refreshes the catalogue on entry. Shows the **Discard unlocked items** broom below Lock in the out-of-raid PMC stash when the F12 setting and at least one item category are enabled. [Stash hook](../Client/Selectors.cs) · [Discard tab](../Client/StashDiscardButton.cs) |
| `EquipRowsPatch.DrawPicker` | `EquipItemWindow.RefreshItemViews` | Prefix + finalizer | Scopes address queries to the drawing picker and restores the previous scope when the draw ends. [Source](../Client/Selectors.cs) |
| `EquipRowsPatch` | `ItemManipulator.GetItemsForAddress` | Postfix | Refreshes the catalogue on opening. Each open picker subscribes once and sets EFT’s `_refreshRequired` flag when the catalogue changes. Closing the picker releases the subscription. Appends compatible unlocked previews after all owned choices, including matching stash copies. A matching item already equipped in the selected slot hides its preview. Weapons use their standard build, and an equipped round may occupy an empty preview chamber. [Hook](../Client/Selectors.cs) · [Row filter](../Client/PreviewRows.cs) · [Matcher](../Client/PresetItems.cs) |
| `EquipPreviewTagPatch` | `EquipItemWindow.RefreshItemViews` | Postfix | Places the full-size **Spawn** tag at the upper left of grid and list previews in EFT’s native draw order. Restores the original layout on disposal or reuse for an owned item and hides the empty-list message when previews are available. [Patch](../Client/Selectors.cs) · [Layout](../Client/PreviewTagLayout.cs) |
| `EquipAvailabilityPatch` | `EquipItemWindow` implementation of `SelectableItemContext.ISelectionContext.IsActive` | Prefix | Disables previews until the catalogue is ready for this inventory. EFT checks equip availability and provides the conflict tooltip for ready previews. [Source](../Client/Selectors.cs) |
| `EquipSelectionPatch` | `EquipItemWindow.ItemSelectedHandler` | Prefix | Rechecks catalogue readiness and simulates equipping the preview on click. A successful check requests one copy and equips it if the original window visit is still active and the slot and previous item still match. [Source](../Client/Selectors.cs) |

## Client Modding and Edit Build

Live Modding fits a physical attachment. Edit Build lets the player plan a weapon and request a fully fitted new weapon in standalone Builds or supply missing unlocked parts for an owned weapon when they click **Assemble**. Live Modding keeps EFT’s owned choices and skips a duplicate catalogue build when the selected slot’s occupant or an offered loose stash copy matches it. For removable armor plates, a match requires both current and maximum durability to match the preview. Unlocked magazines always have an empty catalogue choice. Edit Build checks the template. [Selector patches](../Client/Selectors.cs) · [Assembly patches](../Client/BuildAssembly.cs)

| Patch | Target | Hook | Feature |
| --- | --- | --- | --- |
| `ModdingDropdown` | `DropDownMenu.Show(ModdingSelectableItemContext, ModdingScreenSlotView, ItemController)` | Postfix | Resolves the native editor type and appends compatible unlocked parts after EFT builds its rows, including when the native list is empty. [Dropdown](../Client/Selectors.cs) · [Loose stash check](../Client/PreviewRows.cs) |
| `EquippedGear.Menu` | `ItemContextInteractionsSwitcher.IsInteractive(EItemInfoButton)` | Postfix | **Modify equipped gear** allows Modding on equipped gear, including helmets, and Edit Build on weapons when EFT denies the action solely because the item is equipped. [Hook](../Client/EquippedGear.Patches.cs) · [Rules](../Client/EquippedGear.cs) |
| `EquippedGear.Inspect` | `ItemSpecificationPanel.GetModLockedState(Slot)` | Postfix | Unlocks editable vital slots in Inspect for the PMC’s equipped weapon outside raids. [Source](../Client/EquippedGear.Patches.cs) |
| `EquippedGear.Modding` | `ModdingScreenSlotView.Show` | Postfix | Restores hover and click on editable vital slots of equipped weapons. [Source](../Client/EquippedGear.Patches.cs) |
| `EditBuildCarts.Draw` and `EditBuildCarts.DrawDropdown` | `WeaponPreview.__c__DisplayClass23_0.Method_Internal_Void_Token_IEasyBundle_0` and `DropDownMenu.Show` | Prefix + finalizer | Shares one supply count across Edit Build rows during preview completion or dropdown drawing. Restores the enclosing draw on exit. [Source](../Client/EditBuildCarts.cs) |
| `EditBuildCarts` | `ModdingSelectableItemView.NewModdingSelectableItemView` | Postfix | Sets the green card or red cart only for short, locked attachments in Edit Build. Checks unlocks for a fresh standalone build and counts physical parts for an owned receiver. [Row binding](../Client/EditBuildCarts.cs) · [Supply count](../Client/BuildSupplies.cs) |
| `ReplaceModdingPartPatch` | `WeaponModdingManipulation.Select(Item, Slot, bool simulate, out Error)` | Prefix | Checks fit on hover. A preview click repeats the check, requests a stash copy and rechecks the screen, slot and occupant on delivery. Applies the discard setting to swaps and **NONE** and stows loaded magazines. [Source](../Client/Selectors.cs) |
| `MissingBuildItemsPatch` | `EditBuildScreen.GetMissingBuildItems` | Postfix | Corrects shortage quantities for unlocked parts, accounting for installed parts, loose copies, and children fitted to those copies. Each physical part counts once. |
| `BuildAssembly.Availability` | `EditBuildScreen.CheckForVitalParts` | Postfix | Enables Assemble when the receiver is unlocked and no body is selected, even if attachments are still locked. [Source](../Client/BuildAssembly.cs) |
| `BuildAssembly.BodyPicker` | `EditBuildScreen.OpenSelectBodyWindow(bool force)` | Prefix | Skips the automatic body picker for an unlocked receiver. A pending catalogue read resolves before the automatic prompt. Explicit selection goes through EFT. [Source](../Client/BuildAssembly.cs) |
| `BuildAssembly` | `EditBuildScreen.TryToAssembleBuild` | Prefix + finalizer | With no selected body and an unlocked receiver, `AssembleStandalone` offers a search or partial build for locked attachments before requesting one fitted stash copy. For an owned body, `AssembleOwned` supplies unlocked shortages before EFT assembles it. Nested calls restore the enclosing click’s shortage calculation. [Click handling](../Client/BuildAssembly.cs) · [Supply counts](../Client/BuildSupplies.cs) · [Standalone plan](../Client/StandaloneBuild.cs) · [Stash placement](../Server/SpawnBatch.cs) |
| `DiscardUnfittedParts` | `WeaponAssembler.Assemble` | Prefix + postfix | Records attachments fitted to the selected Edit Build weapon when automatic discard is enabled. Awaits successful assembly before discarding eligible original parts left loose in the main stash. [Source](../Client/BuildAssembly.cs) |

## Client equipment presets

These hooks serve stash-backed loadouts. Preview and Equip share the same search for matching physical gear. Equipment presets and weapon assembly release their [missing-items callbacks](../Client/MissingItemsPrompt.cs) when the prompt closes. [Equipment preset patches](../Client/EquipmentPresets.cs) · [Preset item matching](../Client/PresetItems.cs)

| Patch | Target | Hook | Feature |
| --- | --- | --- | --- |
| `EquipmentPresets.Preview` | `EquipmentBuildsScreen.UpdatePreview` | Prefix | Binds each visit to the real inventory and catalogue on the first non-storage preview. Removes issuable gear from shortages and updates the ready icon. A revision redraws the idle preset and restores the selected tab. EFT holds the screen’s input lock while applying a loadout. [Source](../Client/EquipmentPresets.cs) |
| `PresetItems.Find` | `ItemManipulator.FindUserItems` | Postfix | For covered entries, filters candidates to loose supplies and complete matching builds. Resolves native container types to check fitted slots, packed positions and ammunition. An empty preset chamber accepts an owned round. Reserves each newly issued body for its intended preset entry. [Source](../Client/PresetItems.Patches.cs) |
| `PresetItems.Transfer` | `ItemManipulator.TransferItemsFromPreset` | Prefix | Moves a complete matching item intact for covered entries. EFT handles transfers and refitting for disabled entries. [Source](../Client/PresetItems.Patches.cs) |
| `EquipmentPresets` | `EquipmentBuildsScreen.EquipBuild` | Prefix | Simulates the loadout, offers to buy locked shortages, and batches missing unlocked supplies, including bare weapon bodies. **Equip available** issues supplies only for entries it can complete. |

## Client trader and flea purchases

With buy protection enabled, the price label, Deal validation, currency exchange and purchase submission all check the offered root and its eligible fitted parts, including nested parts. A single part not yet unlocked keeps the offer purchasable under the trader’s usual terms. Unlocked gear can still serve as barter payment. Fence uses ordinary purchase prices. [Trader purchase patches](../Client/TraderPurchases.cs) · [Slot traversal](../Client/GearClient.Items.cs)

Both markets wait for the initial catalogue read. During later refreshes, only purchases containing a covered offer need to wait. The [shared check](../Client/GearClient.Items.cs) uses each offer’s root template.

| Patch | Target | Hook | Feature |
| --- | --- | --- | --- |
| `TraderPurchases.OpenTrader` | `TraderDealScreen.Show` | Prefix + postfix | Establishes which open shop the sale checks apply to, including Fence. The screen subscribes to catalogue changes on opening, refreshes visible sell quotes, and unsubscribes on close. With buy protection on, repaints non-Fence offers and updates Deal for the selected item. [Source](../Client/TraderPurchases.cs) |
| `TraderPurchases.Price` | `TradingItemView.SetPrice` | Postfix | Replaces the cash price or barter requirement on a freely issuable offer with **NLCKD**. [Source](../Client/TraderPurchases.cs) |
| `TraderPurchases.OfferTooltip` | `TradingItemView.ShowTooltip` | Postfix | Writes the spawn hint into the open tooltip for blocked stock and clears the price. [Source](../Client/TraderPurchases.cs) |
| `TraderPurchases.DealTooltip` | `TraderDealScreen.UpdateDealButton` | Postfix | Disables Deal after EFT’s affordability check when the selection needs a pending catalogue read or is blocked. A marked selection gets the spawn hint. [Source](../Client/TraderPurchases.cs) |
| `TraderPurchases.Validate` | `TraderDealScreen.IsValidDeal` | Prefix | Disables Deal and automatic exchange while the relevant catalogue read is pending, the selection is empty, or the selected offer is unlocked. |
| `TraderPurchases.Exchange` | `AutoExchange.ExchangeCurrency` | Prefix | Refuses conversion on the active non-Fence Buy tab if the selection needs a pending catalogue read or is empty or unlocked. |
| `TraderPurchases.Purchase` | `Assortment.Purchase` | Prefix | Rechecks the active Buy assortment immediately before submitting a purchase. [Source](../Client/TraderPurchases.cs) |
| `FleaPurchases` | `RagfairScreen.Show` | Postfix | Refreshes the catalogue on entry, binds the screen’s currency converter, and repaints visible offers on catalogue or F12 changes. [Flea purchase patches](../Client/FleaPurchases.cs) |
| `FleaPurchases.Button` | `OfferView.AvailableOfferStatus` | Postfix | Marks an otherwise available purchase button **NLCKD** for a fully unlocked offer. Shows the spawn hint on the disabled button. Keeps the button wrapper while marked and restores the caption and control on reuse or screen close. [Source](../Client/FleaPurchases.cs) |
| `FleaPurchases.OpenPurchase` | `RagfairScreen.OfferPurchaseHandler` | Prefix | Checks every selected offer before opening EFT’s cash or barter dialog. |
| `FleaPurchases.FleaExchange` | `AutoExchange.ExchangeCurrency` | Prefix | Rechecks the goods in the flea cash dialog immediately before its converter spends roubles. |
| `FleaPurchases.FleaPurchase` | `RagfairScreen.PerformPurchase` | Prefix | Rechecks the final offers before the screen submits payment for either kind of deal. |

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
| `InsuranceMenuPatch` | `ItemContextInteractionsSwitcher.IsActive(EItemInfoButton)` | Postfix | Hides **Insure** when **Disable insurance** is on. [Source](../Client/Insurance.cs) |
| `InsuranceEligibilityPatch` | `ItemContextInteractionsSwitcher.IsInteractive(EItemInfoButton)` | Prefix | Returns a failed result for **Insure** when **Disable insurance** is on. All other interactions use EFT’s usual checks. [Source](../Client/Insurance.cs) |
| `InsuredItemEligibilityPatch` | `InsuranceCompany.ItemTypeAvailableForInsurance(InsuredItem)` | Postfix | Applies the same switch to the wrapped item. [Source](../Client/Insurance.cs) |
| `SkipInsuranceScreenPatch` | `MatchmakerOperation.CanShowInsuranceScreen()` | Postfix | Returns false when insurance is disabled so the matchmaker takes its usual path to the accept screen. [Source](../Client/Insurance.cs) |
