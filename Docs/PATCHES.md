# Catalogue patch inventory

**57 runtime targets** — 6 [SPT server methods](../Server/Lifecycle.cs) and 51 [EFT client methods](../Client/Plugin.cs). Four client methods each have two `ModulePatch` classes, for 55 client classes in total. Each row counts once. Patch names link to their implementations.

See [design and verification](DESIGN.md), [binding tests](../Tests/ClientPatchTests.cs) and [native call checks](../Tests/Test-Contracts.ps1).

## Server inventory and profiles (6)

| Target | Hook and source | Purpose |
| --- | --- | --- |
| `GameController.GameStart` | Postfix [`GameStartPatch`](../Server/Lifecycle.cs) | Restore after successful login. |
| `LocationLifecycleService.HandlePostRaidPmc` | Postfix [`PostRaidPmcPatch`](../Server/Lifecycle.cs) | Restore surviving PMC items before save, skipping map transfers. |
| `ProfileCallbacks.GetProfileData` | Prefix + finalizer [`ProfilePatch`](../Server/Lifecycle.cs) | Hold the inventory gate through discovery and profile cloning. |
| `ItemEventCallbacks.HandleEvents` | Prefix + postfix [`InventoryBatchPatch`](../Server/Lifecycle.cs) | Serialize batches through asynchronous completion. |
| `ItemEventRouter.HandleItemEvent` | Prefix + postfix [`InventoryActionPatch`](../Server/Lifecycle.cs) | Scan before each action and after success. Track predicted changes. Set warning indices for spawn, cleanup and Debug commands. |
| `EventOutputHolder.UpdateOutputProperties` | Postfix [`InventoryOutputPatch`](../Server/Lifecycle.cs) | Merge condition corrections before SPT clones the response. |

## Client inventory and equipment picker (8)

| Target | Hook and source | Purpose |
| --- | --- | --- |
| `MainMenuShowOperation.ActivatePreparedProfile` | Prefix [`MenuCataloguePatch`](../Client/ItemUnlockTab.cs) | Preload the PMC catalogue and bind menu subscriptions. |
| `GridItemView.UpdateInfo` | Postfix [`ItemUnlockTabPatch`](../Client/ItemUnlockTab.cs) | Bind the missing-unlock indicator to a searched tile. |
| `SlotItemView.ValidateMastering` | Postfix [`ItemUnlockTabPatch.Mastery`](../Client/ItemUnlockTab.cs) | Reposition the indicator around the mastery bar. |
| `InventoryScreen.Show(InventoryScreenController)` | Postfix [`StashPatch`](../Client/Selectors.cs) | Refresh the catalogue and bind stash cleanup. |
| `EquipItemWindow.RefreshItemViews` | Prefix + finalizer [`EquipRowsPatch.DrawPicker`](../Client/Selectors.cs)<br>Postfix [`EquipPreviewTagPatch`](../Client/Selectors.cs) | Scope address queries to this picker.<br>Apply or restore preview tags. |
| `ItemManipulator.GetItemsForAddress` | Postfix [`EquipRowsPatch`](../Client/Selectors.cs) | Append compatible previews and request redraws on catalogue changes. |
| `EquipItemWindow` implementation of `SelectableItemContext.ISelectionContext.IsActive` | Prefix [`EquipAvailabilityPatch`](../Client/Selectors.cs) | Disable previews until the inventory’s catalogue is ready. |
| `EquipItemWindow.ItemSelectedHandler` | Prefix [`EquipSelectionPatch`](../Client/Selectors.cs) | Simulate equip before requesting a physical copy. |

## Client supplies and ammunition (6)

| Target | Hook and source | Purpose |
| --- | --- | --- |
| `GridView.Show` | Postfix [`SupplyMenu.GridMenu`](../Client/SupplyMenu.cs) | Attach the empty-cell menu handler once per inventory grid. |
| `SimpleContextMenu.CorrectPosition(MarginsRect)` | Prefix [`SupplyMenu.Columns`](../Client/SupplyMenu.Layout.cs) | Lay out Catalogue choices before EFT positions the popup. |
| `BaseInventoryItemContextInteractions(ItemContext, ItemUiContext, Il2CppReferenceArray<CompoundItem>, Il2CppSystem.Action)` | Postfix [`InventoryActions`](../Client/SpareMagazines.cs) | Add ammunition and spare magazine actions to owned weapons. |
| `LoadMagContextInteractions(Magazine, ItemContext, ItemUiContext)` | Postfix [`Ammunition.LoadMenu`](../Client/Ammunition.cs) | Append compatible unlocked rounds. |
| `MagPreset.FindAmmo` | Postfix [`MagazinePresets.Shopping`](../Client/MagazinePresets.cs) | Hide issuable rounds only from the editor shopping list. |
| `ItemUiContext.ApplyMagPreset` | Prefix [`MagazinePresets`](../Client/MagazinePresets.cs) | Supply the shortage if every missing round is unlocked. |

