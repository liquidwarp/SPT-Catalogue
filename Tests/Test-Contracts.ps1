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
$eftPath = Join-Path $installDir 'EscapeFromTarkov_Data/Managed/Assembly-CSharp.dll'
$selectorMethods = @(
    'System.Collections.Generic.IEnumerable`1<EFT.InventoryLogic.Item> GetItemCollections(EFT.InventoryLogic.Slot)'
    'System.Boolean Select(EFT.InventoryLogic.Item,EFT.InventoryLogic.Slot,System.Boolean,Diz.LanguageExtensions.Error&)'
)
$expectedMethods = [ordered]@{
    'EFT.UI.EquipItemWindow' = @(
        'System.Collections.Generic.IEnumerable`1<EFT.InventoryLogic.Item> GetAvailableItems()'
        'System.Void ItemSelectedHandler(EFT.InventoryLogic.Item)'
        'System.Void RefreshItemViews()'
        'System.Boolean EFT.InventoryLogic.SelectableItemContext.ISelectionContext.IsActive(EFT.InventoryLogic.ItemContext,System.String&)'
    )
    'EFT.UI.InventoryScreen' = @(
        'System.Void Show(EFT.UI.InventoryScreen/InventoryScreenController)'
    )
    'EFT.UI.TraderDealScreen' = @(
        'System.Void Show(EFT.Trading.Trader,EFT.Profile,EFT.InventoryLogic.InventoryController,EFT.UI.ETradeMode,EFT.UI.ItemUiContext,EFT.Quests.QuestController,System.Collections.Generic.IEnumerable`1<EFT.Trading.Trader>)'
        'System.Boolean IsValidDeal(System.Boolean&,AutoExchange/AutoExchangeData&)'
        'System.Threading.Tasks.Task OnDealButtonClickAsync()'
    )
    'EFT.UI.DragAndDrop.TradingItemView' = @(
        'System.Void SetPrice(System.Nullable`1<EFT.Trading.Trader/ItemPrice>)'
    )
    'EFT.Trading.Assortment' = @(
        'System.Threading.Tasks.Task`1<Comfort.Common.IResult> Purchase()'
    )
    'AutoExchange' = @('System.Threading.Tasks.Task`1<System.Boolean> ExchangeCurrency(EFT.InventoryLogic.ECurrencyType,System.Int32)')
    'EFT.UI.WeaponModding.WeaponModdingScreen' = @(
        'System.Void Show(EFT.InventoryLogic.Item,EFT.InventoryLogic.InventoryController,EFT.InventoryLogic.CompoundItem[])'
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
        'EFT.UI.DragAndDrop.ItemView CreateSlotItemView(EFT.InventoryLogic.Item,EFT.InventoryLogic.ItemContext,EFT.InventoryLogic.ItemController,EFT.InventoryLogic.IItemOwner,EFT.SkillManager)'
    )
    'EFT.UI.ItemContextInteractionsSwitcher' = @(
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
        'System.Void method_15()'
        'System.Threading.Tasks.Task PerformAssemble(System.Collections.Generic.IEnumerable`1<EFT.InventoryLogic.Mod>)'
        'System.Collections.Generic.List`1<EFT.InventoryLogic.Item> GetMissingBuildItems(System.Collections.Generic.List`1<EFT.InventoryLogic.Mod>)'
        'System.Void TryToAssembleBuild()'
    )
    'EFT.UI.EquipmentBuildsScreen' = @(
        'System.Void Show(EFT.IEftSession,EFT.InventoryLogic.BackEndInventoryController,EFT.HealthSystem.IHealthController,EFT.InventoryLogic.InventoryEquipment)'
        'System.Void SetCurrentBuild(EFT.UI.Builds.EquipmentBuild)'
        'System.Void UpdatePreview(System.Collections.Generic.IEnumerable`1<EFT.InventoryLogic.Item>)'
        'System.Void EquipBuild()'
        'System.Boolean TryApplyBuild(System.Collections.Generic.List`1<EFT.InventoryLogic.Item>&,Diz.LanguageExtensions.Error&)'
        'System.Void ApplyBuild(EFT.UI.Builds.EquipmentBuild)'
        'System.Void FindPresetParts(System.Collections.Generic.IReadOnlyCollection`1<EFT.InventoryLogic.Item>)'
    )
    'EFT.ClientBackendSession' = @(
        'System.Void SendOperationRightNow(System.Object,Comfort.Common.Callback)'
        'System.Void ApplyProfileChanges(Comfort.Common.Result`1<EFT.ClientBackendSession/QueueData>)'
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
    $fields = @{
        'EFT.UI.WeaponModding.ModdingScreenSlotView' = @('_locked', '_menu', '_inventoryController')
        'EFT.UI.EquipItemWindow' = @('_slot', '_viewList', '_placeHolder', '_inventoryController')
        'EFT.UI.DragAndDrop.GridItemView' = @('TagName', '_tagColor', 'Caption')
        'EFT.UI.DragAndDrop.TradingItemView' = @('_traderAssortment', '_price', '_currency', '_schemeIcon')
        'EFT.UI.TraderDealScreen' = @('_autoExchange', '_traderGridView', '_trader')
        'EFT.UI.ItemObserveScreen`2' = @('Item', '_manipulation')
        'EFT.UI.EditBuildScreen' = @('_itemBody', '_playerItems')
        'EFT.UI.EquipmentBuildsScreen' = @('_currentBuild', '_realInventoryController', '_isApplying', '_equipmentTabs')
        'EFT.UI.UIInputNode' = @('UI')
    }
    foreach ($entry in $fields.GetEnumerator()) {
        $names = $module.GetType($entry.Key).Fields.Name
        foreach ($name in $entry.Value) {
            if ($names -cnotcontains $name) { throw "Missing $($entry.Key).$name" }
        }
    }
    $slotFactory = $module.GetType('EFT.UI.ItemUiContext').Methods | Where-Object Name -CEQ 'CreateSlotItemView'
    $views = $slotFactory.Body.Instructions | Where-Object { $_.Operand.Name -ceq 'Create' } |
        ForEach-Object { $_.Operand.DeclaringType.FullName }
    foreach ($view in 'SelectableSlotItemView', 'TextOnlySelectableSlotItemView') {
        if ($views -cnotcontains "EFT.UI.DragAndDrop.$view") { throw "Missing equipment picker layout $view" }
    }
    $textRow = $module.GetType('EFT.UI.DragAndDrop.TextOnlySelectableSlotItemView')
    $factory = $textRow.Methods | Where-Object Name -ceq 'Create'
    $bindSteps = $factory.Body.Instructions.Operand.Name | Where-Object { $_ -cin 'NewTextOnlySelectableSlotItemView', 'Init' }
    if (($bindSteps -join ',') -cne 'NewTextOnlySelectableSlotItemView,Init') {
        throw 'The text-row image must be restored after binding and before EFT initializes the view.'
    }
    Write-Output 'PASS  The equipment picker has distinct icon and text row factories and native tag bindings.'

    $menuShow = $module.GetType('EFT.UI.WeaponModding.DropDownMenu').Methods | Where-Object Name -ceq 'Show'
    $menuSteps = $menuShow.Body.Instructions.Operand | Where-Object {
        $_ -is [Mono.Cecil.MethodReference] -and $_.Name -cin 'GetAllItems', 'CreateDropdownModdingItemView', 'Invoke', 'UpdatePosition'
    }
    if (($menuSteps.Name -join ',') -cne 'GetAllItems,CreateDropdownModdingItemView,Invoke,UpdatePosition' -or
        $menuShow.Body.Instructions.Operand.Name -cnotcontains '_onMenuOpen') {
        throw 'EFT must open the attachment menu after creating its rows and before positioning it.'
    }

    $controllerType = $module.GetType('EFT.UI.Screens.ScreenManager`1/ScreenController`2')
    $forward = ($controllerType.NestedTypes | Where-Object Name -ceq 'CG_PrepareShow').Methods | Where-Object Name -ceq 'MoveNext'
    $back = $controllerType.Methods | Where-Object Name -ceq 'ShowScreenAsPrevious'
    $navSteps = { param($method)
        ($method.Body.Instructions.Operand | Where-Object {
            $_ -is [Mono.Cecil.MethodReference] -and $_.Name -cin 'InitScreen', 'set_CurrentBaseScreenController', 'DisplayScreen'
        }).Name -join ','
    }
    if ((& $navSteps $forward) -cne 'set_CurrentBaseScreenController,InitScreen' -or
        (& $navSteps $back) -cne 'InitScreen,DisplayScreen,set_CurrentBaseScreenController') {
        throw 'Check the editor screen registration and controller binding on forward and Back navigation.'
    }

    $selection = $module.GetType('EFT.UI.EquipmentBuildsScreen').Methods | Where-Object Name -ceq 'SetCurrentBuild'
    $previewSteps = $selection.Body.Instructions.Operand | Where-Object {
        $_ -is [Mono.Cecil.MethodReference] -and $_.Name -cin 'TryApplyBuild', 'set_Interactable', 'set_sprite', 'UpdatePreview'
    }
    if (($previewSteps.Name -join ',') -cne 'TryApplyBuild,set_Interactable,set_sprite,UpdatePreview') {
        throw 'Preset selection no longer sets equip availability and the icon before drawing missing items.'
    }
    $applyPreset = $module.GetType('EFT.UI.EquipmentBuildsScreen/CG_SendOperationsToBackend').Methods | Where-Object Name -ceq 'MoveNext'
    $applySteps = $applyPreset.Body.Instructions | Where-Object {
        $_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.Name -cin 'set_blocksRaycasts','TryRunNetworkTransaction','QuickMoveFromSortingTable','CloseScreen'
    }
    if (($applySteps.Operand.Name -join ',') -cne 'set_blocksRaycasts,TryRunNetworkTransaction,QuickMoveFromSortingTable,CloseScreen' -or
        $applySteps[0].Previous.OpCode.Code -ne 'Ldc_I4_0') {
        throw 'Preset refresh depends on EFT blocking input from the first equip move until the screen closes.'
    }

    $gridMethods = $module.GetType('EFT.UI.DragAndDrop.GridItemView').Methods
    $checkSlot = $gridMethods | Where-Object Name -ceq 'CheckSlot'
    if ($checkSlot.Body.Instructions.Operand.Name -cnotcontains 'UpdateInfo') { throw 'A changed attachment no longer repaints the parent tile.' }
    foreach ($method in $gridMethods | Where-Object Name -cin 'OnItemAdded', 'OnItemRemoved') {
        if ($method.Body.Instructions.Operand.FullName -cnotcontains $checkSlot.FullName) { throw "Check slot refresh in $($method.Name)." }
    }

    $modification = $module.GetType('EFT.EBonusType').Fields | Where-Object Name -CEQ 'UnlockWeaponModification'
    $contextMenu = $module.GetType('EFT.UI.ItemContextInteractionsSwitcher').Methods | Where-Object Name -CEQ 'IsInteractive'
    $taskBar = $module.GetType('EFT.UI.MenuTaskBar').Methods | Where-Object Name -CEQ 'InitBonusController'
    foreach ($gate in $contextMenu, $taskBar) {
        $usesWorkbench = $gate.Body.Instructions | Where-Object {
            $_.Operand.FullName -ceq 'System.Boolean EFT.BonusController::HasBonus(EFT.EBonusType)' -and
            $_.Previous.Operand -eq $modification.Constant
        }
        if (-not $usesWorkbench) { throw "Workbench eligibility check missing from $($gate.FullName)" }
    }
    Write-Output 'PASS  The item context menu and Edit Build taskbar query the weapon modification bonus.'

    $callback = $module.GetType('EFT.ClientBackendSession').Methods | Where-Object Name -CEQ 'SendCallback'
    $calls = @($callback.Body.Instructions | Where-Object { $_.Operand -is [Mono.Cecil.MethodReference] } |
        ForEach-Object { $_.Operand.FullName })
    $apply = [Array]::FindIndex($calls, [Predicate[object]]{ param($m) $m -like '*::ApplyProfileChanges(*' })
    $notify = [Array]::FindIndex($calls, [Predicate[object]]{ param($m) $m -like '*Comfort.Common.Callback::Invoke(*' })
    if ($apply -lt 0 -or $notify -le $apply) { throw 'EFT no longer applies the inventory delta before the immediate callback.' }
    $deliveries = $module.GetType('EFT.ProfileUpdatesHandler').Methods | Where-Object Name -ceq 'ManageNewItems'
    $confirmedAdd = $deliveries.Body.Instructions | Where-Object {
        $_.Operand.DeclaringType.FullName -ceq 'EFT.InventoryLogic.AddResult' -and $_.Operand.Name -ceq 'RaiseEvents' -and
        $_.Previous.OpCode.Code -eq 'Ldc_I4_1' # CommandStatus.Succeed
    }
    if (!$confirmedAdd) { throw 'Profile deliveries no longer report successful inventory additions.' }
    Write-Output 'PASS  Selector field bindings and the inventory acknowledgement order match the installed client.'

    $deal = $module.GetType('EFT.UI.TraderDealScreen/CG_OnDealButtonClickAsync').Methods | Where-Object Name -ceq 'MoveNext'
    $steps = $deal.Body.Instructions.Operand | Where-Object {
        $_ -is [Mono.Cecil.MethodReference] -and $_.Name -cin 'IsValidDeal','ApproveAutoExchange','ExchangeCurrency','Purchase'
    }
    if (($steps.Name -join ',') -cne 'IsValidDeal,ApproveAutoExchange,ExchangeCurrency,Purchase') {
        throw 'The trader Deal action changed its validation or payment order.'
    }
} finally {
    $module.Dispose()
}

if ($ClientAssembly) {
    $null = [Reflection.Assembly]::LoadFrom((Join-Path $installDir 'SPT_Runtime/0Harmony.dll'))
    $null = [Reflection.Assembly]::LoadFrom((Join-Path $installDir 'BepInEx/plugins/spt/spt-common.dll'))
    $client = [Reflection.Assembly]::LoadFrom((Get-Item -LiteralPath $ClientAssembly).FullName)
    $null = [Reflection.Assembly]::LoadFrom($eftPath)
    $null = [Reflection.Assembly]::LoadFrom((Join-Path $installDir 'EscapeFromTarkov_Data/Managed/UnityEngine.dll'))
    $null = [Reflection.Assembly]::LoadFrom((Join-Path $installDir 'EscapeFromTarkov_Data/Managed/Comfort.dll'))
    $flags = [Reflection.BindingFlags]'NonPublic, Static'
    $namespace = 'Liquidwarp.Catalogue.Client'
    $null = [Reflection.Assembly]::LoadFrom((Join-Path $installDir 'BepInEx/core/BepInEx.dll'))
    $config = [BepInEx.Configuration.ConfigFile]::new((Join-Path ([IO.Path]::GetTempPath()) ([IO.Path]::GetRandomFileName())), $false)
    $config.SaveOnConfigSet = $false
    $settings = $client.GetType("$namespace.Settings")
    $settings.GetMethod('Bind', $flags).Invoke($null, (, $config))
    $discardSwitch = $settings.GetField('DiscardParts', $flags).GetValue($null)
    $stashButton = $config['Stash', 'Show stash cleanup button']
    $buySwitch = $settings.GetField('PreventBuying', $flags).GetValue($null)
    $fleaSwitch = $config['Trading', 'Prevent buying unlocked gear on the flea market']
    $traderSale = $config['Trading', 'Prevent selling gear you can spawn to traders']
    $fleaListing = $config['Trading', 'Prevent listing gear you can spawn on the flea market']
    $workbenchSwitch = $settings.GetField('EarlyWorkbench', $flags).GetValue($null)
    $insuranceSwitch = $config['Insurance', 'Disable insurance']
    if (!$stashButton.BoxedValue -or !$discardSwitch.Value -or !$buySwitch.Value -or !$fleaSwitch.BoxedValue -or
        !$traderSale.BoxedValue -or !$fleaListing.BoxedValue -or !$workbenchSwitch.Value -or !$insuranceSwitch.BoxedValue -or $config.Count -ne 10) {
        throw 'F12 must expose eight default-on switches and two debug actions.'
    }
    $stashButton.BoxedValue = $false
    if ($settings.GetField('ShowStashDiscard', $flags).GetValue($null).Value -or !$discardSwitch.Value) {
        throw 'Stash button visibility must change independently of automatic part discard.'
    }
    $stashButton.BoxedValue = $true
    foreach ($key in $config.Keys | Where-Object Section -eq 'Debug') {
        if (!$config[$key].Description.Tags[0].CustomDrawer) { throw "Missing F12 button for $key." }
    }
    $plugin = [Mono.Cecil.ModuleDefinition]::ReadModule($client.Location)
    try {
        foreach ($type in $plugin.GetTypes()) {
            $menuCalls = $type.Methods.Body.Instructions.Operand | Where-Object {
                $_ -is [Mono.Cecil.MethodReference] -and $_.DeclaringType.Name -ceq 'DropDownMenu' -and $_.Name -in 'Show', 'Close'
            }
            if ($menuCalls) { throw "$($type.FullName) controls the attachment dropdown." }
        }
        $traderUi = $plugin.GetType("$namespace.TraderPurchases")
        $offerHover = $traderUi.NestedTypes | Where-Object Name -ceq 'OfferTooltip'
        if ($offerHover.Methods.Body.Instructions.Operand.Name -ccontains 'Show') {
            throw 'Showing a second tooltip clears the Mod Source tab attached to the original.'
        }
        if ($traderUi.Methods.Body.Instructions.Operand.FullName -ccontains 'System.Void EFT.Trading.Assortment::SelectItem(EFT.InventoryLogic.Item)') {
            throw 'Refreshing trader prices must preserve the native offer selection.'
        }
        $pickerWatcher = $plugin.GetType("$namespace.SelectorRefresh")
        if ($pickerWatcher.Methods.Body.Instructions.Operand.Name -ccontains 'InvokeRepeating') {
            throw 'An idle selector must not poll the catalogue.'
        }
        $redraw = $plugin.GetType("$namespace.EquipmentPresets/Preview").NestedTypes.Methods | Where-Object {
            $_.Body.Instructions.Operand.Name -ccontains 'SetCurrentBuild'
        }
        $redrawSteps = $redraw.Body.Instructions | Where-Object Operand | Where-Object {
            $_.Operand.Name -cin 'get_blocksRaycasts','SetCurrentBuild','SelectionChangedHandler'
        }
        if (($redrawSteps.Operand.Name -join ',') -cne 'get_blocksRaycasts,SetCurrentBuild,SelectionChangedHandler' -or
            $redrawSteps[0].Next.OpCode.FlowControl -ne 'Cond_Branch') {
            throw 'Preset redraw must check the input lock before rebuilding and restoring the selected tab.'
        }
        $builder = $plugin.GetType("$namespace.PreviewRows").Methods | Where-Object Name -CEQ 'BuildWeapon'
        $construction = $builder.Body.Instructions.Operand | Where-Object { $_ -is [Mono.Cecil.MethodReference] }
        if ($construction.FullName -cnotcontains 'EFT.InventoryLogic.Item EFT.ItemFactory::CreateItem(System.String,System.String,UnparsedData)' -or
            $construction.FullName -cnotcontains 'System.Void EFT.InventoryLogic.Slot::Add(EFT.InventoryLogic.Item)') {
            throw 'Weapon previews must bind the server recipe to detached EFT items and slots.'
        }
    } finally {
        $plugin.Dispose()
    }

    function New-SaleTemplate([string]$id, [EFT.InventoryLogic.ItemTemplate]$parent) {
        $tpl = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.InventoryLogic.ItemTemplate])
        $tpl._id = [EFT.MongoID]$id
        $tpl._type = [EFT.InventoryLogic.NodeType]::Item
        $tpl.Width = $tpl.Height = 1
        $tpl.Parent = $parent
        return $tpl
    }

    # Live Modding can offer a catalogue copy and a physical part with the same template.
    $template = [EFT.InventoryLogic.ModTemplate]::new()
    $template._id = [EFT.MongoID]'000000000000000000000011'
    $template.Width = $template.Height = $template.StackObjectsCount = $template.StackMaxSize = 1
    $template.ConflictingItems = [string[]]@()
    $pickerItem = [EFT.InventoryLogic.Mod]::new('000000000000000000000012', $template)
    $fittedItem = [EFT.InventoryLogic.Mod]::new('000000000000000000000013', $template)
    $gear = $client.GetType("$namespace.GearClient")
    $unlocks = $gear.GetField('Unlocked', $flags).GetValue($null)
    $revision = $gear.GetField('_revision', $flags)
    $originalRevision = $revision.GetValue($null)
    $dropdown = $client.GetType("$namespace.ModdingDropdown")
    $previewRows = $client.GetType("$namespace.PreviewRows")
    $cache = $previewRows.GetField('ByTemplate', $flags).GetValue($null)
    $harmony = [HarmonyLib.Harmony]::new('catalogue.tests.selectors')
    try {
        $harmony.PatchAll($client)
        $company = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.UI.Insurance.InsuranceCompany])
        $wrapped = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.UI.Insurance.InsuredItem])
        $insuranceTemplate = New-SaleTemplate '000000000000000000000081' $null
        $insuranceTemplate.IsAlwaysAvailableForInsurance = $true
        $itemToInsure = [EFT.InventoryLogic.Item]::new('000000000000000000000082', $insuranceTemplate)
        $wrapped.Item = $itemToInsure
        # Exercise the same Insure command that EFT evaluates when opening an owned item's menu.
        $owner = [EFT.InventoryLogic.ItemController]::new($itemToInsure, 'stash', 'Stash', $false, 'HideoutProduction')
        $itemMenu = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.UI.ItemContextInteractionsSwitcher])
        $itemMenu._itemController = $owner
        $itemMenu._item = $itemToInsure
        $itemMenu._insurance = $company
        $company._insuredItems = [Diz.Binding.UpdatableBindableList[EFT.UI.Insurance.InsuredItem]]::new()
        foreach ($disabled in $false, $true) {
            $insuranceSwitch.BoxedValue = $disabled
            foreach ($eligible in $true, $false) {
                $insuranceTemplate.InsuranceDisabled = !$eligible
                $expected = $eligible -and !$disabled
                if ($company.ItemTypeAvailableForInsurance($itemToInsure) -ne $expected -or
                    $company.ItemTypeAvailableForInsurance($wrapped) -ne $expected) {
                    throw "Insurance eligibility mismatch for Disable insurance=$disabled and eligible=$eligible."
                }
                $action = $itemMenu.IsInteractive([EFT.InventoryLogic.EItemInfoButton]::Insure)
                if ($action.Succeed -ne $expected) {
                    throw "Unexpected stash Insure action for Disable insurance=$disabled and eligible=$eligible."
                }
            }
        }
        $insuranceScreen = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.UI.Matchmaker.MatchmakerInsuranceScreen+InsuranceScreenController])
        $advances = [Collections.Generic.List[int]]::new()
        $insuranceScreen.add_OnShowNextScreen({ $advances.Add(1) })
        $insuranceScreen.ShowScreen([EFT.UI.Screens.EScreenState]0)
        if ($advances.Count -ne 1) { throw 'Raid preparation must advance exactly once past insurance.' }
        $skipInsurance = $client.GetType("$namespace.SkipInsuranceScreenPatch").GetMethod('Prefix', $flags)
        $acceptScreen = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.UI.Matchmaker.MatchMakerAcceptScreen+MatchmakerAcceptScreenController])
        if (!$skipInsurance.Invoke($null, @( $acceptScreen ))) { throw 'Other matchmaker screens must open normally.' }
        $insuranceSwitch.BoxedValue = $false
        if (!$skipInsurance.Invoke($null, @( $insuranceScreen )) -or $advances.Count -ne 1) {
            throw 'Turning off Disable insurance must restore the normal insurance screen.'
        }
        $insuranceSwitch.BoxedValue = $true
        Write-Output 'PASS  Both insurance eligibility checks and the pre-raid screen follow the local F12 switch.'
        $planner = [EFT.InventoryLogic.WeaponAssembler].GetMethod('AssembleAsync')
        if ([HarmonyLib.Harmony]::GetPatchInfo($planner).Owners -contains $harmony.Id) { throw 'Catalogue must leave the assembly planner to EFT.' }
        $inspectHooks = [HarmonyLib.Harmony]::GetPatchInfo([EFT.UI.ItemSpecificationPanel].GetMethod('method_1'))
        if ($inspectHooks.Owners -contains $harmony.Id) { throw 'The mod still modifies the inspect description.' }
        if ([HarmonyLib.Harmony]::GetPatchInfo([EFT.Trading.Assortment].GetMethod('SelectItem')).Owners -contains $harmony.Id) {
            throw 'Catalogue should leave trader selection to EFT.'
        }
        $buildAvailability = [HarmonyLib.Harmony]::GetPatchInfo([EFT.UI.EditBuildScreen].GetMethod('CheckForVitalParts'))
        if ($buildAvailability.Postfixes.owner -notcontains $harmony.Id -or $buildAvailability.Prefixes.owner -contains $harmony.Id) {
            throw 'Catalogue must let EFT check the plan before enabling assembly for an unlocked receiver.'
        }
        $traderHover = [EFT.UI.DragAndDrop.TradingItemView].GetMethod('ShowTooltip')
        $hoverHooks = [HarmonyLib.Harmony]::GetPatchInfo($traderHover)
        if ($hoverHooks.Postfixes.owner -notcontains $harmony.Id -or $hoverHooks.Prefixes.owner -contains $harmony.Id) {
            throw 'Catalogue must let the trader build its tooltip and Mod Source tab before editing the hint.'
        }
        $sourcePlugin = Join-Path $installDir 'BepInEx/plugins/ModSource/ModSource.dll'
        if (Test-Path -LiteralPath $sourcePlugin) {
            $sourceAssembly = [Reflection.Assembly]::LoadFrom($sourcePlugin)
            $sourceHooks = [HarmonyLib.Harmony]::new('catalogue.tests.modsource')
            try {
                foreach ($hook in 'TradingItemTooltipPatch', 'SimpleTooltipShowPatch') {
                    $null = $sourceHooks.CreateClassProcessor($sourceAssembly.GetType("ModSource.$hook", $true)).Patch()
                }
                $calls = [HarmonyLib.PatchProcessor]::GetCurrentInstructions($traderHover).operand |
                    Where-Object { $_ -is [Reflection.MethodInfo] }
                $origin = [array]::IndexOf($calls.Name, 'ForOffer')
                $show = [EFT.UI.SimpleTooltip].GetMethod('Show', [Reflection.BindingFlags]'DeclaredOnly, Public, Instance')
                if ($origin -lt 0 -or $origin -ge [array]::IndexOf($calls.Name, 'Show') -or
                    [HarmonyLib.Harmony]::GetPatchInfo($show).Postfixes.owner -notcontains $sourceHooks.Id) {
                    throw 'Mod Source must identify the trader offer before the tooltip opens and its origin tab is drawn.'
                }
                Write-Output 'PASS  Mod Source and Catalogue preserve the trader offer lookup and the origin-tab display hook.'
            } finally {
                $sourceHooks.UnpatchSelf()
            }
        }
        $tags = [HarmonyLib.Harmony]::GetPatchInfo([EFT.UI.EquipItemWindow].GetMethod('RefreshItemViews')).Postfixes | Where-Object owner -eq $harmony.Id
        if ($tags.priority -notcontains [HarmonyLib.Priority]::Last) {
            throw 'The equipment picker must label previews after location tags have been drawn.'
        }
        foreach ($method in @([EFT.InventoryLogic.WeaponModdingManipulation].GetMethod('GetItemCollections'),
                              [EFT.InventoryLogic.EditBuildManipulation].GetMethod('GetItemCollections'),
                              [EFT.UI.WeaponModding.DropDownMenu].GetMethod('CreateDropdownModdingItemView'),
                              [EFT.UI.WeaponModding.ModdingScreenSlotView].GetMethod('CreateModdingItemView'))) {
            if ([HarmonyLib.Harmony]::GetPatchInfo($method).Owners -contains $harmony.Id) {
                throw "Editor rows should no longer need a patch on $method."
            }
        }
        foreach ($screenType in [EFT.UI.WeaponModding.WeaponModdingScreen], [EFT.UI.EditBuildScreen], [EFT.UI.EquipmentBuildsScreen]) {
            foreach ($show in $screenType.GetMethods() | Where-Object Name -ceq 'Show') {
                if ([HarmonyLib.Harmony]::GetPatchInfo($show).Owners -contains $harmony.Id) {
                    throw "Catalogue still patches $screenType.Show."
                }
            }
        }
        $nativeMenu = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.UI.WeaponModding.DropDownMenu])
        $bind = $dropdown.GetMethod('Bind', $flags)
        $bind.Invoke($null, @( $nativeMenu ))
        $bind.Invoke($null, @( $nativeMenu ))
        $listeners = [EFT.UI.WeaponModding.DropDownMenu].GetField('_onMenuOpen', [Reflection.BindingFlags]'NonPublic, Instance').GetValue($nativeMenu)
        if ($listeners.GetInvocationList().Length -ne 1) {
            throw 'Reopening an editor registered a duplicate attachment menu handler.'
        }
        Add-Type @'
