#Requires -Version 7.6
[CmdletBinding(DefaultParameterSetName = 'Run')]
param(
    [Parameter(Mandatory)][string]$SPTPath,
    [Parameter(ParameterSetName = 'Run')][switch]$UseLauncher,
    [Parameter(ParameterSetName = 'Run')][string]$OutputRoot,
    [Parameter(ParameterSetName = 'Run')][string]$ResumeRun,
    [Parameter(ParameterSetName = 'Run')][switch]$PrepareOnly,
    [Parameter(Mandatory, ParameterSetName = 'Signal')][int]$SignalServer,
    [Parameter(Mandatory, ParameterSetName = 'Signal')][long]$StartTicks
)

$ErrorActionPreference = 'Stop'
if (!$IsWindows) { throw 'This session runner requires Windows.' }
$root = (Get-Item -LiteralPath $SPTPath).FullName
$runtime = Join-Path $root 'SPT_Runtime'
$serverExe = Join-Path $runtime 'SPT.Server.exe'
$gameExe = Join-Path $root 'EscapeFromTarkov.exe'
$launcherExe = Join-Path $runtime 'SPT.Launcher.exe'
$unityLog = Join-Path $env:USERPROFILE 'AppData\LocalLow\Battlestate Games\EscapeFromTarkov\Player.log'

# Send Ctrl+C from a short-lived helper attached only to this run's private server console.
if ($PSCmdlet.ParameterSetName -eq 'Signal') {
    $owned = Get-Process -Id $SignalServer
    if ($owned.Path -ne $serverExe -or $owned.StartTime.ToUniversalTime().Ticks -ne $StartTicks) {
        throw 'Server identity changed.'
    }
    Add-Type -TypeDefinition @'
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
public static class SptTestConsole {
    [DllImport("kernel32", SetLastError=true)] static extern bool FreeConsole();
    [DllImport("kernel32", SetLastError=true)] static extern bool AttachConsole(uint pid);
    [DllImport("kernel32", SetLastError=true)] static extern uint GetConsoleProcessList([Out] uint[] ids, uint length);
    [DllImport("kernel32", SetLastError=true)] static extern bool SetConsoleCtrlHandler(IntPtr handler, bool add);
    [DllImport("kernel32", SetLastError=true)] static extern bool GenerateConsoleCtrlEvent(uint control, uint group);
    public static void Stop(uint server, uint helper) {
        FreeConsole();
        if (!AttachConsole(server)) throw new Win32Exception();
        var ids = new uint[16];
        uint count = GetConsoleProcessList(ids, (uint)ids.Length);
        if (count != 2 || Array.IndexOf(ids, server) < 0 || Array.IndexOf(ids, helper) < 0)
            throw new InvalidOperationException("Server console is shared; cancelling shutdown.");
        if (!SetConsoleCtrlHandler(IntPtr.Zero, true) || !GenerateConsoleCtrlEvent(0, 0))
            throw new Win32Exception();
    }
}
'@
    [SptTestConsole]::Stop($owned.Id, $PID)
    return
}

function Get-LogFiles {
    Get-Item -LiteralPath $unityLog -ErrorAction SilentlyContinue
    foreach ($path in 'BepInEx\LogOutput.log','SPT_Runtime\user\logs\Launcher.log') {
        Get-Item -LiteralPath (Join-Path $root $path) -ErrorAction SilentlyContinue
    }
    foreach ($path in 'Logs','SPT_Runtime\user\logs\spt') {
        Get-ChildItem -LiteralPath (Join-Path $root $path) -Recurse -File -Filter '*.log' -ErrorAction SilentlyContinue
    }
}

function LogTail([IO.Stream]$stream, [long]$end) {
    $count = [int][Math]::Min(256, $end)
    $stream.Position = $end - $count
    $bytes = [byte[]]::new($count)
    $stream.ReadExactly($bytes)
    return [Convert]::ToBase64String($bytes)
}

function Write-RunLog([IO.TextReader]$reader, [string]$relative) {
    $slice = Join-Path $runDir $relative
    $null = [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($slice))
    $writer = [IO.StreamWriter]::new($slice)
    $warnings = $errors = 0
    try {
        while ($null -ne ($line = $reader.ReadLine())) {
            $line = $line -replace '(?i)(-token=|PHPSESSID=|Bearer\s+)[^\s;,"]+', '$1[redacted]'
            if ($testProfile.profileId) { $line = $line.Replace([string]$testProfile.profileId,'[profile]') }
            $writer.WriteLine($line)
            if ($line -match '\[Warn(ing)?\s*[:\]]|\|Warn(ing)?\|') { $warnings++ }
            elseif ($line -match '\b(error|fatal|critical|panic)\b|\b\w*Exception\b|\bfailed to\b|Native Crash Reporting') { $errors++ }
            elseif ($line -match '\bwarn(ing)?\b') { $warnings++ }
        }
    } finally { $writer.Dispose() }
    "$relative  |  $errors possible error lines, $warnings warning lines"
}

