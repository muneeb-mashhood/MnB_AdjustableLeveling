# Uploads a release zip to Nexus Mods as a new version of the mod's main file.
# Without -Upload it only checks everything and uploads nothing.
#
#   .\NexusUpload.ps1                 check only
#   .\NexusUpload.ps1 -Upload         upload the zip for the version in SubModule.xml
#
# The API key is read from the NEXUSMODS_API_KEY environment variable, or from .env in the repo root.
param(
    [string]$Zip,
    [string]$Version,
    [string]$Changelog,
    [string]$ModId = '13632226207547',
    [string]$ModFileId = '2734999',
    [string]$Name = 'AdjustableLeveling',
    [switch]$KeepExistingVersion,
    [switch]$Upload
)

$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
Add-Type -AssemblyName System.Net.Http

$api = 'https://api.nexusmods.com/v3'
$repo = Split-Path -Parent $PSScriptRoot

if (-not $Version) {
    $Version = (Select-Xml -Path (Join-Path (Join-Path $repo '_Module') 'SubModule.xml') -XPath '/Module/Version').Node.value
    $Version = $Version.TrimStart('v')
}
if (-not $Zip) { $Zip = Join-Path $PSScriptRoot "${Name}_v$Version.zip" }
if (-not (Test-Path $Zip)) { throw "Zip not found: $Zip" }

$key = $env:NEXUSMODS_API_KEY
if (-not $key) {
    $envFile = Join-Path $repo '.env'
    if (Test-Path $envFile) {
        $line = Get-Content $envFile | Where-Object { $_ -match '^\s*NEXUSMODS_API_KEY\s*=' } | Select-Object -First 1
        if ($line) { $key = ($line -replace '^\s*NEXUSMODS_API_KEY\s*=\s*', '').Trim().Trim('"').Trim("'") }
    }
}
if (-not $key) { throw 'NEXUSMODS_API_KEY is not set (environment variable or .env).' }

$headers = @{ apikey = $key; Accept = 'application/json' }

function Invoke-Nexus([string]$Method, [string]$Path, $Body) {
    $p = @{ Method = $Method; Uri = "$api$Path"; Headers = $headers }
    if ($null -ne $Body) {
        $p.Body = [Text.Encoding]::UTF8.GetBytes(($Body | ConvertTo-Json -Depth 5))
        $p.ContentType = 'application/json'
    }
    try { $r = Invoke-RestMethod @p }
    catch {
        $detail = if ($_.ErrorDetails) { $_.ErrorDetails.Message } else { '' }
        throw "$Method $Path failed: $($_.Exception.Message) $detail"
    }
    if ($null -ne $r -and $r.PSObject.Properties['data']) { return $r.data }
    return $r
}

$file = Get-Item $Zip
$bytes = [IO.File]::ReadAllBytes($file.FullName)
$md5 = [Security.Cryptography.MD5]::Create().ComputeHash($bytes)
$md5Hex = -join ($md5 | ForEach-Object { $_.ToString('x2') })

$modFile = (Invoke-Nexus GET "/mods/$ModId/files").mod_files | Where-Object { $_.id -eq $ModFileId }
if (-not $modFile) { throw "Mod file $ModFileId not found on mod $ModId." }

Write-Host "Zip:      $($file.FullName) ($($file.Length) bytes, md5 $md5Hex)"
Write-Host "Version:  $Version"
Write-Host "Target:   mod file '$($modFile.name)' ($ModFileId), $($modFile.versions_count) versions so far"

if (-not $Upload) {
    Write-Host 'Check only. Nothing was uploaded. Add -Upload to publish.'
    return
}

$created = Invoke-Nexus POST '/uploads' @{ size_bytes = $file.Length; filename = $file.Name; md5 = $md5Hex }

$client = New-Object System.Net.Http.HttpClient
$client.Timeout = [TimeSpan]::FromMinutes(10)
$content = New-Object System.Net.Http.ByteArrayContent(, $bytes)
$content.Headers.ContentMD5 = $md5
[void]$content.Headers.TryAddWithoutValidation('Content-Disposition', "attachment; filename=`"$($file.Name)`"")
$content.Headers.ContentType = New-Object System.Net.Http.Headers.MediaTypeHeaderValue('application/octet-stream')
$put = $client.PutAsync($created.presigned_url, $content).GetAwaiter().GetResult()
if (-not $put.IsSuccessStatusCode) {
    $reply = $put.Content.ReadAsStringAsync().GetAwaiter().GetResult()
    $code = if ($reply -match '<Code>([^<]+)</Code>') { $Matches[1] } else { $reply }
    throw "File transfer failed: $([int]$put.StatusCode) $code"
}
Write-Host 'File sent.'

[void](Invoke-Nexus POST "/uploads/$($created.id)/finalise")
$state = ''
for ($i = 0; $i -lt 60 -and $state -ne 'available'; $i++) {
    Start-Sleep -Seconds 2
    $state = (Invoke-Nexus GET "/uploads/$($created.id)").state
}
if ($state -ne 'available') { throw "Upload $($created.id) did not become available (state: $state)." }

$result = Invoke-Nexus POST "/mod-files/$ModFileId/versions" @{
    upload_id             = $created.id
    name                  = $Name
    version               = $Version
    file_category         = 'main'
    update_mod_version    = $true
    archive_existing_file = (-not $KeepExistingVersion)
}
Write-Host "Published version $Version (version id $($result.version.id))."

if ($Changelog) {
    [void](Invoke-Nexus POST "/mods/$ModId/changelogs" @{ version = $Version; changelog = $Changelog })
    Write-Host 'Changelog added.'
}