public static class CatalogueHttpFixture
{
    public static readonly System.Collections.Generic.List<object[]> Requests = new();
    public static string Reply;
    public static bool Respond(object[] __args, ref System.Threading.Tasks.Task<string> __result)
    {
        Requests.Add(__args);
        __result = System.Threading.Tasks.Task.FromResult(Reply);
        return false;
    }
}
'@
        $requests = [CatalogueHttpFixture]::Requests
        $requests.Clear()
        $respond = [HarmonyLib.HarmonyMethod]::new([CatalogueHttpFixture].GetMethod('Respond'))
        foreach ($method in 'GetJsonAsync', 'PostJsonAsync') {
            $null = $harmony.Patch([SPT.Common.Http.RequestHandler].GetMethod($method), $respond)
        }
        $app = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.TarkovApplication])
        $backend = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.EftClientBackend])
        $backend._session = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.EftClientBackendSession])
        [EFT.ClientApplication[EFT.IEftSession]].GetField('ClientBackEnd', [Reflection.BindingFlags]'NonPublic, Instance').SetValue($app, $backend)
        [Comfort.Common.Singleton[EFT.ClientApplication[EFT.IEftSession]]]::Instance = $app
        $menu = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.MainMenuShowOperation])
        $menuController = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.InventoryLogic.OfflineInventoryController])
        $weapon = '000000000000000000000055'
        $optic = $pickerItem.StringTemplateId
        $pmc = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.Profile])
        $scav = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.Profile])
        $pmc.Id = '000000000000000000000021'
        $scav.Id = '000000000000000000000022'
        [EFT.Profile].GetField('PetId').SetValue($pmc, [EFT.MongoID]$scav.Id)
        foreach ($character in $pmc, $scav) {
            [EFT.Profile].GetField('Encyclopedia').SetValue($character, [Collections.Generic.Dictionary[EFT.MongoID,bool]]::new())
        }
        $pmc.Encyclopedia.Add([EFT.MongoID]$weapon, $true)
        $instanceFields = [Reflection.BindingFlags]'Public, NonPublic, Instance'
        [EFT.ClientBackendSession].GetField('_profile', $instanceFields).SetValue($backend._session, $pmc)
        [EFT.ClientBackendSession].GetField('_allProfiles', $instanceFields).SetValue($backend._session, [EFT.Profile[]]@($pmc, $scav))
        $recipe = @(@{ templateId = $weapon; parentIndex = -1 }, @{ templateId = $optic; parentIndex = 0; slotId = 'mod_scope' })
        $noRecipe = [EFT.InventoryLogic.Item]::new('000000000000000000000058',
            (New-SaleTemplate '000000000000000000000057' (New-SaleTemplate '5422acb9af1c889c16000029' $null)))
        $needsUnlock = $gear.GetMethod('NeedsUnlock', $flags)
        $full = @{ revision = 2; templates = @($weapon, $optic); examined = @($weapon, $optic, $noRecipe.StringTemplateId); weaponBuilds = @{ $weapon = $recipe }; receipt = @{ sequence = 0 } }
        foreach ($data in $full, @{ revision = 2; receipt = @{ sequence = 1 } }) {
            [CatalogueHttpFixture]::Reply = @{ data = $data } | ConvertTo-Json -Depth 8 -Compress
            $menu.InventoryController = $menuController
            $null = $gear.GetProperty('CurrentRead', $flags).GetValue($null).GetAwaiter().GetResult()
            $parts = $gear.GetProperty('WeaponBuilds', $flags).GetValue($null)[$weapon]
            if (!$needsUnlock.Invoke($null, @($noRecipe))) { throw 'An eligible receiver absent from the spawnable catalogue must show +, even if examined.' }
            if (![object]::ReferenceEquals($gear.GetProperty('Inventory', $flags).GetValue($null), $menuController) -or
                !$unlocks.SetEquals([string[]]@($weapon, $optic)) -or $parts.Count -ne 2 -or $parts[1].TemplateId -ne $optic) {
                throw 'Both menu reads must leave the current inventory with its earned templates and weapon recipe.'
            }
        }
        if (!$pmc.Examined($pickerItem) -or !$scav.Examined($pickerItem) -or !$pmc.Encyclopedia[[EFT.MongoID]$weapon]) {
            throw 'Catalogue refresh must examine unlocked templates on both profiles and preserve read entries.'
        }
        if ($requests.Count -ne 2 -or $requests[0].Length -ne 1 -or $requests[0][0] -ne '/catalogue/catalogue' -or
            $requests[1][0] -ne $requests[0][0] -or ($requests[1][1] | ConvertFrom-Json).knownRevision -ne 2) {
            throw 'Expected a bodyless catalogue read followed by a read with the cached revision.'
        }
        Add-Type -ReferencedAssemblies ([Comfort.Common.IResult].Assembly.Location), System.Threading -TypeDefinition @'
