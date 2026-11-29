#Requires -Version 7.6
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$RunDirectory,
    [Parameter(Mandatory)][ValidatePattern('^[a-f0-9]{24}$')][string[]]$TemplateId,
    [ValidateRange(1, [int]::MaxValue)][int]$Quantity = 1
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'SptHttp.ps1')

$run = Get-Content -Raw -LiteralPath (Join-Path $RunDirectory 'test-profile.json') | ConvertFrom-Json
if ($run.username -cnotmatch '^LootQA[abcdefghjkmnpqrstuvwxyz]{8}$' -or $run.profileHash -notmatch '^[a-f0-9]{64}$') {
    throw 'Select the run folder of a seeded test PMC.'
}
$runtime = Join-Path $run.instance 'SPT_Runtime'
$config = Join-Path $runtime 'SPT_Data/configs'
$port = (Get-Content -Raw -LiteralPath (Join-Path $config 'http.json') | ConvertFrom-Json).port
$backend = "https://127.0.0.1:$port"
$chat = (Get-Content -Raw -LiteralPath (Join-Path $config 'core.json') | ConvertFrom-Json).features.chatbotFeatures
$commando = $chat.ids.commando
if (!$chat.commandoFeatures.giveCommandEnabled -or $commando -cnotmatch '^[a-f0-9]{24}$') {
    throw 'Commando gear delivery is unavailable in this SPT configuration.'
}

$cert = [Security.Cryptography.X509Certificates.X509Certificate2]::CreateFromPem(
    [IO.File]::ReadAllText((Join-Path $runtime 'user/certs/server.crt')))
$http = $null
try {
    $http = New-SptHttpClient $cert
    $account = (Invoke-SptApi 'launcher/v2/profile' @{username=$run.username}).Response
    if ($account.username -cne $run.username -or $account.edition -cne 'Standard' -or $account.profileId -cnotmatch '^[a-f0-9]{24}$') {
        throw 'The running server did not return the recorded Standard test account.'
    }
    $hash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($account.profileId)))
    if ($hash -ne $run.profileHash) { throw 'The running server returned a different test profile.' }
    $http.DefaultRequestHeaders.Add('Cookie', "PHPSESSID=$($account.profileId)")

    # Viewing the bot dialogue initializes the player's conversation on first use.
    $null = Get-GameResponse 'client/mail/dialog/view' @{dialogId=$commando; type=1; limit=1}
    $systemMail = @{dialogId='59e7125688a45068a6249071'} # SPT MailSendService's system sender
    $dialogs = Get-GameResponse 'client/mail/dialog/list' @{}
    $seen = [Collections.Generic.HashSet[string]]::new()
    if ($dialogs._id -contains $systemMail.dialogId) {
        $existing = Get-GameResponse 'client/mail/dialog/getAllAttachments' $systemMail
        foreach ($message in $existing.messages) { $null = $seen.Add($message._id) }
    }

    foreach ($tpl in $TemplateId) {
        $tpl = $tpl.ToLowerInvariant()
        $command = @{dialogId=$commando; type=1; text="spt give $tpl $Quantity"; replyTo=''}
        $null = Get-GameResponse 'client/mail/msg/send' $command
        $mail = Get-GameResponse 'client/mail/dialog/getAllAttachments' $systemMail
        $deliveries = @($mail.messages | Where-Object {
            $_.text -ceq "SPT GIVE DELIVERY: $tpl" -and !$seen.Contains($_._id)
        })
        if ($deliveries.Count -ne 1) { throw "Expected one new delivery of $tpl. Check system mail before retrying." }
        $items = $deliveries[0].items
        $received = 0L
        foreach ($item in $items.data) {
            if ($item.parentId -eq $items.stash -and $item._tpl -eq $tpl) {
                $received += $item.upd.StackObjectsCount ?? 1
            }
        }
        if ($received -ne $Quantity) { throw "Requested $Quantity of $tpl and found $received in the new attachment." }
        $null = $seen.Add($deliveries[0]._id)
        Write-Output "Delivered $Quantity x $tpl to $($run.username) in unclaimed system mail."
    }
} finally {
    if ($http) { $http.Dispose() }
    $cert.Dispose()
}
