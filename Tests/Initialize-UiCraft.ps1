#Requires -Version 7.6
[CmdletBinding()]
param([Parameter(Mandatory)][string]$RunDirectory)

$ErrorActionPreference = 'Stop'
$run = Get-Content -LiteralPath (Join-Path $RunDirectory 'test-profile.json') -Raw | ConvertFrom-Json
if ($run.username -cnotmatch '^LootQA[abcdefghjkmnpqrstuvwxyz]{8}$' -or $run.profileHash -notmatch '^[a-f0-9]{64}$') {
    throw 'Select the run folder printed by Invoke-UiSession.ps1 -PrepareOnly.'
}
if (Get-Process -Name 'SPT.Server','EscapeFromTarkov','SPT.Launcher' -ErrorAction SilentlyContinue) {
    throw 'Finish the UI session and wait for server shutdown before preparing the craft.'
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
$recipeId = '5eda072cf6626f08ef0efed4' # BNTI Module-3M, Lavatory 1
$armor = '59e7635f86f7742cbf2c1095'
$recipe = (Read-Data (Join-Path $database 'hideout/production.json')).recipes | Where-Object _id -eq $recipeId
if ($recipe.endProduct -ne $armor -or $recipe.count -ne 1 -or $recipe.areaType -ne 2 -or $recipe.productionTime -le 0) {
    throw 'The installed Module-3M recipe does not match the craft fixture.'
}

$lavatory = $pmc.Hideout.Areas | Where-Object type -eq $recipe.areaType
$earned = $profile.spt.'net.liquidwarp.lootprint'.unlockedTemplates
if ($null -eq $lavatory -or $lavatory.level -ne 0 -or $lavatory.constructing -or
    $pmc.Hideout.Production.Contains($recipeId) -or $pmc.Inventory.items._tpl -contains $armor -or $earned -contains $armor) {
    throw 'Use a fresh prepared PMC with Lavatory 0 and no Module-3M owned or earned.'
}

$now = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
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
Write-Host "Prepared $($run.username) for UI-12. Resume this run to collect one Module-3M."
