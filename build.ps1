param(
    [string]$SPTPath,

    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',

    [switch]$InstallMod,

    [switch]$InstallClientMod,

    [switch]$InstallServerMod,

    [switch]$Test,
    [switch]$PackageRelease
)

$ErrorActionPreference = 'Stop'

if (-not $PSBoundParameters.ContainsKey('SPTPath')) {
    $SPTPath = dotnet msbuild "$PSScriptRoot\Directory.Build.props" -getProperty:SPTPath
    if ($LASTEXITCODE -ne 0) { throw "Could not read SPTPath from MSBuild. $SPTPath" }
}
if (-not $SPTPath) { throw 'Pass -SPTPath or define SPTPath in SPT.4.1.local.props above the repository.' }

if (-not (Test-Path -LiteralPath "$SPTPath\EscapeFromTarkov_Data\Managed\Assembly-CSharp.dll" -PathType Leaf)) {
    throw "Missing EscapeFromTarkov_Data/Managed/Assembly-CSharp.dll in '$SPTPath'."
}
$SPTPath = (Resolve-Path -LiteralPath $SPTPath).Path

$buildArgs = @(
    "$PSScriptRoot\Catalogue.slnx"
    "-c", $Configuration
    "-p:SPTPath=$SPTPath"
    "-p:InstallClientMod=$($InstallMod -or $InstallClientMod)"
    "-p:InstallServerMod=$($InstallMod -or $InstallServerMod)"
    "-p:PackageRelease=$($PackageRelease.IsPresent)"
    "-m:1"
    "-p:NuGetAudit=false"
    "-tl:off"
)
dotnet build @buildArgs
if ($LASTEXITCODE -ne 0) { throw "dotnet build failed ($LASTEXITCODE)" }

if ($Test) {
    $env:CATALOGUE_TEST_SPT_PATH = (Resolve-Path -LiteralPath $SPTPath).Path
    dotnet test "$PSScriptRoot\Tests\Catalogue.Tests.csproj" -c $Configuration -m:1 "-p:SPTPath=$SPTPath" "-p:NuGetAudit=false" -tl:off --logger "console;verbosity=normal"
    if ($LASTEXITCODE -ne 0) { throw "Mod tests failed ($LASTEXITCODE)" }
    $clientAssembly = Join-Path $PSScriptRoot "Client/bin/$Configuration/netstandard2.1/Liquidwarp-Catalogue.Client.dll"
    # SPT's Harmony needs .NET 10. Resolve the test host from the repository's tool manifest.
    Push-Location -LiteralPath $PSScriptRoot
    try {
        dotnet tool restore
        if ($LASTEXITCODE -ne 0) { throw "Test PowerShell restore failed ($LASTEXITCODE)" }
        dotnet tool run pwsh -- -NoProfile -File ./Tests/Test-Contracts.ps1 -SPTPath $env:CATALOGUE_TEST_SPT_PATH -ClientAssembly $clientAssembly
        if ($LASTEXITCODE -ne 0) { throw "DLL contract checks failed ($LASTEXITCODE)" }
        dotnet tool run pwsh -- -NoProfile -File ./Tests/Test-EquipmentPresets.ps1 -SPTPath $env:CATALOGUE_TEST_SPT_PATH -ClientAssembly $clientAssembly
        if ($LASTEXITCODE -ne 0) { throw "Equipment preset checks failed ($LASTEXITCODE)" }
    } finally {
        Pop-Location
    }
}
