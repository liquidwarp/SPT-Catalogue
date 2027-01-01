#Requires -Version 7.6
param(
    [Parameter(Mandatory)]
    [string]$SPTPath,
    [string]$ClientAssembly
)

$ErrorActionPreference = 'Stop'
$installDir = (Get-Item -LiteralPath $SPTPath).FullName

# Exercise the same profile model and JSON converters that the server uses for saves.
$null = [Reflection.Assembly]::LoadFrom((Join-Path $installDir 'SPT_Runtime/SPTarkov.Server.Core.dll'))
$registrators = [SPTarkov.Server.Core.Utils.Json.IJsonConverterRegistrator[]]@(
    [SPTarkov.Server.Core.Utils.Json.SptJsonConverterRegistrator]::new()
)
$serializer = [SPTarkov.Server.Core.Utils.JsonUtil]::new($registrators)
$profileType = [SPTarkov.Server.Core.Models.Eft.Profile.SptProfile]
$profileKey = 'net.liquidwarp.catalogue'

$baseline = '{"spt":{"fixture.otherMod":{"enabled":true}}}'
$profile = $serializer.Deserialize($baseline, $profileType)
$entry = [System.Text.Json.JsonDocument]::Parse(
    '{"schemaVersion":1,"unlockedTemplates":["000000000000000000000001"]}'
)
try {
    $profile.SptData.ExtensionData[$profileKey] = $entry.RootElement.Clone()
} finally {
    $entry.Dispose()
}

$saved = $serializer.Serialize($profile, $profileType, $false)
$restored = $serializer.Deserialize($saved, $profileType)
$catalogue = $restored.SptData.ExtensionData[$profileKey]
$templates = $catalogue.GetProperty('unlockedTemplates')
if ($catalogue.GetProperty('schemaVersion').GetInt32() -ne 1 -or
    $templates.GetArrayLength() -ne 1 -or $templates[0].GetString() -cne '000000000000000000000001') {
    throw 'The catalogue changed during an SPT profile save and reload.'
}
if (-not $restored.SptData.ExtensionData['fixture.otherMod'].GetProperty('enabled').GetBoolean()) {
    throw 'Saving the catalogue changed another profile extension.'
}
$secondProfile = $serializer.Deserialize($baseline, $profileType)
if ($secondProfile.SptData.ExtensionData.ContainsKey($profileKey)) {
    throw 'A separate profile inherited the first catalogue.'
}
Write-Output 'PASS  Profile JSON preserves the unlock, its schema version, and unrelated extension data.'
Write-Output 'PASS  An independent profile has its own catalogue state.'