function Export-RunLogs {
    $summary = foreach ($file in Get-LogFiles) {
        $old = $baseline[$file.FullName]
        if ($old -and $file.Length -eq $old.Length -and $file.LastWriteTimeUtc.Ticks -eq $old.Written) { continue }
        $stream = $file.Open('Open','Read',([IO.FileShare]'ReadWrite, Delete'))
        try {
            $offset = 0L
            if ($old -and $stream.Length -ge $old.Length -and (LogTail $stream $old.Length) -ceq $old.Tail) {
                $offset = $old.Length
            }
            $stream.Position = $offset
            $reader = [IO.StreamReader]::new($stream)
            $relative = if ($file.FullName -eq $unityLog) { 'Unity\Player.log' } else { [IO.Path]::GetRelativePath($root,$file.FullName) }
            try { Write-RunLog $reader $relative } finally { $reader.Dispose() }
        } finally { $stream.Dispose() }
    }
    if ($stdout -and $game.HasExited) {
        $console = ($stdout.GetAwaiter().GetResult(), $stderr.GetAwaiter().GetResult()) -join [Environment]::NewLine
        if (![string]::IsNullOrWhiteSpace($console)) {
            $reader = [IO.StringReader]::new($console)
            try { $summary = @($summary) + (Write-RunLog $reader 'client-console.log') } finally { $reader.Dispose() }
        }
    }
    @($summary) | Set-Content -LiteralPath (Join-Path $runDir 'log-index.txt')
    Write-Host "Run-only logs and diagnostic counts: $runDir"
    Write-Host "Analyze this run's logs in '$runDir'. Correlate errors and warnings with case IDs and timestamps, and verify logout and shutdown."
}

function New-SptHttpClient([Security.Cryptography.X509Certificates.X509Certificate2]$certificate) {
    $handler = [Net.Http.SocketsHttpHandler]::new()
    $handler.UseProxy = $false
    $handler.AllowAutoRedirect = $false
    $handler.UseCookies = $false
    $policy = [Security.Cryptography.X509Certificates.X509ChainPolicy]::new()
    $policy.TrustMode = 'CustomRootTrust'
    $policy.RevocationMode = 'NoCheck'
    $policy.CustomTrustStore.Add($certificate) | Out-Null
    $handler.SslOptions.CertificateChainPolicy = $policy
    $client = [Net.Http.HttpClient]::new($handler)
    $client.Timeout = [TimeSpan]::FromSeconds(60)
    $client.DefaultRequestHeaders.Add('responsecompressed','0')
    return $client
}

function Invoke-SptApi([string]$route, [hashtable]$body, [Threading.CancellationToken]$token = [Threading.CancellationToken]::None) {
    $url = "$backend/$route"
    if ($null -eq $body) { $response = $http.GetAsync($url,$token).GetAwaiter().GetResult() }
    else {
        $buffer = [IO.MemoryStream]::new()
        $zip = [IO.Compression.ZLibStream]::new($buffer,[IO.Compression.CompressionLevel]::Fastest,$true)
        try { $zip.Write([Text.Encoding]::UTF8.GetBytes(($body | ConvertTo-Json -Compress))) } finally { $zip.Dispose() }
        $payload = [Net.Http.ByteArrayContent]::new($buffer.ToArray())
        try { $response = $http.PutAsync($url,$payload,$token).GetAwaiter().GetResult() }
        finally { $payload.Dispose(); $buffer.Dispose() }
    }
    try {
        $null = $response.EnsureSuccessStatusCode()
        $response.Content.ReadAsStringAsync().GetAwaiter().GetResult() | ConvertFrom-Json -AsHashtable
    } finally { $response.Dispose() }
}

function Get-GameResponse([string]$route, [hashtable]$body) {
    $reply = Invoke-SptApi $route $body
    if ($reply.err -ne 0 -or $null -eq $reply.data) {
        throw "SPT $route failed (err=$($reply.err)): $($reply.errmsg)"
    }
    return ,$reply.data
}

