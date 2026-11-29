#Requires -Version 7.6
[CmdletBinding()]
param([Parameter(Mandatory)][string]$RunDirectory)

$ErrorActionPreference = 'Stop'
$run = Get-Content -LiteralPath (Join-Path $RunDirectory 'test-profile.json') -Raw | ConvertFrom-Json
if ($run.username -cnotmatch '^LootQA[abcdefghjkmnpqrstuvwxyz]{8}$' -or $run.profileHash -notmatch '^[a-f0-9]{64}$') {
    throw 'Select the run folder printed by Invoke-UiSession.ps1 -PrepareOnly.'
}
if (Get-Process -Name 'SPT.Server','EscapeFromTarkov','SPT.Launcher' -ErrorAction SilentlyContinue) {
    throw 'Finish the UI session and wait for server shutdown before preparing progression.'
}

function Read-Data([string]$path) {
    Get-Content -LiteralPath $path -Raw | ConvertFrom-Json -AsHashtable -DateKind String
}

$runtime = Join-Path $run.instance 'SPT_Runtime'
$profiles = Join-Path $runtime 'user/profiles'
$files = @(foreach ($file in Get-ChildItem -LiteralPath $profiles -File -Filter '*.json') {
    if ($file.BaseName -cnotmatch '^[a-f0-9]{24}$') { continue }
    $bytes = [Text.Encoding]::UTF8.GetBytes($file.BaseName)
    if ([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes)) -eq $run.profileHash) { $file }
})
if ($files.Count -ne 1) { throw 'The recorded test PMC was not found on its installation.' }
$file = $files[0]
$profile = Read-Data $file.FullName
$pmc = $profile.characters.pmc
if ($profile.info.username -cne $run.username -or $profile.info.edition -cne 'Standard' -or
    $pmc._id -cne $file.BaseName -or $pmc.Info.Nickname -cne $run.username -or $pmc.Info.Side -cne 'Usec') {
    throw 'The saved account and character do not match the seeded Standard USEC.'
}

$database = Join-Path $runtime 'SPT_Data/database'
$questId = '6663149f1d3ec95634095e75' # Ragman's Circulate
$prerequisite = '6663149cfd5ca9577902e037' # The Invisible Hand
$finalModel = '59e763f286f7742ee57895da' # Pilgrim, claimed in game
$recipeId = '5eda072cf6626f08ef0efed4' # BNTI Module-3M, Lavatory 1
$armor = '59e7635f86f7742cbf2c1095'
$quest = (Read-Data (Join-Path $database 'templates/quests.json'))[$questId]
$start = @($quest.conditions.AvailableForStart)
$objective = $quest.conditions.AvailableForFinish | Where-Object id -eq '666973ee1d80fbbbfeaf46c9'
$models = @($objective.target | Sort-Object -Unique)
$recipe = (Read-Data (Join-Path $database 'hideout/production.json')).recipes | Where-Object _id -eq $recipeId
if ($start.Count -ne 1 -or $start[0].target -ne $prerequisite -or $start[0].status -notcontains 4 -or
    $models.Count -lt 50 -or $models -notcontains $finalModel -or $recipe.endProduct -ne $armor -or
    $recipe.count -ne 1 -or $recipe.areaType -ne 2 -or $recipe.productionTime -le 0) {
    throw 'The installed Circulate quest or Module-3M recipe does not match the progression fixture.'
}

$lavatory = $pmc.Hideout.Areas | Where-Object type -eq $recipe.areaType
$modKey = 'net.liquidwarp.lootprint'
$ledger = $profile.spt[$modKey]
$held = @($pmc.Inventory.items | ForEach-Object { $_._tpl })
$known = $held + @($ledger.unlockedTemplates)
$questStarted = $pmc.Quests | Where-Object { $_.qid -in $prerequisite, $questId }
if ($questStarted -or $null -eq $lavatory -or $lavatory.level -ne 0 -or $lavatory.constructing -or
    $pmc.Hideout.Production.Contains($recipeId) -or $known -contains $finalModel -or $known -contains $armor) {
    throw 'Use a fresh prepared PMC with Lavatory 0, neither quest started and neither test reward earned.'
}
if ($null -ne $ledger -and $ledger.schemaVersion -ne 1) { throw 'Unrecognized Lootprint ledger.' }
$ownedModels = @($models | Where-Object { $_ -in $known })
if ($ownedModels.Count -gt 49) { throw 'Too many qualifying models already earned.' }
$historical = @($models | Where-Object { $_ -notin $known -and $_ -ne $finalModel } | Select-Object -First (49 - $ownedModels.Count))
if ($null -eq $ledger) {
    $ledger = @{schemaVersion = 1; revision = 0; unlockedTemplates = @()}
    $profile.spt[$modKey] = $ledger
}
$ledger.unlockedTemplates = @(($ledger.unlockedTemplates + $ownedModels + $historical) | Sort-Object -Unique)
$ledger.revision++

# Leave acceptance, counter creation, the final acquisition and turn-in to Lootprint and SPT.
$now = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
$pmc.Quests += @{qid = $prerequisite; startTime = $now; status = 4; statusTimers = @{'4' = $now}; completedConditions = @()}
$lavatory.level = 1
$pmc.Hideout.Production[$recipeId] = @{
    RecipeId = $recipeId; Progress = $recipe.productionTime; ProductionTime = $recipe.productionTime
    StartTimestamp = $now - $recipe.productionTime; inProgress = $true; Interrupted = $false
    Products = @(); GivenItemsInStart = @(); SkipTime = 0; needFuelForAllProductionTime = $false
}

$temporary = Join-Path $file.DirectoryName ([IO.Path]::GetRandomFileName())
try {
    $json = $profile | ConvertTo-Json -Depth 100 -Compress -WarningAction Stop
    [IO.File]::WriteAllText($temporary, $json)
    [IO.File]::Move($temporary, $file.FullName, $true)
} finally {
    if ([IO.File]::Exists($temporary)) { [IO.File]::Delete($temporary) }
}
Write-Host "Prepared $($run.username) for UI-14 and UI-15. Resume this run to accept Circulate at 49/50 and collect one Module-3M."