# Read signatures as metadata so Unity and its native runtime are never initialized.
$null = [Reflection.Assembly]::LoadFrom((Join-Path $installDir 'SPT_Runtime/Mono.Cecil.dll'))
$eftPath = Join-Path $installDir 'BepInEx/interop/Assembly-CSharp.dll'
$selectorMethods = @(
    'Il2CppSystem.Collections.Generic.IEnumerable`1<EFT.InventoryLogic.Item> GetItemCollections(EFT.InventoryLogic.Slot)'
    'System.Boolean Select(EFT.InventoryLogic.Item,EFT.InventoryLogic.Slot,System.Boolean,Diz.LanguageExtensions.Error&)'
)
$expectedMethods = [ordered]@{
    'EFT.MainMenuShowOperation' = @('System.Void ActivatePreparedProfile()')
    'EFT.InventoryLogic.ItemManipulator' = @(
        'Il2CppSystem.Collections.Generic.IEnumerable`1<EFT.InventoryLogic.Item> GetItemsForAddress(EFT.InventoryLogic.ItemAddress,EFT.InventoryLogic.InventoryController)'
    )
    'EFT.UI.EquipItemWindow' = @(
        'System.Void ItemSelectedHandler(EFT.InventoryLogic.Item)'
        'System.Void RefreshItemViews()'
        'System.Boolean EFT.InventoryLogic.SelectableItemContext.ISelectionContext.IsActive(EFT.InventoryLogic.ItemContext,System.String&)'
    )
    'EFT.UI.InventoryScreen' = @(
        'System.Void Show(EFT.UI.InventoryScreen/InventoryScreenController)'
    )
    'EFT.UI.TraderDealScreen' = @(
        'System.Void Show(EFT.Trading.Trader,EFT.Profile,EFT.InventoryLogic.InventoryController,EFT.UI.ETradeMode,EFT.UI.ItemUiContext,EFT.Quests.QuestController,Il2CppSystem.Collections.Generic.IEnumerable`1<EFT.Trading.Trader>,Il2CppSystem.Threading.Tasks.Task`1<Comfort.Common.IResult>,System.Boolean)'
        'System.Boolean IsValidDeal(System.Boolean&,AutoExchange/AutoExchangeData&)'
        'Il2CppSystem.Threading.Tasks.Task OnDealButtonClickAsync()'
    )
    'EFT.UI.DragAndDrop.TradingItemView' = @(
        'System.Void SetPrice(Il2CppSystem.Nullable`1<EFT.Trading.Trader/ItemPrice>)'
    )
    'EFT.Trading.Assortment' = @(
        'Il2CppSystem.Threading.Tasks.Task`1<Comfort.Common.IResult> Purchase()'
    )
    'AutoExchange' = @('Il2CppSystem.Threading.Tasks.Task`1<System.Boolean> ExchangeCurrency(EFT.InventoryLogic.ECurrencyType,System.Int32)')
    'EFT.UI.WeaponModding.WeaponModdingScreen' = @(
        'System.Void Show(EFT.InventoryLogic.Item,EFT.InventoryLogic.InventoryController,Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray`1<EFT.InventoryLogic.CompoundItem>)'
    )
    'EFT.UI.WeaponModding.DropDownMenu' = @(
        'System.Void Show(EFT.InventoryLogic.ModdingSelectableItemContext,EFT.UI.WeaponModding.ModdingScreenSlotView,EFT.InventoryLogic.ItemController)'
        'System.Void CreateDropdownModdingItemView(EFT.InventoryLogic.SelectableItemContext,EFT.InventoryLogic.Item,EFT.InventoryLogic.ItemController,UnityEngine.RectTransform)'
    )
    'EFT.UI.WeaponModding.ModdingScreenSlotView' = @(
        'System.Void Show(EFT.InventoryLogic.ModdingSelectableItemContext,EFT.UI.IItemObserverScreen,EFT.InventoryLogic.Slot,EFT.InventoryLogic.CompoundItem,EFT.UI.WeaponModding.DropDownMenu,UnityEngine.Transform,EFT.InventoryLogic.InventoryController,EFT.UI.ItemUiContext)'
        'System.Void SetLockedStatus(System.Boolean)'
        'System.Void CreateModdingItemView(EFT.InventoryLogic.SelectableItemContext,EFT.InventoryLogic.Item,EFT.InventoryLogic.ItemController,UnityEngine.Transform)'
    )
    'EFT.UI.ItemUiContext' = @(
        'System.Boolean IsAvailable(EFT.InventoryLogic.Item)'
        'EFT.UI.DragAndDrop.ItemView CreateSlotItemView(EFT.InventoryLogic.Item,EFT.InventoryLogic.ItemContext,EFT.InventoryLogic.ItemController,EFT.InventoryLogic.IItemOwner,EFT.SkillManager)'
    )
    'EFT.UI.ItemContextInteractionsSwitcher' = @(
        'System.Boolean IsActive(EFT.InventoryLogic.EItemInfoButton)'
        'Comfort.Common.IResult IsInteractive(EFT.InventoryLogic.EItemInfoButton)'
    )
    'EFT.BonusController' = @('System.Boolean HasBonus(EFT.EBonusType)')
    'EFT.UI.MenuTaskBar' = @(
        'System.Void InitBonusController(EFT.BonusController)'
        'System.Void BonusChangedHandler(System.Boolean,EFT.EBonusType)'
    )
    'EFT.InventoryLogic.WeaponModdingManipulation' = $selectorMethods
    'EFT.InventoryLogic.EditBuildManipulation' = $selectorMethods
    'EFT.InventoryLogic.DropdownManipulation' = @(
        'System.Boolean Select(EFT.InventoryLogic.Item,EFT.InventoryLogic.Slot,Diz.LanguageExtensions.Error&)'
        'System.Boolean SelectCheck(EFT.InventoryLogic.Item,EFT.InventoryLogic.Slot,Diz.LanguageExtensions.Error&)'
    )
    'EFT.UI.EditBuildScreen' = @(
        'System.Void Show(EFT.InventoryLogic.Item,EFT.InventoryLogic.Item,EFT.InventoryLogic.InventoryController,EFT.IEftSession)'
        'System.Void UpdateManipulationItems()'
        'Il2CppSystem.Threading.Tasks.Task PerformAssemble()'
        'Il2CppSystem.Collections.Generic.List`1<EFT.InventoryLogic.Item> GetMissingBuildItems(Il2CppSystem.Collections.Generic.List`1<EFT.InventoryLogic.Mod>)'
        'System.Void TryToAssembleBuild()'
    )
    'EFT.UI.EquipmentBuildsScreen' = @(
        'System.Void Show(EFT.IEftSession,EFT.InventoryLogic.BackEndInventoryController,EFT.HealthSystem.IHealthController,EFT.InventoryLogic.InventoryEquipment)'
        'System.Void SetCurrentBuild(EFT.UI.Builds.EquipmentBuild)'
        'System.Void UpdatePreview(Il2CppSystem.Collections.Generic.IEnumerable`1<EFT.InventoryLogic.Item>)'
        'System.Void EquipBuild()'
        'System.Boolean TryApplyBuild(Il2CppSystem.Collections.Generic.List`1<EFT.InventoryLogic.Item>&,Diz.LanguageExtensions.Error&)'
        'System.Void ApplyBuild(EFT.UI.Builds.EquipmentBuild)'
        'System.Void FindPresetParts(Il2CppSystem.Collections.Generic.IReadOnlyCollection`1<EFT.InventoryLogic.Item>)'
    )
    'EFT.ClientBackendSession' = @(
        'System.Void SendOperationRightNow(Il2CppSystem.Object,Comfort.Common.Callback)'
        'System.Void ApplyProfileChanges(Comfort.Common.Result`1<EFT.ClientBackendSession/QueueData>,System.Int32)'
    )
}