if ($ResumeRun) {
    $saved = Get-Content -LiteralPath (Join-Path $ResumeRun 'test-profile.json') -Raw | ConvertFrom-Json
    if ($saved.instance -ne $root -or $saved.username -cnotmatch '^LootQA[abcdefghjkmnpqrstuvwxyz]{8}$' -or $saved.profileHash -notmatch '^[a-f0-9]{64}$') {
        throw 'The run record does not identify a seeded test PMC on this installation.'
    }
    $userName = $saved.username
    $previousReport = (Get-Item -LiteralPath $ResumeRun).Parent.FullName
    if (!$OutputRoot -and (Test-Path -LiteralPath (Join-Path $previousReport 'report.md') -PathType Leaf)) {
        $OutputRoot = $previousReport
    }
} else {
    # A unique EFT-compatible nickname (14 letters).
    $userName = 'LootQA' + [Security.Cryptography.RandomNumberGenerator]::GetString('abcdefghjkmnpqrstuvwxyz',8)
}
$stamp = [DateTime]::UtcNow.ToString('yyyyMMddTHHmmssfffZ')
if (!$OutputRoot) {
    $project = Get-Item -LiteralPath .
    for ($dir = $project; $dir; $dir = $dir.Parent) {
        if (Test-Path -LiteralPath (Join-Path $dir.FullName '.git')) { $project = $dir; break }
    }
    $OutputRoot = Join-Path $project.FullName "reports/ui-$stamp"
}
$runName = "$userName-$stamp"
$runDir = (New-Item -ItemType Directory -Path (Join-Path $OutputRoot $runName)).FullName
$reportFile = Join-Path $OutputRoot 'report.md'
if (!(Test-Path -LiteralPath $reportFile)) {
    @"
# UI test report

## Environment

First session started at $([DateTime]::UtcNow.ToString('u')) on ``$root``.

## Case results

| Case | Result | PMC and session | Observations and evidence |
| --- | --- | --- | --- |

## Sessions

"@ | Set-Content -LiteralPath $reportFile
}
$mode = if ($PrepareOnly) { 'Profile preparation' } elseif ($UseLauncher) { 'Launcher' } else { 'Direct EFT' }
Add-Content -LiteralPath $reportFile -Value "- [$runName]($runName/) — $mode"
Write-Host "Suite report: $((Get-Item -LiteralPath $reportFile).FullName)"
Write-Host "Run folder: $runDir"