public static class PurchaseFixture
{
    public static System.Threading.Tasks.Task<Comfort.Common.IResult> Reply;
    public static int FlushCalls;
    public static int FleaDialogs, FleaPayments;
    public static string LastWarning;
    public static object HintedButton;
    public static string HoverText;
    public static bool DrawTooltip(string text)
    {
        HoverText = text;
        return false;
    }
    public static bool SkipDrawing() => false;
    public static bool DrawBlockedHint(object __0)
    {
        HintedButton = __0;
        return false;
    }
    public static bool SetButtonInteractable(bool value, ref bool ____unavailable)
    {
        HintedButton = null;
        ____unavailable = !value;
        return false;
    }
    public static bool OpenFlea(bool __runOriginal)
    {
        if (__runOriginal) FleaDialogs++;
        return false;
    }
    public static bool PayFlea(bool __runOriginal, ref System.Threading.Tasks.Task __result)
    {
        if (__runOriginal) FleaPayments++;
        __result = System.Threading.Tasks.Task.CompletedTask;
        return false;
    }
    public static bool Warn(string message)
    {
        LastWarning = message;
        return false;
    }
    public static bool Respond(bool __runOriginal, ref System.Threading.Tasks.Task<Comfort.Common.IResult> __result)
    {
        if (__runOriginal) __result = Reply;
        return false;
    }
    public static bool Exchange(bool __runOriginal, ref System.Threading.Tasks.Task<bool> __result)
    {
        if (__runOriginal) __result = System.Threading.Tasks.Task.FromResult(true);
        return false;
    }
    public static bool Flush(ref System.Threading.Tasks.Task<Comfort.Common.IResult> __result)
    {
        FlushCalls++;
        __result = Reply;
        return false;
    }
}