$module = [Mono.Cecil.ModuleDefinition]::ReadModule($eftPath)
try {
    foreach ($pair in $expectedMethods.GetEnumerator()) {
        $typeName = $pair.Key
        $type = $module.GetType($typeName)
        if ($null -eq $type) {
            throw "Missing EFT type $typeName in $eftPath"
        }
        $signatures = foreach ($method in $type.Methods) {
            $method.FullName.Replace("${typeName}::", '')
        }
        foreach ($expected in $pair.Value) {
            if ($signatures -cnotcontains $expected) {
                throw "Missing method on $typeName in $eftPath — $expected"
            }
        }
        Write-Output "PASS  $typeName has the expected method signatures."
    }
    $properties = @{
        'EFT.InventoryLogic.Item' = @('Template')
        'EFT.InventoryLogic.Slot' = @('ContainedItem')
        'EFT.UI.WeaponModding.ModdingScreenSlotView' = @('_locked', '_inventoryController')
        'EFT.UI.WeaponModding.DropDownMenu' = @('_itemsCollection', '_itemsContainer')
        'EFT.MainMenuShowOperation' = @('InventoryController', '_profileDisposables')
        'EFT.UI.EquipItemWindow' = @('_slot', '_viewList', '_placeHolder', '_itemAddress', '_inventoryController')
        'EFT.UI.DragAndDrop.GridItemView' = @('TagName', '_tagColor', 'Caption')
        'EFT.UI.DragAndDrop.TradingItemView' = @('_traderAssortment', '_price', '_currency', '_schemeIcon')
        'EFT.UI.TraderDealScreen' = @('_autoExchange', '_traderGridView', '_trader')
        'EFT.UI.ItemObserveScreen`2' = @('Item', '_manipulation')
        'EFT.UI.EditBuildScreen' = @('_itemBody', '_playerItems')
        'EFT.UI.EquipmentBuildsScreen' = @('_currentBuild', '_realInventoryController', '_isApplying', '_equipmentTabs')
        'EFT.UI.UIInputNode' = @('UI')
    }
    foreach ($entry in $properties.GetEnumerator()) {
        $names = $module.GetType($entry.Key).Properties.Name
        foreach ($name in $entry.Value) {
            if ($names -cnotcontains $name) { throw "Missing $($entry.Key).$name" }
        }
    }
    Write-Output 'PASS  Inventory and UI properties bind to the installed IL2CPP wrappers.'
} finally {
    $module.Dispose()
}

# Review these x64 sites again when EFT moves or recompiles the methods.
# PEReader reads the installed image without loading native code.
function Assert-Call([string]$name, [int]$site, [int]$target) {
    $reader = $game.GetSectionData($site).GetReader(0, 5)
    if ($reader.ReadByte() -ne 0xE8 -or $site + 5 + $reader.ReadInt32() -ne $target) {
        throw ('Review {0} at GameAssembly RVA 0x{1:X} for this build.' -f $name, $site)
    }
}

function Assert-Code([string]$name, [int]$site, [string]$hex) {
    $size = $hex.Length -shr 1
    $actual = $game.GetSectionData($site).GetReader(0, $size).ReadBytes($size)
    if ([Convert]::ToHexString($actual) -cne $hex) { throw ('Review {0} at RVA 0x{1:X}.' -f $name, $site) }
}

