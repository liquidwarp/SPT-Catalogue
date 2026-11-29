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