public sealed class TransferFrame : System.Threading.SynchronizationContext
{
    private System.Action posted;
    public override void Post(System.Threading.SendOrPostCallback work, object state) => posted += () => work(state);
    public void Advance()
    {
        var work = posted;
        posted = null;
        work?.Invoke();
    }
}
'@
        $stub = [HarmonyLib.HarmonyMethod]::new([PurchaseFixture].GetMethod('Respond'))
        $stub.priority = [HarmonyLib.Priority]::Last
        $null = $harmony.Patch([EFT.Trading.Assortment].GetMethod('Purchase'), $stub)
        $shopAssort = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.Trading.Assortment])
        $magazine = New-SaleTemplate '564ca99c4bdc2d16268b4589' (New-SaleTemplate '5448bc234bdc2d3c308b4569' $null)
        $purchase = [EFT.InventoryLogic.Item]::new('000000000000000000000056', $magazine)
        $shopAssort._selectedItem = $purchase
        $denied = [Comfort.Common.FailedResult]::new('Sold out', 0)
        [PurchaseFixture]::Reply = [Threading.Tasks.Task]::FromResult[Comfort.Common.IResult]($denied)
        if (![object]::ReferenceEquals($shopAssort.Purchase().GetAwaiter().GetResult(), $denied) -or $requests.Count -ne 2) {
            throw 'A rejected purchase changed its result or refreshed the catalogue.'
        }
        $full.revision = 3
        $full.templates += $purchase.StringTemplateId
        [CatalogueHttpFixture]::Reply = @{ data = $full } | ConvertTo-Json -Depth 8 -Compress
        $earlierRead = [Threading.Tasks.TaskCompletionSource[bool]]::new()
        $gear.GetField('_loading', $flags).SetValue($null, $earlierRead.Task)
        $payment = [Threading.Tasks.TaskCompletionSource[Comfort.Common.IResult]]::new()
        [PurchaseFixture]::Reply = $payment.Task
        $deal = $shopAssort.Purchase()
        $shopAssort._selectedItem = $null
        if ($deal.IsCompleted -or $requests.Count -ne 2) { throw 'An unconfirmed purchase refreshed the catalogue.' }
        # SendCallback applies the stash additions before it completes the purchase task.
        $menuController.SafeAddItemEventInvoke([EFT.InventoryLogic.AddItemEventArgs]::new($purchase, $null, 'Succeed', $menuController))
        $payment.SetResult([Comfort.Common.SuccessfulResult]::New)
        if (!$deal.GetAwaiter().GetResult().Succeed) { throw 'A successful purchase lost its result.' }
        $afterBuy = $gear.GetProperty('CurrentRead', $flags).GetValue($null)
        if ($afterBuy.IsCompleted -or $requests.Count -ne 2 -or $unlocks.Contains($purchase.StringTemplateId)) {
            throw 'A purchase used the catalogue from before delivery.'
        }
        $earlierRead.SetResult($true)
        $null = $afterBuy.GetAwaiter().GetResult()
        if ($needsUnlock.Invoke($null, @($purchase))) { throw 'The newly spawnable purchase still showed +.' }
        if ($requests.Count -ne 3 -or ($requests[2][1] | ConvertFrom-Json).knownRevision -ne 2 -or !$unlocks.Contains($purchase.StringTemplateId)) {
            throw 'The first purchase did not refresh the catalogue after the earlier read.'
        }
        Write-Output 'PASS  A gear purchase refreshes the catalogue after an earlier read finishes.'

        $flush = [EFT.ClientBackendSession].GetMethod('FlushOperationQueue')
        $flushStub = [HarmonyLib.HarmonyMethod]::new([PurchaseFixture].GetMethod('Flush'))
        $null = $harmony.Patch($flush, $flushStub)
        $mail = [EFT.UI.TransferItemsScreen+TransferItemsScreenController]::new($null, $null, $menuController, $null, $backend._session)
        $frame = [TransferFrame]::new()
        $beforeFrame = [Threading.SynchronizationContext]::Current
        $screens = [EFT.UI.Screens.EftScreenManager]::Instance
        $originalScreen = $screens._currentScreenController
        try {
            $live = [EFT.UI.WeaponModding.WeaponModdingScreen+WeaponModdingScreenController]::new($null, $menuController, $null)
            $edit = [EFT.UI.EditBuildScreen+EditBuildScreenController]::new($null, $menuController, $backend._session)
            $null = $harmony.Patch($gear.GetMethod('Warn', $flags), [HarmonyLib.HarmonyMethod]::new([PurchaseFixture].GetMethod('Warn')))
            $chooPath = Join-Path $installDir 'BepInEx/plugins/ChooChoo-TraderModding.dll'
            if (Test-Path -LiteralPath $chooPath) {
                $choo = [Reflection.Assembly]::LoadFrom($chooPath)
                $utils = $choo.GetType('TraderModding.TraderModdingUtils', $true)
                $compat = $client.GetType("$namespace.TraderModding", $true)
                $compat.GetMethod('Install', $flags).Invoke($null, @($choo))
                $tag = $utils.GetMethod('AddItemPriceTag')
                $classify = $utils.GetMethod('GetColorForItem')
                $quickBuy = $choo.GetType('TraderModding.TraderModdingScript').GetMethod('TryToBuyItems')
                foreach ($target in $tag, $classify, $quickBuy) {
                    if ([HarmonyLib.Harmony]::GetPatchInfo($target).Owners -notcontains 'net.liquidwarp.catalogue.tradermodding') {
                        throw "Missing Trader Modding integration on $target."
                    }
                }
                $choo.GetType('TraderModding.Config.TraderModdingConfig').GetMethod('InitConfig').Invoke($null, (, $config))
                # Choo² should still mark an attached part for detaching when Catalogue clears its purchase flag.
                $chooGlobals = $choo.GetType('TraderModding.Globals')
                $lockedPart = [EFT.InventoryLogic.Item]::new('000000000000000000000091', (New-SaleTemplate '000000000000000000000090' $null))
                $chooGlobals.GetField('itemsInUseTemplates').SetValue($null, [EFT.MongoID[]]@($purchase.TemplateId, $lockedPart.TemplateId))
                $edit.Closed = $false
                foreach ($editor in $edit, $live) {
                    $screens._currentScreenController = $editor
                    foreach ($part in $purchase, $lockedPart) {
                        $freeInBuild = $editor -eq $edit -and $part -eq $purchase
                        $argsForColor = [object[]]@($part, [UnityEngine.Color]::black, $false, $false)
                        $null = $classify.Invoke($null, $argsForColor)
                        $showPrice = $compat.GetMethod('ShowPrice', $flags).Invoke($null, @($part))
                        if ($argsForColor[2] -eq $freeInBuild -or !$argsForColor[3] -or $showPrice -eq $freeInBuild) {
                            throw "Expected free=$freeInBuild for $part in $editor. Price=$showPrice, buy=$($argsForColor[2]), detach=$($argsForColor[3]), closed=$($editor.Closed)."
                        }
                    }
                }
                $screens._currentScreenController = $edit
                # Both row kinds can pass a null view only when the real price renderer is skipped.
                foreach ($inDropdown in $true, $false) { $tag.Invoke($null, @($null, $purchase, $inDropdown)) }
                $shopping = $chooGlobals.GetField('itemsToBuy').GetValue($null)
                $shopping.Add($lockedPart.TemplateId)
                $allowBuy = $compat.GetMethod('AllowQuickBuy', $flags)
                if (!$allowBuy.Invoke($null, $null)) { throw 'Quick Buy refused a current paid quote.' }
                $shopping.Add($purchase.TemplateId)
                if ($allowBuy.Invoke($null, $null)) { throw 'Quick Buy accepted a stale mixed quote.' }
                $shopping.Clear()
                $readField = $gear.GetField('_loading', $flags)
                $previousRead = $readField.GetValue($null)
                try {
                    $readField.SetValue($null, [Threading.Tasks.TaskCompletionSource[bool]]::new().Task)
                    if ($allowBuy.Invoke($null, $null)) { throw 'Quick Buy ran while the current catalogue was loading.' }
                } finally {
                    $readField.SetValue($null, $previousRead)
                }
                $edit.Closed = $true
                $screens._currentScreenController = $originalScreen
                Write-Output 'PASS  Trader Modding hooks suppress both earned price tags and the purchase flag, preserving locked quotes and detach decisions.'
            }
            foreach ($editor in $live, $edit) {
                $viewType = if ($editor -eq $live) { [EFT.UI.WeaponModding.WeaponModdingScreen] } else { [EFT.UI.EditBuildScreen] }
                $view = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($viewType)
                $view._menu = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.UI.WeaponModding.DropDownMenu])
                $screens._screens[$editor.ScreenType] = $view
                try {
                    $beforeEditor = $requests.Count
                    $olderRead = [Threading.Tasks.TaskCompletionSource[bool]]::new()
                    $gear.GetField('_loading', $flags).SetValue($null, $olderRead.Task)
                    $screens.CurrentBaseScreenController = $editor # Forward event precedes InitScreen.
                    $menuOpen = [EFT.UI.WeaponModding.DropDownMenu].GetField('_onMenuOpen', $instanceFields)
                    if (!$menuOpen.GetValue($view._menu) -or $null -ne $editor.Screen -or $requests.Count -ne $beforeEditor) {
                        throw "Forward navigation failed to bind the registered $viewType during an older read."
                    }
                    $full.revision++
                    [CatalogueHttpFixture]::Reply = @{ data = $full } | ConvertTo-Json -Depth 8 -Compress
                    $olderRead.SetResult($true)
                    $null = $gear.GetProperty('CurrentRead', $flags).GetValue($null).GetAwaiter().GetResult()
                    if ($revision.GetValue($null) -ne $full.revision -or
                        [EFT.UI.WeaponModding.DropDownMenu].GetProperty('Open').GetValue($view._menu)) {
                        throw "The $viewType entry did not apply the latest catalogue without opening a dropdown."
                    }
                    $screens._currentScreenController = $null
                    $editor.Screen = $view # Back assigns the view before announcing the controller.
                    $screens.CurrentBaseScreenController = $editor
                    if ($menuOpen.GetValue($view._menu).GetInvocationList().Count -ne 1 -or $requests.Count -ne $beforeEditor + 2) {
                        throw "$viewType needs one fresh read per entry and one open handler on the reused menu."
                    }
                } finally {
                    $null = $screens._screens.Remove($editor.ScreenType)
                    $screens._currentScreenController = $originalScreen
                }
            }
            Write-Output 'PASS  Both editors bind the registered menu on forward and Back navigation and refresh after an older read.'
            $mailShow = [EFT.UI.TransferItemsScreen].GetMethod('Show', [type[]]@($mail.GetType()))
            $fleaCallback = [EFT.UI.Ragfair.RagfairScreen].GetMethod('PerformPurchaseCallback')
            foreach ($target in $mailShow, $fleaCallback) {
                if ([HarmonyLib.Harmony]::GetPatchInfo($target).Owners -contains $harmony.Id) {
                    throw "The menu inventory should cover delivery without patching $target."
                }
            }
            $external = [EFT.InventoryLogic.Item]::new('000000000000000000000074',
                (New-SaleTemplate '000000000000000000000073' $magazine.Parent))
            $beforeOpen = $requests.Count
            $full.revision++
            $full.templates += $external.StringTemplateId
            [CatalogueHttpFixture]::Reply = @{ data = $full } | ConvertTo-Json -Depth 8 -Compress
            $screens.CurrentBaseScreenController = $mail
            if ($requests.Count -ne $beforeOpen + 1 -or $needsUnlock.Invoke($null, @($external))) {
                throw 'Opening mail must pick up a server-side grant even before the player claims anything.'
            }
            $beforeClaim = $requests.Count
            $mailed = [EFT.InventoryLogic.Item]::new('000000000000000000000060',
                (New-SaleTemplate '000000000000000000000059' $magazine.Parent))
            $queue = [Threading.Tasks.TaskCompletionSource[Comfort.Common.IResult]]::new()
            [PurchaseFixture]::Reply = $queue.Task
            [Threading.SynchronizationContext]::SetSynchronizationContext($frame)
            $menuController.SafeAddItemEventInvoke([EFT.InventoryLogic.AddItemEventArgs]::new($mailed, $null, 'Failed', $menuController))
            $frame.Advance()
            if (!$gear.GetProperty('CurrentRead', $flags).GetValue($null).IsCompleted -or $requests.Count -ne $beforeClaim) {
                throw 'A failed local mail move started a catalogue refresh.'
            }
            $added = [EFT.InventoryLogic.AddItemEventArgs]::new($mailed, $null, 'Succeed', $menuController)
            $earlierRead = [Threading.Tasks.TaskCompletionSource[bool]]::new()
            $gear.GetField('_loading', $flags).SetValue($null, $earlierRead.Task)
            $screens._currentScreenController = $null
            $menuController.SafeAddItemEventInvoke($added)
            $frame.Advance()
            $screens._currentScreenController = $mail
            $menuController.SafeAddItemEventInvoke($added)
            $earlierRead.SetResult($true) # The pending delivery read must give the joined mail move a frame to enqueue.
            if ([PurchaseFixture]::FlushCalls -ne 0) { throw 'A joined mail move flushed inside the inventory event.' }
            $screens._currentScreenController = $null # Closing the mail screen must still flush those moves.
            $frame.Advance()
            $frame.Advance()
            if ([PurchaseFixture]::FlushCalls -ne 1 -or $gear.GetProperty('CurrentRead', $flags).GetValue($null).IsCompleted -or $requests.Count -ne $beforeClaim -or
                !$needsUnlock.Invoke($null, @($mailed))) { throw 'Mail read the catalogue before the queued moves reached the server.' }
            $full.revision++
            $full.templates += $mailed.StringTemplateId
            [CatalogueHttpFixture]::Reply = @{ data = $full } | ConvertTo-Json -Depth 8 -Compress
            $queue.SetResult([Comfort.Common.SuccessfulResult]::New)
            $frame.Advance()
            if ($requests.Count -ne $beforeClaim + 1 -or $needsUnlock.Invoke($null, @($mailed)) -or
                !$needsUnlock.Invoke($null, @($noRecipe))) { throw 'The mail claim did not refresh + in place from one confirmed catalogue read.' }
            $fleaItem = [EFT.InventoryLogic.Item]::new('000000000000000000000062',
                (New-SaleTemplate '000000000000000000000061' $magazine.Parent))
            $otherOfferItem = [EFT.InventoryLogic.Item]::new('000000000000000000000063', $fleaItem.Template)
            # Drive the flea screen's real dialog and confirmation hooks, stopping just before native UI and payment.
            $flea = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.UI.Ragfair.RagfairScreen])
            foreach ($methods in @(@('OfferPurchaseHandler', 'OpenFlea'), @('PerformPurchase', 'PayFlea'))) {
                $end = [HarmonyLib.HarmonyMethod]::new([PurchaseFixture].GetMethod($methods[1]))
                $end.priority = [HarmonyLib.Priority]::Last
                $null = $harmony.Patch($flea.GetType().GetMethod($methods[0]), $end)
            }
            function New-FleaOffer($item, $memberType) {
                $offer = [EFT.UI.Ragfair.Offer]::new()
                $offer.Item = $item
                $offer.User = [EFT.UI.Ragfair.Offer+Merchant]::new()
                $offer.User.MemberType = $memberType
                return $offer
            }
            $simulated = New-FleaOffer $fleaItem 'Default'
            $traderOffer = New-FleaOffer $otherOfferItem 'Trader'
            # Reuse one EFT button as a pooled row. Only the Unity drawing and animation need a scene.
            $buttonType = [EFT.UI.DefaultUIButton]
            $button = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($buttonType)
            foreach ($method in 'UpdateText', 'UpdateFontSize') {
                $null = $harmony.Patch($buttonType.GetMethod($method), [HarmonyLib.HarmonyMethod]::new([PurchaseFixture].GetMethod('SkipDrawing')))
            }
            $null = $harmony.Patch($buttonType.GetProperty('Interactable').SetMethod,
                [HarmonyLib.HarmonyMethod]::new([PurchaseFixture].GetMethod('SetButtonInteractable')))
            $drawHint = $client.GetType("$namespace.TraderPurchases").GetMethod('SetBlockedHint', $flags)
            $stubHint = [HarmonyLib.HarmonyMethod]::new([PurchaseFixture].GetMethod('DrawBlockedHint'))
            $null = $harmony.Patch($drawHint, $stubHint)
            $buttonType.GetMethod('SetHeaderText', [type[]]@([string], [int])).Invoke($button, @('PURCHASE', 16))
            $paintButton = $client.GetType("$namespace.FleaPurchases+Button", $true).GetMethod('UpdateButton', $flags)
            function Assert-FleaButton($offer, [bool]$allowed) {
                $paintButton.Invoke($null, @($button, $offer.Item))
                $expected = if ($allowed) { 'PURCHASE' } else { 'NLCKD' }
                if ($buttonType.GetProperty('Interactable').GetValue($button) -ne $allowed -or
                    [object]::ReferenceEquals($button, [PurchaseFixture]::HintedButton) -eq $allowed -or
                    $buttonType.GetProperty('HeaderText').GetValue($button) -cne $expected -or
                    $buttonType.GetField('_rawText').GetValue($button) -eq $allowed) {
                    throw "Flea row expected '$expected', interactable=$allowed at line $($MyInvocation.ScriptLineNumber)."
                }
            }
            $fleaPatches = $client.GetType("$namespace.FleaPurchases", $true)
            $cashWindow = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.UI.Ragfair.HandoverRagfairMoneyWindow])
            $fleaExchange = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([AutoExchange])
            $fleaPatches.GetField('_moneyWindow', $flags).SetValue($null, $cashWindow)
            $fleaPatches.GetField('_exchange', $flags).SetValue($null, $fleaExchange)
            $convert = [HarmonyLib.HarmonyMethod]::new([PurchaseFixture].GetMethod('Exchange'))
            $convert.priority = [HarmonyLib.Priority]::Last
            $null = $harmony.Patch([AutoExchange].GetMethod('ExchangeCurrency'), $convert)
            function Assert-FleaBuy($listings, [bool]$allowed) {
                $goods = [Collections.Generic.Dictionary[EFT.IExchangeable,int]]::new()
                $cart = [EFT.CommoditiesToPurchase]::new()
                foreach ($listing in $listings) {
                    $goods.Add($listing, 1)
                    $cart.Add([EFT.CommodityToPurchase]::new($listing, 1, $null))
                }
                [PurchaseFixture]::LastWarning = $null
                $dialogs = [PurchaseFixture]::FleaDialogs
                $payments = [PurchaseFixture]::FleaPayments
                $flea.OfferPurchaseHandler($true, $goods)
                $cashWindow.Goods = $goods
                $exchanged = $fleaExchange.ExchangeCurrency([EFT.InventoryLogic.ECurrencyType]::USD, 1).GetAwaiter().GetResult()
                $null = $flea.PerformPurchase($cart).GetAwaiter().GetResult()
                if ($exchanged -ne $allowed -or [PurchaseFixture]::FleaDialogs -ne $dialogs + [int]$allowed -or
                    [PurchaseFixture]::FleaPayments -ne $payments + [int]$allowed -or
                    (!$allowed -and ![PurchaseFixture]::LastWarning)) {
                    throw "Flea dialog and final payment expected allowed=$allowed at line $($MyInvocation.ScriptLineNumber)."
                }
            }
            $beforeFlea = $requests.Count
            if (!$needsUnlock.Invoke($null, @($otherOfferItem))) { throw 'The other flea offer should start marked +.' }
            Assert-FleaBuy $simulated $true
            Assert-FleaButton $simulated $true
            $full.revision++
            $full.templates += $fleaItem.StringTemplateId
            [CatalogueHttpFixture]::Reply = @{ data = $full } | ConvertTo-Json -Depth 8 -Compress
            $delivered = [EFT.InventoryLogic.AddItemEventArgs]::new($fleaItem, $null, 'Succeed', $menuController)
            $menuController.SafeAddItemEventInvoke($delivered)
            $menuController.SafeAddItemEventInvoke($delivered)
            Assert-FleaBuy $traderOffer $false # Repeat while the delivery read is pending.
            $frame.Advance()
            if ([PurchaseFixture]::FlushCalls -ne 1 -or $requests.Count -ne $beforeFlea + 1 -or $needsUnlock.Invoke($null, @($otherOfferItem)) -or
                !$needsUnlock.Invoke($null, @($noRecipe))) { throw 'Flea delivery must clear + after one read without flushing the queue.' }
            Assert-FleaBuy $simulated $false
            Assert-FleaButton $simulated $false
            Assert-FleaButton $traderOffer $false
            Assert-FleaBuy $traderOffer $false
            $available = New-FleaOffer $noRecipe 'Default'
            Assert-FleaButton $available $true
            Assert-FleaBuy $available $true
            Assert-FleaBuy @($available, $simulated) $false
            $rig = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.InventoryLogic.CompoundItem])
            [EFT.InventoryLogic.Item].GetField('<Template>k__BackingField').SetValue($rig, $fleaItem.Template)
            $slot = [EFT.InventoryLogic.Slot]::new('mod_equipment', [EFT.InventoryLogic.ItemFilter[]]@(), $false, 0)
            $rig.Slots = [EFT.InventoryLogic.Slot[]]@($slot)
            $rigOffer = New-FleaOffer $rig 'Default'
            $slot.ContainedItem = $noRecipe
            Assert-FleaBuy $rigOffer $true
            Assert-FleaButton $rigOffer $true
            $slot.ContainedItem = $otherOfferItem
            Assert-FleaBuy $rigOffer $false
            Assert-FleaButton $rigOffer $false
            $buySwitch.Value = $false
            Assert-FleaBuy $traderOffer $false
            $buySwitch.Value = $true
            $fleaSwitch.BoxedValue = $false
            Assert-FleaButton $traderOffer $true
            Assert-FleaBuy @($traderOffer, $simulated) $true
            $fleaSwitch.BoxedValue = $true
            $fleaPatches.GetField('_exchange', $flags).SetValue($null, $null)
            $fleaPatches.GetField('_moneyWindow', $flags).SetValue($null, $null)
            $menuController.SafeAddItemEventInvoke($delivered)
            $frame.Advance()
            if ($requests.Count -ne $beforeFlea + 1) { throw 'Buying the same unlocked flea gear requested another catalogue read.' }

            # Rebind while the old transfer is waiting on its acknowledgement.
            $screens._currentScreenController = $mail
            $queue = [Threading.Tasks.TaskCompletionSource[Comfort.Common.IResult]]::new()
            [PurchaseFixture]::Reply = $queue.Task
            $oldEvent = [EFT.InventoryLogic.AddItemEventArgs]::new($noRecipe, $null, 'Succeed', $menuController)
            $menuController.SafeAddItemEventInvoke($oldEvent)
            $frame.Advance()
            $beforeRebind = $requests.Count
            $nextController = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.InventoryLogic.OfflineInventoryController])
            $menu.InventoryController = $nextController
            $frame.Advance()
            $queue.SetResult([Comfort.Common.SuccessfulResult]::New)
            $frame.Advance()
            $menuController.SafeAddItemEventInvoke($oldEvent)
            $frame.Advance()
            if ($requests.Count -ne $beforeRebind + 1 -or [PurchaseFixture]::FlushCalls -ne 2) {
                throw 'Only the new menu controller should read after rebinding during a mail claim.'
            }
        } finally {
            $screens._currentScreenController = $originalScreen
            [Threading.SynchronizationContext]::SetSynchronizationContext($beforeFrame)
            $harmony.Unpatch($flush, $flushStub.method)
        }
        Write-Output 'PASS  Confirmed mail moves clear + after the queue flush and controller changes discard stale events.'
        Write-Output 'PASS  Flea purchase dialogs and payment block repeat simulated and trader offers, including mixed carts, after delivery. The flea switch controls both independently.'

        $backend._session = $null
        $menu.InventoryController = $menuController
        $revision.SetValue($null, 1)
        $cache.Add($pickerItem.StringTemplateId, $pickerItem)
        # Use a detached preview and a real stash copy so EFT can simulate both a move and a swap.
        $previewOwner = [EFT.InventoryLogic.ItemController]::new($pickerItem, 'preview', 'Unlocked gear', $false, 'HideoutProduction')
        $filters = [EFT.InventoryLogic.ItemFilter[]]@()
        $bodyTemplate = [EFT.InventoryLogic.CompoundItemTemplate]::new()
        $bodyTemplate._id = [EFT.MongoID]'000000000000000000000014'
        $bodyTemplate.Width = $bodyTemplate.Height = 1
        $bodyTemplate.ConflictingItems = [string[]]@()
        $bodyTemplate.Slots = @([EFT.InventoryLogic.Slot]::new('mod_sight_rear', $filters, $false, 'Merge'),
                                [EFT.InventoryLogic.Slot]::new('mod_handguard', $filters, $false, 'Merge'))
        $body = [EFT.InventoryLogic.CompoundItem]::new('000000000000000000000015', $bodyTemplate)
        $slot, $nearbySlot = $body.Slots
        $stashTemplate = [EFT.InventoryLogic.StashTemplate]::new()
        $stashTemplate.Grids = @([EFT.InventoryLogic.Grid]::new('main', 6, 3, $false, $filters, $null))
        $stash = [EFT.InventoryLogic.Stash]::new('000000000000000000000016', $stashTemplate)
        $equipmentTemplate = [EFT.InventoryLogic.InventoryEquipmentTemplate]::new()
        $equipmentTemplate.Slots = @(foreach ($name in [Enum]::GetNames([EFT.InventoryLogic.EquipmentSlot])) {
            [EFT.InventoryLogic.Slot]::new($name, $filters, $false, 'DontMerge')
        })
        $equipment = [EFT.InventoryLogic.InventoryEquipment]::new('000000000000000000000017', $equipmentTemplate)
        $tableTemplate = [EFT.InventoryLogic.SortingTableTemplate]::new()
        $tableTemplate.Slots = @([EFT.InventoryLogic.Slot]::new('BuildSlot', $filters, $false, 'DontMerge'))
        $tableTemplate.Grids = @([EFT.InventoryLogic.Grid]::new('hideout', 0, 0, $true, $true, $filters, $null))
        $table = [EFT.InventoryLogic.SortingTable]::new('000000000000000000000021', $tableTemplate)
        $bindings = [Collections.Generic.Dictionary[EFT.InventoryLogic.EBoundItem,EFT.MongoID]]::new()
        $inventory = [EFT.InventoryLogic.Inventory]::new($equipment, $stash, $null, $null, $table, $null,
            $null, $bindings, $null, [Collections.Generic.List[EFT.MongoID]]::new(), $null, $false)
        $controller = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.InventoryLogic.BackEndInventoryController])
        [EFT.InventoryLogic.InventoryController].GetField('<Inventory>k__BackingField').SetValue($controller, $inventory)
        $controller._rootItem = $equipment
        $controller._searchController = $previewOwner.SearchController
        $controller._activeEvents = $previewOwner._activeEvents
        $controller._examined = $true
        $controller._restrictionsInLobby = [Collections.Generic.Dictionary[string,int]]::new()
        $table.CurrentAddress = $stash.CurrentAddress = $equipment.CurrentAddress = $controller.CreateItemAddress()
        foreach ($item in $body, $fittedItem) { $null = $stash.Grid.FindLocationForItem($item).Add($item, $false) }
        $live = [EFT.InventoryLogic.WeaponModdingManipulation]::new($controller, [EFT.InventoryLogic.CompoundItem[]]@($stash))
        $edit = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.InventoryLogic.EditBuildManipulation])
        $reason = $null
        $revision.SetValue($null, -1)
        # Native selection accepts the current item without needing Unity audio or a transaction.
        $slot.ContainedItem = $fittedItem
        if (!$live.Select($fittedItem, $slot, [ref]$reason)) { throw 'The owned copy was intercepted as a preview.' }
        $slot.ContainedItem = $pickerItem
        if (!$edit.Select($pickerItem, $slot, [ref]$reason)) { throw 'Edit Build tried to issue a preview.' }
        if ($live.Select($pickerItem, $slot, [ref]$reason) -or $null -eq $reason) {
            throw 'Live Modding accepted a stale catalogue click.'
        }
        $slot.ContainedItem = $null
        $revision.SetValue($null, 1)
        $blockingTemplate = [EFT.InventoryLogic.ItemTemplate]::new()
        $blockingTemplate._id = [EFT.MongoID]'000000000000000000000018'
        $blockingTemplate.Width = $blockingTemplate.Height = $blockingTemplate.StackObjectsCount = $blockingTemplate.StackMaxSize = 1
        $blockingTemplate.ConflictingItems = @($pickerItem.StringTemplateId)
        $blocker = [EFT.InventoryLogic.Item]::new('000000000000000000000019', $blockingTemplate)
        $oldSight = [EFT.InventoryLogic.Item]::new('000000000000000000000020', $blockingTemplate)
        foreach ($occupied in $false, $true) {
            if ($occupied) { $slot.Add($oldSight) }
            $previous = $slot.ContainedItem
            $nearbySlot.Add($blocker)
            $reason = $null
            if ($live.SelectCheck($fittedItem, $slot, [ref]$reason) -or
                $reason -isnot [EFT.InventoryLogic.Slot+ConflictingItemError] -or $reason.ConflictingItem -ne $blocker) {
                throw 'The stash copy must report the conflicting attachment still fitted to the build.'
            }
            foreach ($operation in 'SelectCheck', 'Select') {
                $previewError = $null
                if ($live.$operation($pickerItem, $slot, [ref]$previewError) -or $previewError.GetType() -ne $reason.GetType() -or
                    $previewError.ConflictingItem -ne $blocker -or $slot.ContainedItem -ne $previous -or $pickerItem.Owner -ne $previewOwner) {
                    throw 'A blocked preview must reject hover and click with the same conflict as the stash copy and preserve both items.'
                }
            }
            $null = $nearbySlot.RemoveItemWithoutRestrictions()
            if (!$live.SelectCheck($fittedItem, $slot, [ref]$reason) -or !$live.SelectCheck($pickerItem, $slot, [ref]$reason) -or
                !$live.Select($pickerItem, $slot, [ref]$reason) -or $null -ne $reason -or
                $slot.ContainedItem -ne $previous -or $pickerItem.Owner -ne $previewOwner) {
                throw 'Removing the blocker must enable the preview, including when the part being replaced conflicts with it.'
            }
        }
        $null = $slot.RemoveItemWithoutRestrictions()
        # Execute the transactions locally so the real selector, swap and discard run without a backend session.
        Add-Type -ReferencedAssemblies @($eftPath, [Comfort.Common.IResult].Assembly.Location,
            "$PSHOME/ref/mscorlib.dll", "$PSHOME/ref/netstandard.dll", "$PSHOME/ref/System.Collections.dll") -TypeDefinition @'