$game = [System.Reflection.PortableExecutable.PEReader]::new([IO.File]::OpenRead((Join-Path $installDir 'GameAssembly.dll')))
try {
    Assert-Call 'Initial menu preparation activates the profile' 0xA31F45 0xA25C60
    Assert-Call 'Profile reinitialization activates the profile' 0xA38F5E 0xA25C60
    Assert-Call 'Opening the picker refreshes the item views' 0x1763220 0x1763830
    Assert-Call 'Picker refresh queries the slot address before laying out rows' 0x1763A98 0x1155A30
    Assert-Call 'SendCallback applies the profile delta' 0xA9BDEA 0xA9C740
    Assert-Call 'SendCallback completes the waiting operation' 0xA9C0EA 0xA9ADD0
    Assert-Code 'CompleteOperation invokes the callback' 0xA9AF1D 'FFD0'
    Assert-Call 'SetCurrentBuild checks availability' 0x14F6892 0x14F79F0
    Assert-Call 'SetCurrentBuild refreshes the preview' 0x14F6A6F 0x14F6AA0
    Assert-Call 'A slot click opens the patched attachment dropdown' 0x17E3DA6 0x17E0D60
    Assert-Call 'DropDownMenu.Show creates the native rows' 0x17E13C4 0x17E19E0
    Assert-Call 'DropDownMenu.Show positions the completed menu' 0x17E1429 0x17E1DD0
    Assert-Code 'ItemObserveScreen.IsActive dispatches Select with simulate=true' 0x323CE32 '41B1014D8BC6488BD5488BCF4C8B9088010000488B80900100004889442428488D442468488944242041FFD2'
    Assert-Code 'ItemObserveScreen.ToggleSelection dispatches Select with simulate=false' 0x323D071 '4533C94D8BC6488BCD4C8B9288010000488B92900100004889542428488BD7488944242041FFD2'
    Assert-Call 'GridItemView.OnItemAdded checks the affected slot' 0x186259B 0x1862790
    Assert-Call 'GridItemView.OnItemRemoved checks the affected slot' 0x1862652 0x1862790
    Assert-Code 'ManageNewItems supplies CommandStatus.Succeed' 0xAF41F6 '41B801000000'
    Assert-Call 'ManageNewItems raises successful add events' 0xAF4203 0x1165FF0
    Assert-Code 'Item context menu queries UnlockWeaponModification' 0x1538ECB 'BA10000000'
    Assert-Call 'ShowContextMenu gets interactions for the right-clicked item' 0x15A8867 0x15A4170
    Assert-Call 'The inventory menu factory calls the patched base constructor' 0x15A4821 0x15291C0
    Assert-Call 'Magazine submenu constructs LoadMagContextInteractions' 0x1529BC0 0x153BBA0
    Assert-Call 'Container grids bind the inventory view' 0x1836345 0x183A3F0
    Assert-Code 'GridView.SetItemViewPosition uses 63 units per column' 0x183DC58 '6B46103F'
    Assert-Code 'GridView.SetItemViewPosition uses -63 units per row' 0x183DC66 '6B4614C1'
    Assert-Code 'Handbook.Init includes unknown items in the full tree' 0x11BF975 '4533C0488B5658'
    Assert-Call 'Handbook.Init builds AllNodes' 0x11BF97F 0x11C2260
    Assert-Code 'SimpleContextMenu.ShowMenu returns early when HasInteractions is false' 0x2C8C2BB '488B82C8010000488B92D0010000FFD084C00F84EE020000'
    Assert-Code 'ContextInteractions.HasSubInteractions reads the virtual SubInteractions list' 0x408A7D8 '488B8278010000488D7C2430488B9280010000FFD0'
    Assert-Call 'SetSubInteractions disposes the previous submenu binding' 0x2BA3D3D 0x1DCBE50
    Assert-Code 'ShowMenu calls the virtual CorrectPosition after populating buttons' 0x2C8C5B1 '498B80380200004D8B8040020000FFD0'
    Assert-Call 'SimpleContextMenu.CorrectPosition rebuilds the layout' 0x163AD99 0x5903A90
    Assert-Call 'GridView.Show disposes the preceding view lifetime' 0x183A5A8 0x1DCBE50
    Assert-Call 'GridView.Close disposes the view lifetime' 0x183FD4C 0x1DCBE50
    Assert-Call 'Grid.AddInternal checks the secure-container perk separately' 0x107B53D 0x107EF10
    Assert-Code 'Dynamic menu buttons read the caption from the interaction' 0x1569043 '4D8B7D18'
    Assert-Call 'Weapon submenu constructs LoadMagContextInteractions' 0x1529C8C 0x153BBA0
    Assert-Call 'Magazine preset window checks shortages' 0x199354F 0xCC5B30
    Assert-Code 'Magazine preset window sets loadingInProgress before applying' 0x1993D32 '41C684246001000001'
    Assert-Call 'Magazine preset window applies selection' 0x1993D63 0x159B3E0
    Assert-Call 'Magazine context menu applies selection' 0x153CBF6 0x159B3E0
    Assert-Call 'Magazine preset application rechecks ammunition' 0xCC9493 0xCC5B30
    Assert-Call 'Taskbar subscribes to bonus updates' 0x15C7FB7 0x253CB20
    Assert-Code 'Taskbar queries UnlockWeaponModification' 0x15C800E 'BA10000000'
    Assert-Call 'Taskbar checks the bonus' 0x15C8013 0x253E080
    Assert-Call 'Modding and Edit Build check the Workbench first' 0x1538ED3 0x253E080
    Assert-Call 'Modding and Edit Build check equipped status' 0x1538EE5 0x15364F0
    Assert-Call 'Inspect checks equipment for vital slots' 0x1551E8F 0x11176B0
    Assert-Code 'Edit Build passes the preview and original weapon separately' 0x15D49A1 '4C8B4278488B5270'
    Assert-Code 'Edit Build retains the addressed weapon as the assembly body' 0x15D4E91 '4989BE58020000'
    Assert-Call 'Raid setup checks whether to show insurance' 0xA43134 0xA3FAE0
    Assert-Call 'Group invitation checks whether to show insurance' 0xA43671 0xA3FAE0
    Assert-Code 'WeaponPreview forwards the loaded tokens to the completion method' 0x17EBCE7 'E904000000'
    Assert-Code 'WeaponPreview reads onFinished' 0x17EC223 '488B5B384885DB'
    Assert-Code 'WeaponPreview invokes onFinished in the draw scope' 0x17EC273 '488B43184C8B4328488B4B40488B12FFD0'
    Assert-Call 'The preview completion callback draws the fitted slots' 0x3588AAC 0x323E6C0
    Assert-Call 'Deal validates the offer' 0x16E5114 0x16E3AB0
    Assert-Call 'Deal approves exchange' 0x16E515B 0x1F26170
    Assert-Call 'Deal exchanges currency' 0x16E52F5 0x1F26F10
    Assert-Call 'Deal submits the purchase' 0x16E5450 0xCAE350
    Write-Output 'PASS  Native call sites for inventory acknowledgement, preset preview, dropdown order, deliveries, Workbench and Deal.'
} finally {
    $game.Dispose()
}