$server = $game = $launcher = $http = $cert = $testProfile = $profileSave = $baseline = $null
$stdout = $stderr = $null
try {
    $active = @(Get-Process -Name 'SPT.Server','SPT.Launcher','EscapeFromTarkov','EscapeFromTarkov_BE' -ErrorAction SilentlyContinue)
    if ($active) { throw ("Already running: " + (($active | ForEach-Object { "$($_.ProcessName) PID $($_.Id)" }) -join ', ')) }
    $null = Get-Item -LiteralPath $serverExe
    if (!$PrepareOnly) {
        $null = Get-Item -LiteralPath $gameExe
        if ($UseLauncher) { $null = Get-Item -LiteralPath $launcherExe }
    }
    $port = (Get-Content -Raw -LiteralPath (Join-Path $runtime 'SPT_Data\configs\http.json') | ConvertFrom-Json).port
    if ([Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners().Port -contains $port) {
        throw "The configured SPT port $port is already in use."
    }
    $backend = "https://127.0.0.1:$port"
    $baseline = @{}
    foreach ($file in Get-LogFiles) {
        $stream = $file.Open('Open','Read',([IO.FileShare]'ReadWrite, Delete'))
        try { $baseline[$file.FullName] = @{Length=$stream.Length; Written=$file.LastWriteTimeUtc.Ticks; Tail=(LogTail $stream $stream.Length)} }
        finally { $stream.Dispose() }
    }

    $server = Start-Process -FilePath $serverExe -WorkingDirectory $runtime -WindowStyle Hidden -PassThru
    $serverTicks = $server.StartTime.ToUniversalTime().Ticks
    Write-Host "Server PID $($server.Id). Checking readiness every 15 seconds."
    $certPath = Join-Path $runtime 'user\certs\server.crt'
    $deadline = $server.StartTime.ToUniversalTime().AddMinutes(4)
    do {
        if ($server.HasExited) { throw "SPT server exited with $($server.ExitCode) before readiness." }
        $now = [DateTime]::UtcNow
        if ($now -ge $deadline) { throw "Local SPT server did not become ready. $lastError" }
        $interval = [int][Math]::Min(15000, ($deadline - $now).TotalMilliseconds)
        $timeout = [Threading.CancellationTokenSource]::new($interval)
        try {
            # SPT can create or replace its certificate during startup.
            $cert = [Security.Cryptography.X509Certificates.X509Certificate2]::CreateFromPem([IO.File]::ReadAllText($certPath))
            $http = New-SptHttpClient $cert
            if ((Invoke-SptApi 'launcher/v2/ping' -token $timeout.Token).Response -eq 'Pong!') { break }
            $lastError = 'Unexpected ping response.'
        } catch { $lastError = $_.Exception.Message }
        finally { $timeout.Dispose() }
        if ($http) { $http.Dispose(); $http = $null }
        if ($cert) { $cert.Dispose(); $cert = $null }
        $waitMs = [int][Math]::Max(0, $interval - ([DateTime]::UtcNow - $now).TotalMilliseconds)
        $null = $server.WaitForExit($waitMs)
    } while ($true)
    if (!$ResumeRun) {
        $types = (Invoke-SptApi 'launcher/v2/types').Response
        if ($types.Keys -cnotcontains 'Standard') { throw 'Server does not offer the Standard edition.' }
        if ((Invoke-SptApi 'launcher/v2/register' @{username=$userName; edition='Standard'}).Response -ne $true) { throw 'Standard account registration failed.' }
    }
    if ((Invoke-SptApi 'launcher/v2/login' @{username=$userName}).Response -ne $true) { throw 'Test account login failed.' }
    $testProfile = (Invoke-SptApi 'launcher/v2/profile' @{username=$userName}).Response
    if ($testProfile.username -cne $userName -or $testProfile.edition -cne 'Standard' -or $testProfile.profileId -cnotmatch '^[a-f0-9]{24}$') {
        throw 'The selected profile does not match the Standard test account.'
    }
    $profileHash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($testProfile.profileId)))
    if ($ResumeRun -and $saved.profileHash -ne $profileHash) { throw 'Test account identity has changed.' }
    $http.DefaultRequestHeaders.Add('Cookie', "PHPSESSID=$($testProfile.profileId)")
    if (!$ResumeRun) {
        $characters = Get-GameResponse 'client/game/profile/list'
        if ($characters -isnot [array] -or $characters.Count -ne 0) { throw 'Character creation requires an empty new account.' }
        # DefaultUsecHead and Usec_1 from SPT’s templates/customization.json.
        $seed = @{side='Usec'; nickname=$userName; headId='5cde96047d6c8b20b577f016'; voiceId='5fc1223595572123ae7384a3'}
        $created = Get-GameResponse 'client/game/profile/create' $seed
        if ($created.uid -cne $testProfile.profileId) { throw 'SPT did not create the requested test PMC.' }
    }
    $characters = Get-GameResponse 'client/game/profile/list'
    if ($characters.Count -ne 2) { throw 'EFT needs the saved PMC and Scav before launch.' }
    $pmc = $characters[0]
    if ($pmc._id -cne $testProfile.profileId -or $pmc.Info.Nickname -cne $userName -or $pmc.Info.Side -ne 'Usec' -or !$pmc.Inventory.stash) {
        throw 'EFT would receive a different or incomplete PMC.'
    }
    if (!$pmc.savage -or $characters[1]._id -cne $pmc.savage -or $characters[1].Info.Side -ne 'Savage') {
        throw 'EFT would receive an incomplete Scav for the test account.'
    }
    if (!$ResumeRun -and ($pmc.Customization.Head -cne $seed.headId -or $pmc.Customization.Voice -cne $seed.voiceId)) {
        throw 'The saved PMC does not have the requested face and voice.'
    }
    @{instance=$root; username=$userName; profileHash=$profileHash} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $runDir 'test-profile.json')
    $profileSave = Join-Path $runtime "user/profiles/$($testProfile.profileId).json"
    Copy-Item -LiteralPath $profileSave -Destination (Join-Path $runDir 'profile-before.json')
    Write-Host "Verified Standard USEC $userName and saved character data."
    if ($PrepareOnly) { return }
    if ($UseLauncher) {
        $launcher = Start-Process -FilePath $launcherExe -WorkingDirectory $runtime -PassThru
        Write-Host "Launcher PID $($launcher.Id). Select $userName and click Start Game."
        $deadline = [DateTime]::UtcNow.AddMinutes(10)
        do {
            $candidate = Get-Process -Name EscapeFromTarkov -ErrorAction SilentlyContinue | Where-Object Path -eq $gameExe | Select-Object -First 1
            if ($candidate) {
                $launch = Get-CimInstance Win32_Process -Filter "ProcessId = $($candidate.Id)"
                if ($launch.CommandLine -notmatch ('(?i)(?:^|[\s"])-token=' + [regex]::Escape($testProfile.profileId) + '(?=[\s"]|$)')) {
                    Write-Warning "The launcher started another profile. Quit EFT before selecting $userName."
                    $candidate.WaitForExit()
                } else { $game = $candidate }
            }
            if (!$game) { Start-Sleep -Seconds 2 }
            if ([DateTime]::UtcNow -ge $deadline) { throw 'Timed out waiting for the launcher to start EFT.' }
        } until ($game)
    } else {
        $start = [Diagnostics.ProcessStartInfo]::new($gameExe)
        $start.WorkingDirectory = $root
        $start.UseShellExecute = $false
        $start.RedirectStandardOutput = $true
        $start.RedirectStandardError = $true
        foreach ($arg in '-force-gfx-jobs','native',("-token="+$testProfile.profileId),("-config={'BackendUrl':'"+$backend+"','Version':'live','MatchingVersion':'live'}")) {
            $start.ArgumentList.Add($arg)
        }
        $game = [Diagnostics.Process]::Start($start)
        $stdout = $game.StandardOutput.ReadToEndAsync()
        $stderr = $game.StandardError.ReadToEndAsync()
    }
    $readyFile = Join-Path $runDir 'main-menu.ready'
    $stopFile = Join-Path $runDir 'stop.requested'
    $menuDeadline = $game.StartTime.ToUniversalTime().AddMinutes(3)
    Write-Host "Client PID $($game.Id). Verify the visible main menu by $($menuDeadline.ToString('HH:mm:ss')) UTC."
    Write-Host "When the menu is visible, create this marker: $readyFile"
    while (!(Test-Path -LiteralPath $readyFile -PathType Leaf)) {
        if (Test-Path -LiteralPath $stopFile -PathType Leaf) { throw 'Controller stopped the session before menu confirmation.' }
        if ($game.HasExited) { throw "EFT exited ($($game.ExitCode)) before reaching the main menu." }
        if ([DateTime]::UtcNow -ge $menuDeadline) {
            throw 'EFT did not reach the verified main menu within three minutes.'
        }
        Start-Sleep -Milliseconds 250
    }
    if ((Get-Item -LiteralPath $readyFile).CreationTimeUtc -gt $menuDeadline) {
        throw 'The main menu confirmation arrived after the three-minute deadline.'
    }
    Write-Host 'Main menu confirmed. Run the requested cases, then quit EFT.'
    while (!$game.WaitForExit(1000)) {
        if (Test-Path -LiteralPath $stopFile -PathType Leaf) {
            Write-Host 'Controller requested shutdown of this test session.'
            return
        }
    }
    Write-Host "Client exited ($($game.ExitCode))."
    if ($game.ExitCode -ne 0) { throw "EFT exited with code $($game.ExitCode)." }
} catch {
    $_.Exception.Message | Set-Content -LiteralPath (Join-Path $runDir 'runner-error.txt')
    throw
} finally {
    if ($http) { $http.Dispose() }
    if ($cert) { $cert.Dispose() }
    try {
        if ($game -and !$game.HasExited) {
            $null = $game.CloseMainWindow()
            if (!$game.WaitForExit(30000)) {
                Write-Warning "Closing this run's unresponsive client (PID $($game.Id))."
                $game.Kill()
                $game.WaitForExit()
            }
            Write-Host "Client exited ($($game.ExitCode))."
        }
        if ($launcher -and !$launcher.HasExited) {
            $null = $launcher.CloseMainWindow()
            if (!$launcher.WaitForExit(10000)) {
                Write-Host "The test launcher is still running after EFT exited. Closing PID $($launcher.Id)."
                $launcher.Kill()
                $launcher.WaitForExit()
            }
            Write-Host "Launcher exited ($($launcher.ExitCode))."
        }
        if ($server -and !$server.HasExited) {
            $signalArgs = @('-NoProfile','-File',('"' + $PSCommandPath + '"'),'-SPTPath',('"' + $root + '"'),'-SignalServer',$server.Id,'-StartTicks',$serverTicks)
            $signal = Start-Process -FilePath (Get-Process -Id $PID).Path -ArgumentList $signalArgs -Wait -PassThru -WindowStyle Hidden
            if ($signal.ExitCode -ne 0 -or !$server.WaitForExit(30000)) { throw "Check this run's server PID $($server.Id); graceful shutdown was not confirmed." }
            Write-Host "Server exited ($($server.ExitCode))."
        }
        if ($profileSave) {
            Copy-Item -LiteralPath $profileSave -Destination (Join-Path $runDir 'profile-after.json')
        }
    } catch {
        $_.Exception.Message | Add-Content -LiteralPath (Join-Path $runDir 'runner-error.txt')
        throw
    } finally {
        if ($server) { Export-RunLogs }
    }
}