## Client access and insurance (8)

| Target | Hook and source | Purpose |
| --- | --- | --- |
| `BonusController.HasBonus` | Postfix [`WeaponModificationBonusPatch`](../Client/WorkbenchAccess.cs) | Grant early weapon modification access out of raid. |
| `MenuTaskBar.InitBonusController` | Postfix [`EditBuildTaskBarPatch`](../Client/WorkbenchAccess.cs) | Maintain early access after bonus loss. |
| `ItemContextInteractionsSwitcher.IsInteractive(EItemInfoButton)` | Prefix [`InsuranceEligibilityPatch`](../Client/Insurance.cs)<br>Postfix [`EquippedGear.Menu`](../Client/EquippedGear.Patches.cs) | Reject Insure when disabled.<br>Allow editing when only equipped status blocks it. |
| `ItemSpecificationPanel.GetModLockedState(Slot)` | Postfix [`EquippedGear.Inspect`](../Client/EquippedGear.Patches.cs) | Clear Inspect’s raid lock for editable equipped weapons outside raids. |
| `ModdingScreenSlotView.Show` | Postfix [`EquippedGear.Modding`](../Client/EquippedGear.Patches.cs) | Restore interaction on editable equipped weapon slots. |
| `ItemContextInteractionsSwitcher.IsActive(EItemInfoButton)` | Postfix [`InsuranceMenuPatch`](../Client/Insurance.cs) | Hide Insure when disabled. |
| `InsuranceCompany.ItemTypeAvailableForInsurance(InsuredItem)` | Postfix [`InsuredItemEligibilityPatch`](../Client/Insurance.cs) | Apply the insurance switch to wrapped items. |
| `MatchmakerOperation.CanShowInsuranceScreen()` | Postfix [`SkipInsuranceScreenPatch`](../Client/Insurance.cs) | Skip the pre-raid screen when insurance is disabled. |

## Client Modding and Edit Build (9)

| Target | Hook and source | Purpose |
| --- | --- | --- |
| `DropDownMenu.Show(ModdingSelectableItemContext, ModdingScreenSlotView, ItemController)` | Prefix + finalizer [`EditBuildCarts.DrawDropdown`](../Client/EditBuildCarts.cs)<br>Postfix [`ModdingDropdown`](../Client/Selectors.cs) | Scope supply counts to this draw.<br>Append compatible preview rows. |
| `WeaponModdingManipulation.Select(Item, Slot, bool, out Error)` | Prefix [`ReplaceModdingPartPatch`](../Client/Selectors.cs) | Simulate or apply live swaps, removals and preview installs. |
| `WeaponPreview.__c__DisplayClass23_0.Method_Internal_Void_Token_IEasyBundle_0` | Prefix + finalizer [`EditBuildCarts.Draw`](../Client/EditBuildCarts.cs) | Scope supply counts to preview completion. |
| `ModdingSelectableItemView.NewModdingSelectableItemView` | Postfix [`EditBuildCarts`](../Client/EditBuildCarts.cs) | Mark unavailable or purchasable parts after counting supplies. |
| `EditBuildScreen.GetMissingBuildItems` | Postfix [`MissingBuildItemsPatch`](../Client/BuildAssembly.cs) | Correct unlocked shortages without double-counting physical parts. |
| `EditBuildScreen.CheckForVitalParts` | Postfix [`BuildAssembly.Availability`](../Client/BuildAssembly.cs) | Enable standalone assembly for an unlocked receiver. |
| `EditBuildScreen.OpenSelectBodyWindow(bool)` | Prefix [`BuildAssembly.BodyPicker`](../Client/BuildAssembly.cs) | Skip automatic body selection when Catalogue can supply the receiver. |
| `EditBuildScreen.TryToAssembleBuild` | Prefix + finalizer [`BuildAssembly`](../Client/BuildAssembly.cs) | Choose standalone or owned assembly and restore the enclosing click’s shortage calculation. |
| `WeaponAssembler.Assemble` | Prefix + postfix [`DiscardUnfittedParts`](../Client/BuildAssembly.cs) | Track original fittings and discard eligible leftovers only on success. |