if ($ClientAssembly) {
    $namespace = 'Liquidwarp.Catalogue.Client'
    $plugin = [Mono.Cecil.ModuleDefinition]::ReadModule((Get-Item -LiteralPath $ClientAssembly).FullName)
    try {
        foreach ($type in $plugin.GetTypes()) {
            $genericCleanup = $type.Methods.Body.Instructions.Operand | Where-Object {
                $_ -is [Mono.Cecil.GenericInstanceMethod] -and $_.DeclaringType.FullName -ceq 'CompositeDisposable' -and
                $_.Name -ceq 'AddDisposable' -and $_.GenericArguments[0].FullName -ceq 'System.Action'
            }
            if ($genericCleanup) { throw "$($type.FullName) passes a managed cleanup action to EFT's generic AddDisposable." }
            $menuCalls = $type.Methods.Body.Instructions.Operand | Where-Object {
                $_ -is [Mono.Cecil.MethodReference] -and $_.DeclaringType.Name -ceq 'DropDownMenu' -and $_.Name -in 'Show', 'Close'
            }
            if ($menuCalls) { throw "$($type.FullName) controls the attachment dropdown." }
            if ($type.FullName -clike "$namespace.Settings*") {
                # Both null options and managed params arrays allocate a native array on every draw.
                foreach ($call in $type.Methods.Body.Instructions) {
                    if ($call.Operand.DeclaringType.FullName -cne 'UnityEngine.GUILayout' -or
                        $call.Operand.Name -cnotin 'Button', 'Label', 'BeginVertical') { continue }
                    if ($call.Previous.OpCode.Code -eq 'Ldnull' -or $call.Operand.Parameters[-1].ParameterType.IsArray) {
                        throw "F12 drawers must pass cached IL2CPP layout options to $($call.Operand.Name)."
                    }
                }
            }
        }
        $badge = $plugin.GetType("$namespace.ItemUnlockTab")
        $create = $badge.Methods | Where-Object Name -ceq 'CreateTab'
        if ($create.Body.Instructions.OpCode.Code -contains 'Newarr') {
            throw 'Badge creation must reuse the native component arrays.'
        }
        $slots = $plugin.GetType("$namespace.GearClient").Methods | Where-Object Name -ceq 'LockedAttachments'
        if ($slots.Body.Instructions.Operand.Name -ccontains 'GetEnumerator') {
            throw 'Reading fitted slots must not allocate an IL2CPP array enumerator per compound item.'
        }
        $hint = $badge.Methods | Where-Object Name -ceq 'ShowHint'
        $show = $hint.Body.Instructions | Where-Object {
            $_.Operand.DeclaringType.FullName -ceq 'EFT.UI.SimpleTooltip' -and $_.Operand.Name -ceq 'Show'
        }
        # The four arguments after the hint text are offset, delay, maxWidth and locked.
        if (!$show -or $show.Previous.Previous.OpCode.Code -eq 'Ldnull' -or
            $show.Previous.Previous.Previous.Previous.OpCode.Code -eq 'Ldnull') {
            throw 'Badge hover must supply native nullable values for tooltip offset and maxWidth.'
        }
        $traderUi = $plugin.GetType("$namespace.TraderPurchases")
        $traderCheck = $traderUi.Methods | Where-Object Name -ceq 'CanBuy'
        $fleaCheck = $plugin.GetType("$namespace.FleaPurchases").Methods | Where-Object Name -ceq 'CanPurchase'
        foreach ($check in $traderCheck, $fleaCheck) {
            if ($check.Body.Instructions.Operand.Name -cnotcontains 'PurchaseNeedsRefresh') {
                throw "Missing per-offer catalogue refresh check in $($check.FullName)."
            }
        }
        $offerHover = $traderUi.NestedTypes | Where-Object Name -ceq 'OfferTooltip'
        if ($offerHover.Methods.Body.Instructions.Operand.Name -ccontains 'Show') {
            throw 'The blocked offer hint should update the tooltip EFT already opened.'
        }
        if ($traderUi.Methods.Body.Instructions.Operand.FullName -ccontains 'System.Void EFT.Trading.Assortment::SelectItem(EFT.InventoryLogic.Item)') {
            throw 'Refreshing trader prices must preserve the native offer selection.'
        }
        $taskbar = $plugin.GetType("$namespace.EditBuildTaskBarPatch")
        $taskbarCalls = @($taskbar.Methods.Body.Instructions.Operand.Name) + @($taskbar.NestedTypes.Methods.Body.Instructions.Operand.Name)
        foreach ($call in 'add_OnBonusChanged','remove_OnBonusChanged','get__bonusDisposables','BonusChangedHandler') {
            if ($taskbarCalls -cnotcontains $call) { throw "Missing taskbar bonus integration: $call" }
        }
        $draw = $plugin.GetType("$namespace.EditBuildCarts").Methods | Where-Object Name -ceq 'Postfix'
        $editorCast = $draw.Body.Instructions.Operand | Where-Object {
            $_ -is [Mono.Cecil.GenericInstanceMethod] -and $_.Name -ceq 'TryCast' -and
            $_.GenericArguments[0].FullName -ceq 'EFT.UI.EditBuildScreen'
        }
        if (!$editorCast) { throw 'A fitted slot or dropdown row must resolve the native Edit Build screen.' }
        $dropdown = $plugin.GetType("$namespace.ModdingDropdown").Methods | Where-Object Name -ceq 'Postfix'
        $calls = $dropdown.Body.Instructions.Operand | Where-Object { $_ -is [Mono.Cecil.MethodReference] }
        foreach ($editor in 'EFT.UI.EditBuildScreen','EFT.UI.WeaponModding.WeaponModdingScreen') {
            $cast = $calls | Where-Object { $_.Name -ceq 'TryCast' -and $_.GenericArguments[0].FullName -ceq $editor }
            if (!$cast) { throw "Attachment dropdown does not resolve the native $editor." }
        }
        foreach ($call in 'get__itemsCollection','MissingMods','CreateDropdownModdingItemView') {
            if ($calls.Name -cnotcontains $call) { throw "Missing attachment dropdown integration: $call" }
        }
        foreach ($method in @(
            ($plugin.GetType("$namespace.PreviewRows").Methods | Where-Object Name -ceq 'RememberLooseStashCopy')
            ($plugin.GetType("$namespace.BuildSupplies").Methods | Where-Object Name -ceq 'Missing')
        )) {
            $gridCheck = $method.Body.Instructions.Operand | Where-Object {
                $_ -is [Mono.Cecil.GenericInstanceMethod] -and $_.Name -ceq 'TryCast' -and
                $_.GenericArguments[0].FullName -ceq 'EFT.InventoryLogic.GridItemAddress'
            }
            if (!$gridCheck) { throw "$($method.FullName) must count only grid-addressed parts as loose spares." }
        }
        $sameBuild = $plugin.GetType("$namespace.PresetItems").Methods | Where-Object Name -ceq 'SameBuild'
        $containerCasts = $sameBuild.Body.Instructions.Operand | Where-Object {
            $_ -is [Mono.Cecil.GenericInstanceMethod] -and $_.Name -ceq 'TryCast'
        } | ForEach-Object { $_.GenericArguments[0].FullName }
        foreach ($kind in 'Slot','Grid','StackSlot') {
            if ($containerCasts -cnotcontains "EFT.InventoryLogic.$kind") { throw "Preset matching must resolve native $kind containers." }
        }
        $picker = $plugin.GetType("$namespace.EquipRowsPatch")
        $pickerCalls = @($picker.Methods.Body.Instructions.Operand.Name) + @($picker.NestedTypes.Methods.Body.Instructions.Operand.Name)
        foreach ($call in 'add_Updated','remove_Updated','AddDisposable','set__refreshRequired') {
            if ($pickerCalls -cnotcontains $call) { throw "Missing picker refresh or cleanup call: $call" }
        }
        if ($pickerCalls -ccontains 'InvokeRepeating' -or $pickerCalls -ccontains 'RefreshItemViews') {
            throw 'Catalogue must let the equipment window process its own redraw.'
        }
        $redraw = $plugin.GetType("$namespace.EquipmentPresets/Preview").NestedTypes.Methods | Where-Object {
            $_.Body.Instructions.Operand.Name -ccontains 'SetCurrentBuild'
        }
        $redrawSteps = $redraw.Body.Instructions | Where-Object Operand | Where-Object {
            $_.Operand.Name -cin 'get_blocksRaycasts','SetCurrentBuild','SelectionChangedHandler'
        }
        if (($redrawSteps.Operand.Name -join ',') -cne 'get_blocksRaycasts,SetCurrentBuild,SelectionChangedHandler') {
            throw 'Preset redraw must check the input lock before rebuilding and restoring the selected tab.'
        }
        # Debug stores the negated getter in a local before the early return.
        $branch = $redrawSteps[0].Next
        while ($branch -and $branch.OpCode.Name -match '^(nop|ldc\.i4\.0|ceq|stloc(\..+)?|ldloc(\..+)?)$') {
            $branch = $branch.Next
        }
        if ($branch.OpCode.FlowControl -ne 'Cond_Branch') { throw 'Preset redraw ignores the input lock.' }
        $builder = $plugin.GetType("$namespace.PreviewRows").Methods | Where-Object Name -CEQ 'BuildWeapon'
        $construction = $builder.Body.Instructions.Operand | Where-Object { $_ -is [Mono.Cecil.MethodReference] }
        if ($construction.FullName -cnotcontains 'EFT.InventoryLogic.Item EFT.ItemFactory::CreateItem(System.String,System.String,UnparsedData)' -or
            $construction.FullName -cnotcontains 'System.Void EFT.InventoryLogic.Slot::Add(EFT.InventoryLogic.Item)') {
            throw 'Weapon previews must bind the server recipe to detached EFT items and slots.'
        }

        # An armored rig can block a previously selectable armor slot while the picker is open.
        # Require another simulation at click time, before the asynchronous issue request.
        $selection = $plugin.GetType("$namespace.EquipSelectionPatch").Methods | Where-Object Name -ceq 'Prefix'
        $simulate = $selection.Body.Instructions | Where-Object { $_.Operand.Name -ceq 'EquipItemInSlot' }
        $issue = $selection.Body.Instructions | Where-Object { $_.Operand.Name -ceq 'Equip' }
        if (!$simulate -or !$issue -or $simulate.Previous.OpCode.Name -cne 'ldc.i4.1' -or
            $simulate.Next.Operand.Name -cne 'get_Succeeded' -or $simulate.Offset -ge $issue.Offset) {
            throw 'A preview click must simulate the current slot before requesting gear.'
        }
        $guard = $simulate.Next.Next
        while ($guard -and $guard.OpCode.Name -match '^(nop|stloc(\..+)?|ldloc(\..+)?)$') { $guard = $guard.Next }
        if ($guard.OpCode.Name -notmatch '^brfalse' -or $guard.Operand.Offset -le $issue.Offset) {
            throw 'A blocked slot must skip the issue request.'
        }
        $supplyMenu = $plugin.GetType("$namespace.SupplyMenu")
        $choices = $supplyMenu.Methods | Where-Object Name -ceq 'Show'
        $interactions = $plugin.GetType("$namespace.SupplyInteractions")
        if ($interactions.BaseType.FullName -cne 'EFT.UI.BaseEmptyContextInteractions' -or
            $choices.Body.Instructions.Operand.DeclaringType.FullName -cnotcontains $interactions.FullName) {
            throw 'Supply choices need a menu whose HasInteractions checks dynamic rows.'
        }
        $openGrid = $supplyMenu.Methods | Where-Object Name -ceq 'Open'
        if ($openGrid.Body.Instructions.Operand.Name -cnotcontains 'ScreenPointToLocalPointInRectangle' -or
            $openGrid.Body.Instructions.Operand.Name -cnotcontains 'CellAt') {
            throw 'Capture the clicked cell in local grid coordinates before opening the menu.'
        }
        $categories = $plugin.GetType("$namespace.SupplyCategories")
        foreach ($method in 'get_AllInteractions','get_SubInteractions','CreateSubInteractions') {
            $override = $categories.Methods | Where-Object Name -ceq $method
            if (!$override.IsVirtual -or $override.IsNewSlot) { throw "Supply menu must override $method for native hover." }
        }
        $callbacks = $supplyMenu.NestedTypes.Methods.Body.Instructions.Operand.Name
        if ($openGrid.Body.Instructions.Operand.Name -cnotcontains 'Categories' -or
            $callbacks -cnotcontains 'SetSubInteractions' -or $callbacks -cnotcontains 'PopulateChoices' -or
            $openGrid.Body.Instructions.Operand.Name -cnotcontains 'ClearMenus') {
            throw 'The grid menu must open item submenus on hover and clear category callbacks on close.'
        }
        $loadMenu = $plugin.GetType("$namespace.Ammunition/LoadMenu").Methods | Where-Object Name -ceq 'Postfix'
        if ($loadMenu.Body.Instructions.Operand.Name -cnotcontains 'AddChoice' -or
            $loadMenu.Body.Instructions.Operand.Name -ccontains 'AddDynamicInteraction') {
            throw 'Spawned rounds must use template-based keys alongside owned ammunition.'
        }
        if ($openGrid.Body.Instructions.Operand.Name -cnotcontains 'get_CancellationToken' -or
            $supplyMenu.NestedTypes.Methods.Body.Instructions.Operand.Name -cnotcontains 'get_IsCancellationRequested') {
            throw 'Grid callbacks must check the lifetime captured when the supply menu opened.'
        }
        $shopping = $plugin.GetType("$namespace.MagazinePresets/Shopping").Methods | Where-Object Name -ceq 'Postfix'
        if ($shopping.Body.Instructions.Operand.Name -cnotcontains 'get__loadingInProgress') {
            throw 'Only filter magazine preset shortages during shopping, never during loading.'
        }
        $presetCalls = [ordered]@{
            'PresetItems/Find' = @('ShouldMatch', 'Candidates', 'ToIl2CppList')
            'PresetItems/Transfer' = @('ShouldMatch', 'SortUserItems', 'SameBuild', 'Move')
            'EquipmentPresets' = @('TryApplyBuild', 'ApplyBuild')
            'MagazinePresets' = @('FindMissingItems', 'PresetSupplies', 'Supply')
        }
        foreach ($entry in $presetCalls.GetEnumerator()) {
            $type = $plugin.GetType("$namespace.$($entry.Key)")
            $hook = @($type.Methods | Where-Object Name -cin 'Prefix','Postfix')
            if ($hook.Count -ne 1) { throw "Expected one preset hook on $($entry.Key)." }
            $calls = @($hook[0].Body.Instructions.Operand | Where-Object { $_ -is [Mono.Cecil.MethodReference] -and $_.Name -cin $entry.Value } | ForEach-Object Name)
            if (($calls -join ',') -cne ($entry.Value -join ',')) { throw "Unexpected $($entry.Key) hook calls: $calls" }
        }
        # Equipment presets allow partial grants. Magazine presets must opt into all-or-nothing.
        $magazine = $plugin.GetType("$namespace.MagazinePresets").Methods | Where-Object Name -ceq 'Prefix'
        $plan = $magazine.Body.Instructions | Where-Object { $_.Operand.Name -ceq 'PresetSupplies' }
        if ($plan.Previous.OpCode.Name -cne 'ldc.i4.1') {
            throw 'Magazine presets must require every missing round to be unlocked before issuing supplies.'
        }
        Write-Output 'PASS  Magazine preset application checks all shortages before requesting rounds.'
    } finally {
        $plugin.Dispose()
    }
    Write-Output 'PASS  Compiled client preserves dropdown, tooltip, selection, redraw, preview factory and equipment preset contracts.'

    # Bind the real F12 settings without creating a plugin or Unity object.
    $context = [Runtime.Loader.AssemblyLoadContext]::new('Catalogue F12 contracts', $true)
    $dirs = @('BepInEx/core', 'BepInEx/interop', 'BepInEx/plugins/sptushonka') | ForEach-Object { Join-Path $installDir $_ }
    $resolver = [Func[Runtime.Loader.AssemblyLoadContext,Reflection.AssemblyName,Reflection.Assembly]]{
        param($loader, $name)
        foreach ($dir in $dirs) {
            $path = Join-Path $dir ($name.Name + '.dll')
            if ([IO.File]::Exists($path)) { return $loader.LoadFromAssemblyPath($path) }
        }
        return $null
    }
    $context.add_Resolving($resolver)
    try {
        $client = $context.LoadFromAssemblyPath((Get-Item -LiteralPath $ClientAssembly).FullName)
        $bep = $context.LoadFromAssemblyPath((Join-Path $dirs[0] 'BepInEx.Core.dll'))
        $configType = $bep.GetType('BepInEx.Configuration.ConfigFile', $true)
        $temp = [IO.Path]::Combine([IO.Path]::GetTempPath(), [IO.Path]::GetRandomFileName())
        $config = $configType.GetConstructor([type[]]@([string], [bool])).Invoke([object[]]@($temp, $false))
        $config.SaveOnConfigSet = $false
        $flags = [Reflection.BindingFlags]'NonPublic, Static'
        $settings = $client.GetType("$namespace.Settings", $true)
        $settings.GetMethod('Bind', $flags).Invoke($null, (, $config))
        $switches = @($config.Keys | Where-Object { $config[$_].SettingType -eq [bool] })
        $buttons = @($config.Keys | Where-Object Section -ceq 'Debug')
        if ($config.Count -ne 11 -or $switches.Count -ne 9 -or $buttons.Count -ne 2) { throw 'Unexpected F12 controls.' }
        foreach ($key in $switches) {
            if (!$config[$key].BoxedValue) { throw "Expected $key to default on." }
        }
        foreach ($key in $buttons) {
            if (!$config[$key].Description.Tags[0].CustomDrawer) { throw "Missing F12 button for $key." }
        }
        $config['Stash', 'Show stash cleanup button'].BoxedValue = $false
        $config['Modding', 'Modify equipped gear'].BoxedValue = $false
        if ($settings.GetField('ModifyEquippedGear', $flags).GetValue($null).Value -or
            !$settings.GetField('EarlyWorkbench', $flags).GetValue($null).Value) { throw 'The equipped and Workbench switches are coupled.' }
        if ($settings.GetField('ShowStashDiscard', $flags).GetValue($null).Value -or
            !$settings.GetField('DiscardParts', $flags).GetValue($null).Value) { throw 'The stash and modding switches are coupled.' }
        $insurance = $client.GetType("$namespace.InsuredItemEligibilityPatch", $true).GetMethod('Postfix', $flags)
        $interactive = $client.GetType("$namespace.InsuranceEligibilityPatch", $true).GetMethod('Prefix', $flags)
        $menu = $client.GetType("$namespace.InsuranceMenuPatch", $true).GetMethod('Postfix', $flags)
        $blocks = $menu.DeclaringType.GetMethod('Blocks', $flags)
        $buttonType = $menu.GetParameters()[0].ParameterType
        foreach ($disabled in $true, $false) {
            $config['Insurance', 'Disable insurance'].BoxedValue = $disabled
            foreach ($button in 'Insure', 'Modding') {
                $action = [Enum]::Parse($buttonType, $button)
                $blocked = $disabled -and $button -eq 'Insure'
                if ($blocks.Invoke($null, (, $action)) -ne $blocked) {
                    throw "Incorrect insurance restriction for $button with Disable insurance set to $disabled."
                }
                # The blocked branch creates a native FailedResult, which requires the running game.
                if (!$blocked -and !$interactive.Invoke($null, [object[]]@($action, $null))) {
                    throw "Unexpected interaction block for $button with Disable insurance set to $disabled."
                }
            }
            foreach ($eligible in $true, $false) {
                $arguments = [object[]]@($eligible)
                $insurance.Invoke($null, $arguments)
                if ($arguments[0] -ne ($eligible -and !$disabled)) { throw 'Incorrect insurance eligibility result.' }
                foreach ($button in 'Insure', 'Modding') {
                    $arguments = [object[]]@([Enum]::Parse($buttonType, $button), $eligible)
                    $menu.Invoke($null, $arguments)
                    if ($arguments[1] -ne ($eligible -and !($disabled -and $button -eq 'Insure'))) {
                        throw "Incorrect menu visibility for $button with Disable insurance set to $disabled."
                    }
                }
            }
        }
        try {
            foreach ($hasGearSetting in $false, $true) {
                $saved = "[Modding]`nModify equipped weapons = false`n"
                if ($hasGearSetting) { $saved += "Modify equipped gear = true`n" }
                [IO.File]::WriteAllText($temp, $saved)
                $upgraded = $configType.GetConstructor([type[]]@([string], [bool])).Invoke([object[]]@($temp, $false))
                $upgraded.SaveOnConfigSet = $false
                $settings.GetMethod('Bind', $flags).Invoke($null, (, $upgraded))
                if ($upgraded.Count -ne $config.Count -or $upgraded['Modding', 'Modify equipped gear'].BoxedValue -ne $hasGearSetting) {
                    throw 'The single gear switch must preserve the weapon preference unless a gear preference already exists.'
                }
            }
            $tradingKeys = [ordered]@{
                'Prevent buying unlocked gear from traders' = 'Prevent buying unlocked items from traders'
                'Prevent buying unlocked gear on the flea market' = 'Prevent buying unlocked items on the flea market'
                'Prevent selling gear you can spawn to traders' = 'Prevent selling unlocked items to traders'
                'Prevent listing gear you can spawn on the flea market' = 'Prevent listing unlocked items on the flea market'
            }
            foreach ($disabled in $tradingKeys.Keys) {
                # Migrate one disabled switch at a time. A saved new key overrides its old value.
                $saved = @('[Trading]', "$disabled = false")
                foreach ($key in $tradingKeys.Keys) {
                    if ($key -cne $disabled) { $saved += "$key = false", "$($tradingKeys[$key]) = true" }
                }
                [IO.File]::WriteAllLines($temp, [string[]]$saved)
                $upgraded = $configType.GetConstructor([type[]]@([string], [bool])).Invoke([object[]]@($temp, $false))
                $upgraded.SaveOnConfigSet = $false
                $settings.GetMethod('Bind', $flags).Invoke($null, (, $upgraded))
                $upgraded.Save()
                $written = [IO.File]::ReadAllText($temp)
                foreach ($key in $tradingKeys.Keys) {
                    $name = $tradingKeys[$key]
                    if ($written.Contains("$key =") -or $upgraded['Trading', $name].BoxedValue -ne ($key -cne $disabled)) {
                        throw "Trading preference migration failed for $name."
                    }
                }
            }
        } finally {
            [IO.File]::Delete($temp)
        }
        Write-Output 'PASS  F12 defaults, debug drawers, equipped gear and trading preference migration, stash/discard switches and insurance rules.'
    } finally {
        $context.remove_Resolving($resolver)
        $context.Unload()
    }
}
Write-Output 'RUNTIME ONLY  Native detours, delayed UI refresh, hover and click behavior, and payment/discard effects.'