using Comfort.Common;
using Diz.LanguageExtensions;
using EFT;
using System.Threading.Tasks;
public static class ModdingTransactionFixture
{
    public static readonly System.Collections.Generic.List<string> Operations = new();
    public static int NativeSelections, Sounds;
    public static TaskCompletionSource<bool> Assembly;
    public static bool HoldAssembly(ref Task<bool> __result) { __result = Assembly.Task; return false; }
    public static void CountSelection() { NativeSelections++; }
    public static bool PlaySound() { Sounds++; return false; }
    public static bool Execute(OperationResult operationResult, ref Task<IResult> __result)
    {
        Operations.Add(operationResult.Value.GetType().Name);
        var result = ((ISyncOperation)operationResult.Value).Execute();
        if (result.Failed) throw new System.Exception(result.Error.ToString());
        __result = Task.FromResult<IResult>(SuccessfulResult.New);
        return false;
    }
}
'@
        $runTransaction = [EFT.InventoryLogic.ItemController].GetMethod('TryRunNetworkTransaction')
        $fixture = [ModdingTransactionFixture].GetMethod('Execute')
        $null = $harmony.Patch($runTransaction, [HarmonyLib.HarmonyMethod]::new($fixture))
        $assemble = [EFT.InventoryLogic.WeaponAssembler].GetMethod('Assemble')
        $holdAssembly = [ModdingTransactionFixture].GetMethod('HoldAssembly')
        $holdPrefix = [HarmonyLib.HarmonyMethod]::new($holdAssembly)
        $holdPrefix.priority = [HarmonyLib.Priority]::Last
        $null = $harmony.Patch($assemble, $holdPrefix)
        $nativeSelect = [EFT.InventoryLogic.WeaponModdingManipulation].GetMethod('Select', [Reflection.BindingFlags]'DeclaredOnly,Public,Instance')
        $null = $harmony.Patch($nativeSelect, [HarmonyLib.HarmonyMethod]::new([ModdingTransactionFixture].GetMethod('CountSelection')))
        foreach ($sound in 'PlayUseSound', 'PlayInstallationSound') {
            $null = $harmony.Patch([EFT.InventoryLogic.DropdownManipulation].GetMethod($sound),
                [HarmonyLib.HarmonyMethod]::new([ModdingTransactionFixture].GetMethod('PlaySound')))
        }
        try {
            $mountTemplate = [EFT.InventoryLogic.ModTemplate]::new()
            $mountTemplate._id = [EFT.MongoID]'000000000000000000000023'
            $mountTemplate.Width = $mountTemplate.Height = $mountTemplate.StackMaxSize = $mountTemplate.StackObjectsCount = 1
            $mountTemplate.ConflictingItems = [string[]]@()
            $mountTemplate.Slots = @([EFT.InventoryLogic.Slot]::new('mod_scope', $filters, $false, 'DontMerge'))
            $oldMount = [EFT.InventoryLogic.Mod]::new('000000000000000000000022', $mountTemplate)
            $oldMount.Slots[0].Add($oldSight)
            $slot.Add($oldMount)
            # A row may survive the operation that detached its item, or refresh midway through removing the occupant.
            $stale = [EFT.InventoryLogic.Mod]::new('000000000000000000000070', $template)
            foreach ($occupied in $true, $false) {
                if (!$occupied) { $null = $slot.RemoveItemWithoutRestrictions() }
                foreach ($action in 'SelectCheck', 'Select') {
                    if ($live.$action($stale, $slot, [ref]$reason) -or $null -eq $reason) {
                        throw 'A row for a detached item must reject hover and click.'
                    }
                }
            }
            $slot.ContainedItem = $stale
            foreach ($action in 'SelectCheck', 'Select') {
                if ($live.$action($fittedItem, $slot, [ref]$reason) -or $null -eq $reason) {
                    throw 'A slot with a detached occupant must reject replacement.'
                }
            }
            if ([ModdingTransactionFixture]::NativeSelections -or [ModdingTransactionFixture]::Sounds -or
                [ModdingTransactionFixture]::Operations.Count -or $fittedItem.CurrentAddress.Container -ne $stash.Grid) {
                throw 'A stale row reached the native move/swap, played audio or changed the inventory.'
            }
            $slot.ContainedItem = $null
            $slot.Add($oldMount)
            $nearbySlot.Add($blocker)
            if ($live.Select($fittedItem, $slot, [ref]$reason) -or $slot.ContainedItem -ne $oldMount) {
                throw 'A blocked swap displaced the original mount.'
            }
            $null = $nearbySlot.RemoveItemWithoutRestrictions()
            if (!$live.SelectCheck($fittedItem, $slot, [ref]$reason) -or [ModdingTransactionFixture]::Operations.Count -ne 0) {
                throw 'Checking a swap submitted an inventory transaction.'
            }
            if (!$live.Select($fittedItem, $slot, [ref]$reason) -or $slot.ContainedItem -ne $fittedItem -or
                $null -ne $oldMount.CurrentAddress -or $oldMount.Slots[0].ContainedItem -ne $oldSight -or
                [ModdingTransactionFixture]::NativeSelections -ne 0 -or [ModdingTransactionFixture]::Sounds -ne 1 -or
                ([ModdingTransactionFixture]::Operations -join ',') -cne 'SwapResult,DiscardResult') {
                throw 'A successful Modding swap must install the selected copy and discard the old tree.'
            }
            $discardSwitch.Value = $false
            if (!$live.Select($null, $slot, [ref]$reason) -or $null -ne $slot.ContainedItem -or
                [ModdingTransactionFixture]::NativeSelections -ne 1 -or [ModdingTransactionFixture]::Sounds -ne 2 -or
                $fittedItem.CurrentAddress.Container -ne $stash.Grid -or [ModdingTransactionFixture]::Operations[-1] -ne 'MoveResult') {
                throw 'Clearing a slot with automatic discard disabled must return the fitted item to storage.'
            }
            $discardSwitch.Value = $true
            $slot.Add($oldMount)
            $oldSight.PinLockState = 'Locked'
            $beforeClear = [ModdingTransactionFixture]::Operations.Count
            foreach ($action in 'SelectCheck', 'Select') {
                if ($live.$action($null, $slot, [ref]$reason) -or $null -eq $reason -or $slot.ContainedItem -ne $oldMount) {
                    throw 'Clearing a mount with a locked sight must fail and leave it fitted.'
                }
            }
            $oldSight.PinLockState = 'Free'
            if (!$live.SelectCheck($null, $slot, [ref]$reason) -or $slot.ContainedItem -ne $oldMount -or
                [ModdingTransactionFixture]::Operations.Count -ne $beforeClear) { throw 'Hovering NONE changed the inventory.' }
            if (!$live.Select($null, $slot, [ref]$reason) -or $null -ne $slot.ContainedItem -or
                $null -ne $oldMount.CurrentAddress -or $oldMount.Slots[0].ContainedItem -ne $oldSight -or
                [ModdingTransactionFixture]::Operations.Count -ne $beforeClear + 1 -or
                [ModdingTransactionFixture]::Operations[-1] -ne 'DiscardResult' -or
                [ModdingTransactionFixture]::Sounds -ne 3) { throw 'Selecting NONE must discard the mounted tree once.' }
            Write-Output 'PASS  Selecting NONE respects locked contents and the live Modding discard setting.'

            # The assembler temporarily detaches a wanted optic while removing its old mount.
            $weaponTemplate = [EFT.InventoryLogic.WeaponTemplate]::new()
            $weaponTemplate._id = [EFT.MongoID]'000000000000000000000024'
            $weaponTemplate.Width = $weaponTemplate.Height = $weaponTemplate.StackMaxSize = $weaponTemplate.StackObjectsCount = 1
            $weaponTemplate.ConflictingItems = [string[]]@()
            $weaponTemplate.Slots = $bodyTemplate.Slots
            $weaponTemplate.Chambers = [EFT.InventoryLogic.Slot[]]@()
            $weaponTemplate.ammoCaliber = 'Caliber12g'
            [EFT.InventoryLogic.WeaponTemplate].GetField('weapFireType').SetValue($weaponTemplate,
                [EFT.InventoryLogic.Weapon+EFireMode[]]@('single'))
            $receiver = [EFT.InventoryLogic.Weapon]::new('000000000000000000000025', $weaponTemplate)
            $plan = [EFT.InventoryLogic.Weapon]::new('000000000000000000000026', $weaponTemplate)
            $null = $stash.Grid.FindLocationForItem($receiver).Add($receiver, $false)
            $null = $oldMount.Slots[0].RemoveItemWithoutRestrictions()
            $null = $stash.Grid.Remove($fittedItem, $false)
            $oldMount.Slots[0].Add($fittedItem)
            $receiver.Slots[0].Add($oldMount)
            $plan.Slots[1].Add([EFT.InventoryLogic.Mod]::new('000000000000000000000027', $template))
            $null = $table.Grid.FindLocationForItem($oldSight).Add($oldSight, $false)
            $donorTemplate = [EFT.InventoryLogic.ModTemplate]::new()
            $donorTemplate._id = [EFT.MongoID]'000000000000000000000028'
            $donorTemplate.Width = $donorTemplate.Height = $donorTemplate.StackMaxSize = $donorTemplate.StackObjectsCount = 1
            $donorTemplate.ConflictingItems = [string[]]@()
            $donorTemplate.Slots = $mountTemplate.Slots
            $donor = [EFT.InventoryLogic.Mod]::new('000000000000000000000029', $donorTemplate)
            $unused = [EFT.InventoryLogic.Mod]::new('000000000000000000000030', $mountTemplate)
            $donor.Slots[0].Add($unused)
            $null = $stash.Grid.FindLocationForItem($donor).Add($donor, $false)
            $plan.Slots[0].Add([EFT.InventoryLogic.Mod]::new('000000000000000000000031', $donorTemplate))
            $sources = [EFT.InventoryLogic.Item[]]@($donor)
            $assemblyEditor = [EFT.UI.EditBuildScreen+EditBuildScreenController]::new($null, $controller, $null)
            $assemblyEditor.Item = $receiver
            $assemblyEditor.Closed = $false
            $screens._currentScreenController = $assemblyEditor
            function Start-FixtureAssembly($weapon) {
                [ModdingTransactionFixture]::Assembly = [Threading.Tasks.TaskCompletionSource[bool]]::new()
                [EFT.InventoryLogic.WeaponAssembler]::Assemble($weapon, $plan, $controller, $sources)
            }
            $discardSwitch.Value = $false
            $disabled = Start-FixtureAssembly $receiver
            $disabledReply = [ModdingTransactionFixture]::Assembly
            $discardSwitch.Value = $true
            $failed = Start-FixtureAssembly $receiver
            $failedReply = [ModdingTransactionFixture]::Assembly
            $protected = Start-FixtureAssembly $receiver
            $protectedReply = [ModdingTransactionFixture]::Assembly
            $success = Start-FixtureAssembly $receiver
            $successReply = [ModdingTransactionFixture]::Assembly
            if ([object]::ReferenceEquals($success, $successReply.Task)) { throw 'The enabled Edit Build patch did not wrap the assembly task.' }
            $moves = [EFT.InventoryLogic.WeaponAssembler]::AssembleAsync($receiver, $plan, $controller, $sources, $true)
            if ($moves.Failed) { throw "Could not plan assembly: $($moves.Error)" }
            foreach ($move in $moves.Value) {
                $applied = $move.Execute()
                if ($applied.Failed) { throw "Could not apply planned move: $($applied.Error)" }
            }
            if ($oldMount.CurrentAddress.Container -ne $stash.Grid -or $unused.CurrentAddress.Container -ne $stash.Grid -or
                $receiver.Slots[0].ContainedItem -ne $donor -or $receiver.Slots[1].ContainedItem -ne $fittedItem -or
                $oldSight.CurrentAddress.Container -ne $stash.Grid) {
                throw 'Assemble must reuse the optic and stow the displaced mount, donor child and unrelated sorting-table item.'
            }
            $disabledReply.SetResult($true)
            $failedReply.SetResult($false)
            if (!$disabled.GetAwaiter().GetResult() -or $failed.GetAwaiter().GetResult() -or
                $oldMount.CurrentAddress.Container -ne $stash.Grid) { throw 'Failed or disabled assembly discarded a part.' }
            $null = $stash.Grid.Remove($unused, $false)
            $oldMount.Slots[0].Add($unused)
            $protectedReply.SetResult($true)
            if (!$protected.GetAwaiter().GetResult() -or $oldMount.CurrentAddress.Container -ne $stash.Grid -or
                $oldMount.Slots[0].ContainedItem -ne $unused) { throw 'Cleanup discarded a mount containing a new attachment.' }
            $null = $oldMount.Slots[0].RemoveItemWithoutRestrictions()
            $null = $stash.Grid.FindLocationForItem($unused).Add($unused, $false)
            $successReply.SetResult($true)
            if (!$success.GetAwaiter().GetResult() -or $null -ne $oldMount.CurrentAddress -or
                $receiver.Slots[1].ContainedItem -ne $fittedItem -or $unused.CurrentAddress.Container -ne $stash.Grid -or
                $oldSight.CurrentAddress.Container -ne $stash.Grid) {
                throw 'Cleanup must discard only the original loose mount and preserve the refitted optic and other stash arrivals.'
            }
            Write-Output 'PASS  Successful Edit Build cleanup discards only the displaced mount. Disabled and failed assembly keep it.'
            $null = $stash.Grid.Remove($unused, $false)
            $null = $receiver.Slots[1].RemoveItemWithoutRestrictions()
            $null = $stash.Grid.FindLocationForItem($fittedItem).Add($fittedItem, $false)
            $null = $stash.Grid.Remove($receiver, $false)
            $null = $stash.Grid.Remove($oldSight, $false)

            $ammoTemplate = [EFT.InventoryLogic.AmmoTemplate]::new()
            [EFT.InventoryLogic.ItemTemplate].GetProperty('_id').SetValue($ammoTemplate, [EFT.MongoID]'000000000000000000000032')
            [EFT.InventoryLogic.ItemTemplate].GetField('StackObjectsCount').SetValue($ammoTemplate, 1)
            [EFT.InventoryLogic.ItemTemplate].GetField('StackMaxSize').SetValue($ammoTemplate, 50)
            [EFT.InventoryLogic.AmmoTemplate].GetField('casingSounds').SetValue($ammoTemplate, 'rifle')
            $magWeapon = [EFT.InventoryLogic.Weapon]::new('000000000000000000000033', $weaponTemplate)
            $spares = [Collections.Generic.List[EFT.InventoryLogic.Item]]::new()
            $null = $stash.Grid.FindLocationForItem($magWeapon).Add($magWeapon, $false)
            foreach ($cylinder in $false, $true) {
                $magTemplate = if ($cylinder) { [EFT.InventoryLogic.CylinderMagazineTemplate]::new() }
                    else { [EFT.InventoryLogic.MagazineTemplate]::new() }
                $magTemplate._id = [EFT.MongoID]([Guid]::NewGuid().ToString('N').Substring(8))
                $magTemplate.Width = $magTemplate.Height = $magTemplate.StackMaxSize = $magTemplate.StackObjectsCount = 1
                $magTemplate.ConflictingItems = [string[]]@()
                $magTemplate.Cartridges = @([EFT.InventoryLogic.StackSlot]::new('cartridges', 5, $filters))
                if ($cylinder) { $magTemplate.Slots = @([EFT.InventoryLogic.Slot]::new('camora_000', $filters, $false, 'Merge')) }
                foreach ($case in @(@($false, $true), @($false, $false), @($true, $true), @($true, $false))) {
                    $loaded, $discardSwitch.Value = $case
                    $id = [Guid]::NewGuid().ToString('N').Substring(8)
                    $mag = if ($cylinder) { [EFT.InventoryLogic.CylinderMagazine]::new($id, $magTemplate) }
                        else { [EFT.InventoryLogic.Magazine]::new($id, $magTemplate) }
                    if ($loaded) {
                        $round = [EFT.InventoryLogic.Ammo]::new([Guid]::NewGuid().ToString('N').Substring(8), $ammoTemplate)
                        if ($cylinder) { $mag.Camoras[0].Add($round) }
                        else { $null = $mag.Cartridges.Add($round, $false) }
                        if ($mag.Count -ne 1) { throw 'Magazine fixture must contain one round.' }
                    }
                    $magSlot = $magWeapon.Slots[0]
                    $magSlot.Add($mag)
                    $spares.Clear()
                    if ($loaded -and !$cylinder) {
                        while ($space = $stash.Grid.FindLocationForItem($oldMount)) {
                            $spare = [EFT.InventoryLogic.Mod]::new([Guid]::NewGuid().ToString('N').Substring(8), $mountTemplate)
                            if ($space.Add($spare, $false).Failed) { throw 'Could not fill the fixture stash.' }
                            $spares.Add($spare)
                        }
                        if ($live.SelectCheck($pickerItem, $magSlot, [ref]$reason)) {
                            throw 'A preview swap accepted a loaded magazine with no stash space.'
                        }
                        if ($live.Select($null, $magSlot, [ref]$reason)) { throw 'Clearing a loaded magazine needs storage.' }
                        if ($magSlot.ContainedItem -ne $mag -or $mag.Count -ne 1) { throw 'A failed placement disturbed the loaded magazine.' }
                    }
                    if (!$live.Select($fittedItem, $magSlot, [ref]$reason) -or $magSlot.ContainedItem -ne $fittedItem) {
                        throw "Magazine swap failed: $reason"
                    }
                    foreach ($spare in $spares) { $null = $stash.Grid.Remove($spare, $false) }
                    $null = $magSlot.RemoveItemWithoutRestrictions()
                    $null = $stash.Grid.FindLocationForItem($fittedItem).Add($fittedItem, $false)
                    if ($loaded) {
                        if ($mag.CurrentAddress.Container -ne $stash.Grid -or $mag.Count -ne 1 -or $round.Parent.Container.ParentItem -ne $mag) {
                            throw "Live Modding lost a loaded magazine or its round (cylinder=$cylinder)."
                        }
                        $null = $stash.Grid.Remove($mag, $false)
                    } elseif ($discardSwitch.Value) {
                        if ($null -ne $mag.CurrentAddress) { throw 'An empty displaced magazine survived automatic discard.' }
                    } else {
                        if ($mag.CurrentAddress.Container -ne $stash.Grid) { throw 'Disabling automatic discard lost an empty magazine.' }
                        $null = $stash.Grid.Remove($mag, $false)
                    }
                    $magSlot.Add($mag)
                    if (!$live.Select($null, $magSlot, [ref]$reason) -or $null -ne $magSlot.ContainedItem) {
                        throw "Could not clear the magazine slot: $reason"
                    }
                    if ($loaded -or !$discardSwitch.Value) {
                        if ($mag.CurrentAddress.Container -ne $stash.Grid -or
                            ($loaded -and ($mag.Count -ne 1 -or $round.Parent.Container.ParentItem -ne $mag))) {
                            throw 'Clearing the slot must stow the magazine with its rounds.'
                        }
                        $null = $stash.Grid.Remove($mag, $false)
                    } elseif ($null -ne $mag.CurrentAddress) { throw 'Clearing the slot must discard the empty magazine.' }

                    $assemblyEditor.Item = $magWeapon
                    $magSlot.Add($mag)
                    $complete = Start-FixtureAssembly $magWeapon
                    $null = $magSlot.RemoveItemWithoutRestrictions()
                    $null = $stash.Grid.FindLocationForItem($mag).Add($mag, $false)
                    if ($loaded -and $cylinder) { $null = $mag.Camoras[0].RemoveItemWithoutRestrictions() }
                    if (!$loaded -and $cylinder) { $mag.PinLockState = 'Locked' }
                    [ModdingTransactionFixture]::Assembly.SetResult($true)
                    if (!$complete.GetAwaiter().GetResult()) { throw 'Cleanup changed the assembly result.' }
                    if ($loaded -or $mag.PinLockState -eq 'Locked' -or !$discardSwitch.Value) {
                        if ($mag.CurrentAddress.Container -ne $stash.Grid) { throw 'Assembly cleanup lost a protected magazine.' }
                        $null = $stash.Grid.Remove($mag, $false)
                    } elseif ($null -ne $mag.CurrentAddress) { throw 'Assembly cleanup kept an empty displaced magazine.' }
                }
            }
            $null = $stash.Grid.Remove($magWeapon, $false)
            $discardSwitch.Value = $true
            Write-Output 'PASS  Live Modding keeps loaded magazines and cylinders together and applies the discard setting to empty ones.'
        } finally {
            $screens._currentScreenController = $originalScreen
            $harmony.Unpatch($assemble, $holdAssembly)
            $harmony.Unpatch($runTransaction, $fixture)
        }
        $id = $pickerItem.StringTemplateId
        $null = $unlocks.Add($id)
        $filter = [EFT.InventoryLogic.ItemFilter]::new()
        $filter.Filter = [EFT.MongoID[]]@($template._id)
        $pickerSlot = [EFT.InventoryLogic.Slot]::new('mod_scope', [EFT.InventoryLogic.ItemFilter[]]@($filter), $false, 'Merge')
        $missingMods = $previewRows.GetMethod('MissingMods', $flags)
        foreach ($editBuild in $false, $true) {
            foreach ($hasOwned in $false, $true) {
                $collections = [EFT.InventoryLogic.CompoundItem[]]@()
                if ($hasOwned) { $collections = [EFT.InventoryLogic.CompoundItem[]]@($stash) }
                $selector = if ($editBuild) { [EFT.InventoryLogic.EditBuildManipulation]::new($controller, $collections, $null, $null, $false) }
                    else { [EFT.InventoryLogic.WeaponModdingManipulation]::new($controller, $collections) }
                $offered = [EFT.InventoryLogic.Item[]]@($selector.GetItemCollections($pickerSlot))
                $rows = @($offered) + @($missingMods.Invoke($null, [object[]]@($offered, $pickerSlot, $stash, $editBuild)))
                $expected = if ($hasOwned) { $fittedItem } else { $pickerItem }
                if ($rows.Count -ne 1 -or $rows[0] -ne $expected) {
                    throw "Wrong picker row (Edit Build=$editBuild, owned=$hasOwned)."
                }
            }
        }
        # Exercise both picker modes with the same owned rows, including a matching copy outside the stash.
        $emptyMount = [EFT.InventoryLogic.Mod]::new('000000000000000000000071', $mountTemplate)
        $mountId = $emptyMount.StringTemplateId
        $cache.Add($mountId, $emptyMount)
        $null = $unlocks.Add($mountId)
        $filter.Filter = [EFT.MongoID[]]@($mountTemplate._id)
        $otherMount = [EFT.InventoryLogic.Mod]::new('000000000000000000000072', $mountTemplate)
        $bareMount = [EFT.InventoryLogic.Mod]::new('000000000000000000000073', $mountTemplate)
        $otherMount.Slots[0].Add($oldSight)
        $equipmentRows = $previewRows.GetMethod('Equipment', $flags)
        foreach ($equipped in $bareMount, $otherMount) {
            $pickerSlot.Add($equipped)
            $noOffers = [EFT.InventoryLogic.Item[]]@()
            foreach ($equipmentPicker in $false, $true) {
                $rows = @(if ($equipmentPicker) { $equipmentRows.Invoke($null, [object[]]@($noOffers, $pickerSlot)) }
                    else { $missingMods.Invoke($null, [object[]]@($noOffers, $pickerSlot, $stash, $false)) })
                if ($equipped -eq $bareMount -and $rows.Count) { throw 'The fitted bare mount already covers the catalogue build.' }
                if ($equipped -eq $otherMount -and ($rows.Count -ne 1 -or $rows[0] -ne $emptyMount)) {
                    throw "The fitted optic hid the bare catalogue mount (equipment picker=$equipmentPicker)."
                }
            }
            $null = $pickerSlot.RemoveItemWithoutRestrictions()
        }
        $null = $stash.Grid.FindLocationForItem($otherMount).Add($otherMount, $false)
        $null = $table.Grid.FindLocationForItem($bareMount).Add($bareMount, $false)
        $available = [EFT.InventoryLogic.Item[]]@($otherMount, $bareMount)
        foreach ($inStash in $false, $true) {
            if ($inStash) {
                $null = $table.Grid.Remove($bareMount, $false)
                $null = $stash.Grid.FindLocationForItem($bareMount).Add($bareMount, $false)
            }
            foreach ($equipmentPicker in $false, $true) {
                $rows = if ($equipmentPicker) { $equipmentRows.Invoke($null, [object[]]@($available, $pickerSlot)) }
                    else { @($available) + @($missingMods.Invoke($null, [object[]]@($available, $pickerSlot, $stash, $false))) }
                $expectPreview = $equipmentPicker -or !$inStash
                if ($rows[0] -ne $otherMount -or $rows[1] -ne $bareMount -or
                    (!$expectPreview -and $rows.Count -ne 2) -or
                    ($expectPreview -and ($rows.Count -ne 3 -or $rows[2] -ne $emptyMount))) {
                    throw "Unexpected owned or catalogue rows (equipment=$equipmentPicker, matching copy in stash=$inStash)."
                }
            }
        }
        $null = $cache.Remove($mountId)
        $null = $unlocks.Remove($mountId)
    } finally {
        $harmony.UnpatchSelf()
        [Comfort.Common.Singleton[EFT.ClientApplication[EFT.IEftSession]]]::Instance = $null
        $gear.GetProperty('Inventory', $flags).SetValue($null, $null)
        $null = $cache.Remove($pickerItem.StringTemplateId)
        $null = $unlocks.Remove($pickerItem.StringTemplateId)
        $revision.SetValue($null, $originalRevision)
    }
    Write-Output 'PASS  The first menu entry loads the catalogue. Reentry sends its revision and preserves its templates and weapon recipe.'
    Write-Output 'PASS  Only the exact preview click in live Modding requires a ready catalogue.'
    Write-Output 'PASS  A conflicting attachment blocks preview hover and click with the stash error, and removing it permits a move or swap.'
    Write-Output 'PASS  The equipment picker hides a duplicate of the equipped mount and offers the bare mount when an optic is fitted.'
    Write-Output 'PASS  A matching stash build leaves the equipment preview available and covers the live Modding preview. Edit Build adds only missing templates.'

    # Exercise the actual trader hooks with managed EFT objects, without constructing Unity views.
    $privateInstance = [Reflection.BindingFlags]'Instance, NonPublic'
    $shopType = $client.GetType("$namespace.TraderPurchases", $true)
    $activeShop = $shopType.GetField('_current', $flags)
    $shop = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($shopType)
    $stockView = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.UI.DragAndDrop.TradingItemView])
    $screen = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.UI.TraderDealScreen])
    $stockGrid = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.UI.DragAndDrop.TradingGridView])
    $screen._traderGridView = $stockGrid
    $container = [EFT.UI.DragAndDrop.ItemView].GetField('Container')
    $container.SetValue($stockView, $stockGrid)
    $viewItem = [EFT.UI.DragAndDrop.ItemView].GetField('_item', $privateInstance)
    $trader = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.Trading.Trader])
    $assort = $trader._currentAssortment = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.Trading.Assortment])
    $read = [Threading.Tasks.TaskCompletionSource[bool]]::new()
    $shopType.GetField('_screen', $privateInstance).SetValue($shop, $screen)
    $screenTrader = [EFT.UI.TraderDealScreen].GetField('_trader', $privateInstance)
    $screenTrader.SetValue($screen, $trader)
    $shopType.GetField('_catalogueRead', $privateInstance).SetValue($shop, $read.Task)
    $marked = $shopType.GetMethod('Marked', $flags)
    $validate = $client.GetType("$namespace.TraderPurchases+Validate").GetMethod('Prefix', $flags)
    $canDeal = { $validate.Invoke($null, [object[]]@($screen, $false, $null, $false)) }
    $exchange = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([AutoExchange])
    [EFT.UI.TraderDealScreen].GetField('_autoExchange', $privateInstance).SetValue($screen, $exchange)
    function Assert-DealGuards($assortment, $converter, [bool]$allowed) {
        $converted = $converter.ExchangeCurrency([EFT.InventoryLogic.ECurrencyType]::USD, 1).GetAwaiter().GetResult()
        $result = $assortment.Purchase().GetAwaiter().GetResult()
        if ($converted -ne $allowed -or [object]::ReferenceEquals($result, $denied) -ne $allowed) {
            throw "Expected both calls to pass through = $allowed at line $($MyInvocation.ScriptLineNumber). Exchange returned $converted and purchase returned '$($result.Error)'."
        }
        if (!$allowed -and $result -isnot [Comfort.Common.FailedResult]) { throw 'Blocked purchase must return a failure.' }
    }
    $medkitTemplate = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.InventoryLogic.ItemTemplate])
    $medkitTemplate._id = [EFT.MongoID]'000000000000000000000031'
    $medkit = [EFT.InventoryLogic.Item]::new('000000000000000000000032', $medkitTemplate)
    $previousShop = $activeShop.GetValue($null)
    try {
        foreach ($patch in 'Exchange', 'Purchase') {
            $null = $harmony.CreateClassProcessor($client.GetType("$namespace.TraderPurchases+$patch")).Patch()
        }
        $null = $harmony.Patch($drawHint, $stubHint)
        $dealButton = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.UI.DefaultUIButton])
        [EFT.UI.TraderDealScreen].GetField('_dealButton').SetValue($screen, $dealButton)
        $dealHint = $client.GetType("$namespace.TraderPurchases+DealTooltip").GetMethod('Postfix', $flags)
        $offerHint = $client.GetType("$namespace.TraderPurchases+OfferTooltip").GetMethod('Postfix', $flags)
        $uiContext = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.UI.ItemUiContext])
        $simpleTooltip = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.UI.SimpleTooltip])
        [EFT.UI.ItemUiContext].GetField('_simpleTooltip').SetValue($uiContext, $simpleTooltip)
        $setText = [EFT.UI.SimpleTooltip].GetMethod('SetText')
        $null = $harmony.Patch($setText, [HarmonyLib.HarmonyMethod]::new([PurchaseFixture].GetMethod('DrawTooltip')))
        # Last-priority fixtures stand in for EFT spending or buying if the mod allows the call.
        $exchangeStub = [HarmonyLib.HarmonyMethod]::new([PurchaseFixture].GetMethod('Exchange'))
        $exchangeStub.priority = [HarmonyLib.Priority]::Last
        $null = $harmony.Patch([AutoExchange].GetMethod('ExchangeCurrency'), $exchangeStub)
        $null = $harmony.Patch([EFT.Trading.Assortment].GetMethod('Purchase'), $stub)
        [PurchaseFixture]::Reply = [Threading.Tasks.Task]::FromResult[Comfort.Common.IResult]($denied)
        $activeShop.SetValue($null, $shop)
        $assort._selectedItem = $medkit
        $revision.SetValue($null, -1)
        if (& $canDeal) { throw 'Deal accepted a purchase during the first catalogue read.' }
        Assert-DealGuards $assort $exchange $false
        $revision.SetValue($null, 1)
        if (& $canDeal) { throw 'Deal accepted a second purchase while the catalogue was refreshing after a purchase.' }
        Assert-DealGuards $assort $exchange $false
        $revision.SetValue($null, -1)
        $read.SetResult($false)
        if (-not (& $canDeal)) { throw 'A failed first read disabled a fresh priced purchase.' }
        Assert-DealGuards $assort $exchange $true
        $revision.SetValue($null, 1)
        $assort._selectedItem = $pickerItem
        $viewItem.SetValue($stockView, $pickerItem)
        if ($marked.Invoke($null, @($stockView, $assort)) -or !(& $canDeal)) { throw 'An unowned offer was blocked before its first purchase.' }
        # An offer may unlock or the player may switch offers while EFT waits for currency approval.
        $null = $unlocks.Add($pickerItem.StringTemplateId)
        Assert-DealGuards $assort $exchange $false
        $assort._selectedItem = $medkit
        if (-not (& $canDeal)) { throw 'Changing from an unlocked offer to a priced offer must reenable Deal.' }
        $assort._selectedItem = $pickerItem
        Assert-DealGuards $assort $exchange $false
        $assort._schemes = [Collections.Generic.Dictionary[string,EFT.BarterScheme]]::new()
        # Two offers for the same earned template, then the reverse barter.
        foreach ($offer in @(@($pickerItem, '5449016a4bdc2d6f028b456f', $true),
                             @($fittedItem, $medkit.StringTemplateId, $true),
                             @($medkit, $pickerItem.StringTemplateId, $false))) {
            $outputItem, $paymentTemplate, $blocked = $offer
            $scheme = [EFT.BarterScheme]::new()
            $variant = [EFT.BarterVariant]::new()
            $variant.Add([EFT.BarterTemplate]@{ _tpl = $paymentTemplate; count = 1 })
            $scheme.Add($variant)
            $assort._schemes.Add($outputItem.Id, $scheme)
            $assort._selectedItem = $outputItem
            $viewItem.SetValue($stockView, $outputItem)
            Assert-DealGuards $assort $exchange (!$blocked)
            # Even an otherwise disabled Deal should show the hint only for a catalogue restriction.
            [EFT.UI.InteractableElement].GetField('_unavailable').SetValue($dealButton, $true)
            [PurchaseFixture]::HintedButton = $null
            $dealHint.Invoke($null, @($screen))
            if ([object]::ReferenceEquals($dealButton, [PurchaseFixture]::HintedButton) -ne $blocked) {
                throw "Wrong Deal tooltip for $($outputItem.Id)."
            }
            [PurchaseFixture]::HoverText = $null
            $offerHint.Invoke($null, @($stockView, $assort, $uiContext, $true, $true))
            $expectedHint = if ($blocked) { "Already unlocked`nSpawn it from equipment or modding screens" } else { '' }
            if ([string][PurchaseFixture]::HoverText -cne $expectedHint) {
                throw "Wrong trader offer tooltip for $($outputItem.Id)."
            }
            if ($marked.Invoke($null, @($stockView, $assort)) -ne $blocked -or
                ![object]::ReferenceEquals($assort.SelectedItem, $outputItem) -or (& $canDeal) -eq $blocked) {
                throw "Expected the selected offer $($outputItem.Id) to stay selected, with Deal blocked = $blocked, for payment $paymentTemplate."
            }
        }
        # A fitted part can keep the whole offer purchasable, even under an unlocked mount.
        $opticFamily = New-SaleTemplate '5448fe124bdc2da5018b4567' $null
        $offerOptic = [EFT.InventoryLogic.Item]::new('000000000000000000000081',
            (New-SaleTemplate '000000000000000000000082' $opticFamily))
        $offerMount = [EFT.InventoryLogic.Mod]::new('000000000000000000000083', $mountTemplate)
        $offerGun = [EFT.InventoryLogic.Weapon]::new('000000000000000000000084', $weaponTemplate)
        $bareGun = [EFT.InventoryLogic.Weapon]::new('000000000000000000000085', $weaponTemplate)
        $offerGun.Slots[0].ContainedItem = $offerMount
        $offerMount.Slots[0].ContainedItem = $offerOptic
        $null = $unlocks.Add($offerGun.StringTemplateId)
        $null = $unlocks.Add($offerMount.StringTemplateId)
        foreach ($opticUnlocked in $false, $true) {
            if ($opticUnlocked) { $null = $unlocks.Add($offerOptic.StringTemplateId) }
            foreach ($stock in $bareGun, $offerGun, $offerMount) {
                $blocked = $stock -eq $bareGun -or $opticUnlocked
                $assort._selectedItem = $stock
                $viewItem.SetValue($stockView, $stock)
                if ($marked.Invoke($null, @($stockView, $assort)) -ne $blocked -or (& $canDeal) -eq $blocked) {
                    throw "Trader price and Deal must follow the fitted build for $($stock.Id) with optic unlocked = $opticUnlocked."
                }
                Assert-DealGuards $assort $exchange (!$blocked)
            }
        }
        $null = $unlocks.Remove($offerGun.StringTemplateId)
        $null = $unlocks.Remove($offerMount.StringTemplateId)
        $null = $unlocks.Remove($offerOptic.StringTemplateId)
        $assort._selectedItem = $null
        Assert-DealGuards $assort $exchange $false
        $assort._selectedItem = $medkit
        $null = $unlocks.Add($medkit.StringTemplateId)
        Assert-DealGuards $assort $exchange $false
        $buySwitch.Value = $false
        Assert-DealGuards $assort $exchange $true
        $buySwitch.Value = $true
        $otherAssort = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.Trading.Assortment])
        $otherAssort._selectedItem = $medkit
        $otherExchange = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([AutoExchange])
        Assert-DealGuards $otherAssort $otherExchange $true
        if ($marked.Invoke($null, @($stockView, $otherAssort)) -or ![object]::ReferenceEquals($otherAssort.SelectedItem, $medkit)) {
            throw 'Another assortment was affected by the active trader.'
        }
        $container.SetValue($stockView, $null)
        if ($marked.Invoke($null, @($stockView, $assort))) { throw 'A player-owned view received a trader price label.' }
        $container.SetValue($stockView, $stockGrid)
        $screen.TradeMode = [EFT.UI.ETradeMode]::Sale
        if ($marked.Invoke($null, @($stockView, $assort)) -or -not (& $canDeal)) { throw 'The Sell tab was restricted.' }
        Assert-DealGuards $assort $exchange $true
        $screen.TradeMode = [EFT.UI.ETradeMode]::Purchase
        $shopType.GetField('_catalogueRead', $privateInstance).SetValue($shop, $null) # Fence skips WatchRead.
        Assert-DealGuards $assort $exchange $true
        $shopType.GetField('_catalogueRead', $privateInstance).SetValue($shop, $read.Task)
        $activeShop.SetValue($null, $null)
        Assert-DealGuards $assort $exchange $true
    } finally {
        $harmony.UnpatchSelf()
        $activeShop.SetValue($null, $previousShop)
        $null = $unlocks.Remove($pickerItem.StringTemplateId)
        $null = $unlocks.Remove($medkit.StringTemplateId)
        $revision.SetValue($null, $originalRevision)
    }
    Write-Output 'PASS  Trader prices and Deal check the offered item and its nested fitted parts for cash and barter.'
    Write-Output 'PASS  Currency conversion and purchase recheck the current offer only on the active non-Fence Buy tab.'

    $family = New-SaleTemplate '5448fe124bdc2da5018b4567' $null
    $covers = $client.GetType("$namespace.GearSales").GetMethod('CoversTemplate', $flags)
    foreach ($class in 'specialWeapon', 'grenadeLauncher') {
        $launcher = [EFT.InventoryLogic.WeaponTemplate]::new()
        $launcher._type = [EFT.InventoryLogic.NodeType]::Item
        $launcher.Parent = New-SaleTemplate '5422acb9af1c889c16000029' $null
        $launcher.Width = $launcher.Height = 1
        $launcher.weapClass = $class
        if ($covers.Invoke($null, @($launcher)) -ne ($class -eq 'grenadeLauncher')) {
            throw "Unexpected client catalogue eligibility for $class."
        }
    }
    $partTemplate = New-SaleTemplate '000000000000000000000061' $family
    $part = [EFT.InventoryLogic.Item]::new('000000000000000000000062', $partTemplate)
    $questTemplate = New-SaleTemplate '000000000000000000000063' $family
    $questTemplate.QuestItem = $true
    $questPart = [EFT.InventoryLogic.Item]::new('000000000000000000000064', $questTemplate)
    $ammoFamily = New-SaleTemplate '5485a8684bdc2da71d8b4567' $family
    $round = [EFT.InventoryLogic.Item]::new('000000000000000000000065', (New-SaleTemplate '000000000000000000000066' $ammoFamily))
    $box = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.InventoryLogic.CompoundItem])
    [EFT.InventoryLogic.Item].GetField('<Template>k__BackingField').SetValue($box, $medkitTemplate)
    $boxSlot = [EFT.InventoryLogic.Slot]::new('test', [EFT.InventoryLogic.ItemFilter[]]@(), $false, 0)
    $box.Slots = [EFT.InventoryLogic.Slot[]]@($boxSlot)
    $box.Grids = [EFT.InventoryLogic.Grid[]]@()
    $quoteCheck = $client.GetType("$namespace.GearSales+SellQuote").GetMethod('Prefix', $flags)
    $confirmSale = $client.GetType("$namespace.GearSales+Sell").GetMethod('Prefix', $flags)
    $listingCheck = $client.GetType("$namespace.GearSales+SelectOffer").GetMethod('Prefix', $flags)
    $confirmListing = $client.GetType("$namespace.GearSales+ConfirmOffer").GetMethod('Prefix', $flags)
    $context = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.UI.RagfairNewOfferContext])
    $context._selectedItems = [Collections.Generic.HashSet[EFT.InventoryLogic.Item]]::new()
    $null = $context._selectedItems.Add($box)
    $assort._clones = [Collections.Generic.Dictionary[EFT.InventoryLogic.Item,EFT.InventoryLogic.Item]]::new()
    $assort._clones.Add($medkit, $box)
    $openShop = $shopType.GetMethod('Prefix', $flags)
    $oldLifetime = [EFT.UI.UIParent]::new()
    $lifetime = [EFT.UI.UIParent]::new()
    try {
        $null = $unlocks.Add($part.StringTemplateId)
        $revision.SetValue($null, 1)
        # Rebinding the same trader must survive cleanup from the previous screen lifetime.
        [EFT.Trading.Trader].GetField('Id').SetValue($trader, '579dc571d53a0658a154fbec')
        $screen.TradeMode = [EFT.UI.ETradeMode]::Purchase
        $openShop.Invoke($null, [object[]]@($screen, $oldLifetime))
        $screenTrader.SetValue($screen, $null)
        $openShop.Invoke($null, [object[]]@($screen, $lifetime))
        # EFT assigns the trader inside Show before binding the first quote.
        $screenTrader.SetValue($screen, $trader)
        $oldLifetime.Dispose()
        if ($quoteCheck.Invoke($null, [object[]]@($trader, $part, $null))) { throw 'Fence lost its sale scope before binding stock.' }
        $shopType.GetMethod('Postfix', $flags).Invoke($null, [object[]]@($null))
        if ($null -ne $shopType.GetProperty('BuyTab', $flags).GetValue($null)) { throw 'Fence activated the purchase restriction.' }
        foreach ($item in $questPart, $round, $box, $part) {
            $covered = $item -eq $part
            $selection = [object[]]@($item, $null, $true)
            if ($quoteCheck.Invoke($null, [object[]]@($trader, $item, $null)) -eq $covered -or
                $listingCheck.Invoke($null, $selection) -eq $covered -or
                ($covered -and ($selection[1] -ne 'This sale contains gear you can spawn.' -or $selection[2]))) {
                throw "Wrong PMC sale decision for template $($item.TemplateId)."
            }
        }
        $boxSlot.ContainedItem = $part
        # Leave the same container staged while changing each market's setting.
        foreach ($protectTrader in $false, $true) {
            $traderSale.BoxedValue = $protectTrader
            foreach ($protectListing in $false, $true) {
                $fleaListing.BoxedValue = $protectListing
                $selection = [object[]]@($box, $null, $true)
                $confirmation = [object[]]@($context, $null)
                if ($quoteCheck.Invoke($null, [object[]]@($trader, $box, $null)) -eq $protectTrader -or
                    $confirmSale.Invoke($null, @($assort)) -eq $protectTrader) {
                    throw "Wrong trader quote or confirmation with trader=$protectTrader and flea=$protectListing."
                }
                if ($listingCheck.Invoke($null, $selection) -eq $protectListing -or $selection[2] -eq $protectListing -or
                    $confirmListing.Invoke($null, $confirmation) -eq $protectListing -or
                    [bool]$confirmation[1].Failed -ne $protectListing) {
                    throw "Wrong flea selection or confirmation with trader=$protectTrader and flea=$protectListing."
                }
            }
        }
        $boxSlot.ContainedItem = $null
        if (!$confirmSale.Invoke($null, @($assort)) -or !$confirmListing.Invoke($null, [object[]]@($context, $null))) {
            throw 'The empty container stayed blocked.'
        }
        $lifetime.Dispose()
        if (!$quoteCheck.Invoke($null, [object[]]@($trader, $part, $null))) { throw 'Fence kept the PMC sale filter for the Scav transfer.' }
    } finally {
        $null = $unlocks.Remove($part.StringTemplateId)
        $revision.SetValue($null, $originalRevision)
        $oldLifetime.Dispose()
        $lifetime.Dispose()
    }
    Write-Output 'PASS  All four sale settings combinations independently gate trader quotes, flea selection and both confirmations, including staged containers. Fence restores Scav quotes on close.'

    $tabType = $client.GetType("$namespace.ItemUnlockTab")
    $inset = $tabType.GetMethod('InsetBesideMastery', $flags)
    $tile = [UnityEngine.Rect]::new(-32, -32, 64, 64)
    if ($inset.Invoke($null, @($tile, [UnityEngine.Rect]::new(-32, -28, 10, 56))) -ne 12 -or
        $inset.Invoke($null, @($tile, [UnityEngine.Rect]::new(-32, -28, 10, 10))) -ne 2) {
        throw 'The tab must clear the mastery bar only when it crosses the tab at mid-left.'
    }
    $hint = $tabType.GetMethod('Hint', $flags)
    $isUnlocked = $gear.GetMethod('IsUnlocked', $flags)
    $lockedAttachments = $gear.GetMethod('LockedAttachments', $flags)
    $rigTemplate = [EFT.InventoryLogic.CompoundItemTemplate]::new()
    $rigTemplate._id = [EFT.MongoID]'000000000000000000000068'
    $rigTemplate._type = [EFT.InventoryLogic.NodeType]::Item
    $rigTemplate.Parent = New-SaleTemplate '5448e5284bdc2dcb718b4567' $null
    $rigTemplate.Width = $rigTemplate.Height = 1
    $rigTemplate.Slots = @([EFT.InventoryLogic.Slot]::new('front_plate', $filters, $false, 'Merge'),
                           [EFT.InventoryLogic.Slot]::new('back_plate', $filters, $false, 'Merge'))
    $rigTemplate.Grids = @([EFT.InventoryLogic.Grid]::new('main', 2, 2, $false, $filters, $null))
    $rig = [EFT.InventoryLogic.CompoundItem]::new('000000000000000000000069', $rigTemplate)
    $copy = [EFT.InventoryLogic.CompoundItem]::new('000000000000000000000070', $rigTemplate)
    $nested = [EFT.InventoryLogic.CompoundItem]::new('000000000000000000000071', $rigTemplate)
    try {
        $revision.SetValue($null, -1)
        if ($needsUnlock.Invoke($null, @($part))) { throw 'An unknown catalogue showed +.' }
        $revision.SetValue($null, 0)
        if (!$needsUnlock.Invoke($null, @($rig)) -or !$needsUnlock.Invoke($null, @($part)) -or
            $needsUnlock.Invoke($null, @($round)) -or $needsUnlock.Invoke($null, @($questPart))) {
            throw 'A known empty catalogue did not follow template eligibility.'
        }

        $rig.Slots[0].ContainedItem = $nested
        $nested.Slots[0].ContainedItem = $part
        $rig.Slots[1].ContainedItem = [EFT.InventoryLogic.Item]::new('000000000000000000000086', $partTemplate)
        $count = $lockedAttachments.Invoke($null, @($rig, $false))
        if ($count -ne 3 -or $hint.Invoke($null, @($isUnlocked.Invoke($null, @($rig)), $count)) -cne "Not yet unlocked`n3 attachments not yet unlocked") {
            throw 'The hover count must include each fitted copy and nested part that is not yet unlocked, with the root listed separately.'
        }
        $null = $unlocks.Add($rig.StringTemplateId)
        $rig.Slots[1].ContainedItem = $null
        $count = $lockedAttachments.Invoke($null, @($rig, $false))
        if ($count -ne 1 -or $hint.Invoke($null, @($isUnlocked.Invoke($null, @($rig)), $count)) -cne "Unlocked`n1 attachment not yet unlocked" -or
            $hint.Invoke($null, @($isUnlocked.Invoke($null, @($part)), 0)) -cne 'Not yet unlocked') { throw 'Unexpected item status or attachment count.' }
        [Comfort.Common.Singleton[EFT.AbstractGame]]::Instance = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.LocalGame])
        if (!$needsUnlock.Invoke($null, @($rig)) -or $needsUnlock.Invoke($null, @($copy))) { throw 'The fitted grandchild must mark only its own parent in raid.' }
        $null = $unlocks.Add($part.StringTemplateId)
        if ($needsUnlock.Invoke($null, @($rig))) { throw 'The last earned attachment did not clear the parent.' }
        $null = $unlocks.Remove($part.StringTemplateId)
        $nested.Slots[0].ContainedItem = $null
        $null = $rig.Grids[0].FindLocationForItem($part).Add($part, $false)
        if ($needsUnlock.Invoke($null, @($rig)) -or !$needsUnlock.Invoke($null, @($part)) -or
            !$gear.GetMethod('AcquisitionMayUnlock', $flags).Invoke($null, @($rig))) {
            throw 'Packed gear must qualify for discovery and its own tab, while leaving the rig unmarked.'
        }
    } finally {
        $null = $unlocks.Remove($rig.StringTemplateId)
        $null = $unlocks.Remove($part.StringTemplateId)
        $revision.SetValue($null, $originalRevision)
        [Comfort.Common.Singleton[EFT.AbstractGame]]::Instance = $null
    }
    Write-Output 'PASS  + uses the cached PMC catalogue in raid, counts fitted parts recursively, and ignores packed contents.'

    $spares = $client.GetType("$namespace.SpareMagazines", $true)
    $binding = $spares.GetCustomAttributes([HarmonyLib.HarmonyPatch], $false)[0].info
    if ($binding.methodType -ne [HarmonyLib.MethodType]::Constructor -or
        $binding.declaringType -ne [EFT.UI.InventoryItemContextInteractions] -or
        $null -eq $binding.declaringType.GetConstructor($binding.argumentTypes)) {
        throw 'The spare magazine action must bind to the native inventory context menu.'
    }
    $request = $spares.GetMethod('RequestedCopies', $flags)
    $inventoryProperty = $gear.GetProperty('Inventory', $flags)
    $previousInventory = $inventoryProperty.GetValue($null)
    $inventory = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.InventoryLogic.BackEndInventoryController])
    $weapon = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.InventoryLogic.Weapon])
    $magazine = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.InventoryLogic.Magazine])
    $magTemplate = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.InventoryLogic.MagazineTemplate])
    $magId = '000000000000000000000021'
    $magTemplate._id = [EFT.MongoID]$magId
    [EFT.InventoryLogic.Item].GetField('<Template>k__BackingField').SetValue($magazine, $magTemplate)
    $magSlot = [EFT.InventoryLogic.Slot]::new('mod_magazine', [EFT.InventoryLogic.ItemFilter[]]@(), $false, 0)
    $weapon.Slots = [EFT.InventoryLogic.Slot[]]@($magSlot)
    $weapon.CurrentAddress = $inventory.CreateItemAddress()
    $magSlot.ContainedItem = $magazine
    try {
        $revision.SetValue($null, 1)
        $inventoryProperty.SetValue($null, $inventory)
        $requestSpares = { $request.Invoke($null, @($weapon, $magId)) }
        if ($null -ne (& $requestSpares)) { throw 'A locked magazine could be copied.' }
        $null = $unlocks.Add($magId)
        foreach ($mode in 'ExternalMagazine', 'ExternalMagazineWithInternalReloadSupport') {
            $magTemplate.ReloadMagType = $mode
            foreach ($size in @(@(1, 1, 3), @(1, 2, 2), @(2, 1, 2), @(1, 3, 2), @(3, 1, 2), @(2, 2, 1), @(1, 4, 1))) {
                $magTemplate.Width, $magTemplate.Height, $expected = $size
                $line = & $requestSpares
                if ($line.TemplateId -cne $magId -or $line.Quantity -ne $expected) {
                    throw "Wrong spare magazine request for footprint $($magTemplate.Width)x$($magTemplate.Height)."
                }
            }
        }
        if ($null -ne $request.Invoke($null, @($weapon, '000000000000000000000022'))) {
            throw 'A different model could be issued after the weapon menu opened.'
        }
        $magTemplate.ReloadMagType = 'InternalMagazine'
        if ($null -ne (& $requestSpares)) { throw 'An internal magazine could be copied.' }
        $magTemplate.ReloadMagType = 'ExternalMagazine'
        $magSlot.ContainedItem = $null
        if ($null -ne (& $requestSpares)) { throw 'A weapon with an empty slot could issue magazines.' }
        $magSlot.ContainedItem = $magazine
        $weapon.CurrentAddress = $null
        if ($null -ne (& $requestSpares)) { throw 'A weapon outside the PMC inventory could issue magazines.' }
    } finally {
        $null = $unlocks.Remove($magId)
        $inventoryProperty.SetValue($null, $previousInventory)
        $revision.SetValue($null, $originalRevision)
    }
    Write-Output 'PASS  The weapon action requests empty stash copies of the fitted, unlocked magazine according to its footprint.'

    $preview = $client.GetType("$namespace.EquipmentPresets+Preview").GetMethod('Prefix', $flags)
    $previewLifetime = [EFT.UI.UIParent]::new()
    $updates = $gear.GetField('Updated', $flags)
    $subscriptions = $updates.GetValue($null)?.GetInvocationList().Count
    $presetScreen = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.UI.EquipmentBuildsScreen])
    $presetScreen._equipButton = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([EFT.UI.DefaultUIButton])
    $presetScreen._equipBuildIcon = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([UnityEngine.UI.Image])
    $unavailable = [EFT.UI.InteractableElement].GetField('_unavailable', 'Instance, Public, NonPublic')
    $mosin = [EFT.InventoryLogic.WeaponTemplate]::new()
    $mosin._id = [EFT.MongoID]'5bfd297f0db834001a669119'
    [EFT.InventoryLogic.Item].GetField('<Template>k__BackingField').SetValue($weapon, $mosin)
    $round.StackObjectsCount = 3
    $mixed = [Collections.Generic.List[EFT.InventoryLogic.Item]]::new([EFT.InventoryLogic.Item[]]@($weapon, $round))
    $rifleOnly = [Collections.Generic.List[EFT.InventoryLogic.Item]]::new([EFT.InventoryLogic.Item[]]@($weapon))
    try {
        $inventoryProperty.SetValue($null, $inventory)
        $null = $unlocks.Add($weapon.StringTemplateId)
        foreach ($case in @(
            @('Standard', $mixed, 1, $inventory, $false, 1),
            @('Custom', $mixed, 1, $inventory, $false, 1),
            @('Standard', $rifleOnly, 1, $inventory, $false, 0),
            @('Storage', $mixed, 1, $inventory, $false, 2),
            @('Custom', $mixed, -1, $inventory, $false, 2),
            @('Custom', $mixed, 1, $controller, $false, 2),
            @('Custom', $mixed, 1, $inventory, $true, 2)
        )) {
            $kind, $shortages, $catalogueRevision, $owner, $disabled, $expected = $case
            $build = [EFT.UI.Builds.EquipmentBuild]::new([EFT.MongoID]'000000000000000000000070', 'Sharpshooter', $kind)
            $revision.SetValue($null, $catalogueRevision)
            $unavailable.SetValue($presetScreen._equipButton, $disabled)
            $values = [object[]]@($presetScreen, $build, $owner, $shortages, $null, $previewLifetime)
            $preview.Invoke($null, $values)
            $visible = $values[3]
            if ($visible.Count -ne $expected -or ($expected -eq 1 -and
                (![object]::ReferenceEquals($visible[0], $round) -or $visible[0].StackObjectsCount -ne 3)) -or
                ($expected -eq 2 -and ![object]::ReferenceEquals($visible, $shortages))) {
                throw "Wrong missing items in the $kind preset preview (revision $catalogueRevision, disabled $disabled)."
            }
        }
        if ($mixed.Count -ne 2 -or $rifleOnly.Count -ne 1 -or $mixed[0] -ne $weapon) {
            throw 'Drawing a preset changed the inventory simulation used to supply gear.'
        }
        if ($updates.GetValue($null).GetInvocationList().Count -ne (1 + $subscriptions)) {
            throw 'Repeated preset previews must share one catalogue subscription per opening.'
        }
        # A reset can revoke the only free supply in a previously ready preset.
        $null = $unlocks.Remove($weapon.StringTemplateId)
        $unavailable.SetValue($presetScreen._equipButton, $false)
        $values = [object[]]@($presetScreen, $build, $inventory, $rifleOnly, $null, $previewLifetime)
        $preview.Invoke($null, $values)
        if ($values[3].Count -ne 1 -or ![object]::ReferenceEquals($values[3][0], $weapon)) {
            throw 'The refreshed preset preview still hides a revoked unlock.'
        }
    } finally {
        $previewLifetime.Dispose()
        $null = $unlocks.Remove($weapon.StringTemplateId)
        $inventoryProperty.SetValue($null, $previousInventory)
        $revision.SetValue($null, $originalRevision)
    }
    if ([int]$updates.GetValue($null)?.GetInvocationList().Count -ne [int]$subscriptions) {
        throw 'Closing the equipment preset screen left a catalogue subscription active.'
    }
    Write-Output 'PASS  Standard and custom previews hide the unlocked Mosin and keep the exact missing ammunition stack. Storage, catalogue and simulation guards pass through.'

    $hooks = @(
        $client.GetType("$namespace.WeaponModificationBonusPatch", $true).GetMethod('Postfix', $flags)
        $client.GetType("$namespace.EditBuildTaskBarPatch", $true).GetMethod('Prefix', $flags)
    )
    $workbenchSwitch.Value = $false
    foreach ($hook in $hooks) {
        $values = [object[]]@([EFT.EBonusType]::UnlockWeaponModification, $false)
        $null = $hook.Invoke($null, $values)
        if ($values[1]) { throw 'Disabling early access must respect the missing Workbench.' }
    }
    $workbenchSwitch.Value = $true
    try {
        # EFT identifies a raid by game type. These managed stand-ins skip all Unity constructors.
        foreach ($scene in @($null, [EFT.HideoutGame], [EFT.LocalGame])) {
            if ($null -ne $scene) {
                [Comfort.Common.Singleton[EFT.AbstractGame]]::Instance = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($scene)
            }
            foreach ($bonus in [EFT.EBonusType]::UnlockWeaponModification, [EFT.EBonusType]::UnlockItemCraft) {
                foreach ($active in $false, $true) {
                    $expected = $active -or ($bonus -eq [EFT.EBonusType]::UnlockWeaponModification -and $scene -ne [EFT.LocalGame])
                    foreach ($hook in $hooks) {
                        $values = [object[]]@($bonus, $active)
                        $null = $hook.Invoke($null, $values)
                        if ($values[1] -ne $expected) { throw "$($hook.DeclaringType.Name) returned $($values[1]) for $bonus (active=$active, game=$scene)" }
                    }
                }
            }
        }
    } finally {
        [Comfort.Common.Singleton[EFT.AbstractGame]]::Instance = $null
    }
    Write-Output 'PASS  Both edit menus allow a level-zero Workbench in the stash and Hideout, and respect raid and crafting bonus state.'
}