## Client equipment presets (4)

| Target | Hook and source | Purpose |
| --- | --- | --- |
| `EquipmentBuildsScreen.UpdatePreview` | Prefix [`EquipmentPresets.Preview`](../Client/EquipmentPresets.cs) | Refresh idle presets and omit issuable shortages. |
| `ItemManipulator.FindUserItems` | Postfix [`PresetItems.Find`](../Client/PresetItems.Patches.cs) | Select matching builds, loose supplies and assigned new bodies. |
| `ItemManipulator.TransferItemsFromPreset` | Prefix [`PresetItems.Transfer`](../Client/PresetItems.Patches.cs) | Move complete matches intact. |
| `EquipmentBuildsScreen.EquipBuild` | Prefix [`EquipmentPresets`](../Client/EquipmentPresets.cs) | Simulate the loadout and batch needed supplies. |

## Client purchases (11)

| Target | Hook and source | Purpose |
| --- | --- | --- |
| `TraderDealScreen.Show` | Prefix + postfix [`TraderPurchases.OpenTrader`](../Client/TraderPurchases.cs) | Set the active trader before quotes and subscribe to catalogue changes. |
| `TradingItemView.SetPrice` | Postfix [`TraderPurchases.Price`](../Client/TraderPurchases.cs) | Mark blocked offers **NLCKD**. |
| `TradingItemView.ShowTooltip` | Postfix [`TraderPurchases.OfferTooltip`](../Client/TraderPurchases.cs) | Replace the open price tooltip with a spawn hint. |
| `TraderDealScreen.UpdateDealButton` | Postfix [`TraderPurchases.DealTooltip`](../Client/TraderPurchases.cs) | Disable unavailable deals and explain blocked selections. |
| `TraderDealScreen.IsValidDeal` | Prefix [`TraderPurchases.Validate`](../Client/TraderPurchases.cs) | Check the selection before approval. |
| `Assortment.Purchase` | Prefix [`TraderPurchases.Purchase`](../Client/TraderPurchases.cs) | Recheck the active Buy selection at submission. |
| `AutoExchange.ExchangeCurrency` | Prefix [`TraderPurchases.Exchange`](../Client/TraderPurchases.cs)<br>Prefix [`FleaPurchases.FleaExchange`](../Client/FleaPurchases.cs) | Check the active trader selection.<br>Check the flea cash dialog’s goods. |
| `RagfairScreen.Show` | Postfix [`FleaPurchases`](../Client/FleaPurchases.cs) | Bind the converter and refresh visible offers. |
| `OfferView.AvailableOfferStatus` | Postfix [`FleaPurchases.Button`](../Client/FleaPurchases.cs) | Mark or restore the pooled purchase button. |
| `RagfairScreen.OfferPurchaseHandler` | Prefix [`FleaPurchases.OpenPurchase`](../Client/FleaPurchases.cs) | Check every offer before opening the purchase dialog. |
| `RagfairScreen.PerformPurchase` | Prefix [`FleaPurchases.FleaPurchase`](../Client/FleaPurchases.cs) | Recheck the full cash or barter submission. |

## Client sales and listings (5)

| Target | Hook and source | Purpose |
| --- | --- | --- |
| `Trader.GetUserItemPrice` | Prefix [`GearSales.SellQuote`](../Client/GearSales.cs) | Withhold quotes for restricted item trees at the active trader. |
| `Assortment.Sell` | Prefix [`GearSales.Sell`](../Client/GearSales.cs) | Check the originals behind staged copies before selling. |
| `AddOfferWindow.Show` | Prefix [`GearSales.OpenOffer`](../Client/GearSales.cs) | Refresh the catalogue on listing entry. |
| `RagFair.CanBeSelectedAtRagfair` | Prefix [`GearSales.SelectOffer`](../Client/GearSales.cs) | Prevent selecting restricted items for sale. |
| `AddOfferWindow.CheckRestrictions` | Prefix [`GearSales.ConfirmOffer`](../Client/GearSales.cs) | Check all selected trees before listing. |

## Test-only hooks

| Target | Hook and source | Purpose |
| --- | --- | --- |
| `GameController.GameStart` | Prefix [`StubLogin`](../Tests/ProfileLoadTests.cs) | Supply a controlled login task for the production postfix. |
| `LocationLifecycleService.HandlePostRaidPmc` | Prefix [`StubPostRaid`](../Tests/ProfileLoadTests.cs) | Skip stock processing so the production postfix runs on the test inventory. |
