$ErrorActionPreference = "Stop"

. "$PSScriptRoot\load-env.ps1"
Load-EnvFile (Join-Path $PSScriptRoot "..\.env")

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot "..")
if (-not $env:GAME_DIR) {
  throw "GAME_DIR is not set. Add GAME_DIR to .env before running this script."
}
$gameDir = $env:GAME_DIR
$clientDir = Join-Path $gameDir "bin\Win64_Shipping_Client"
$outputRoot = Join-Path $repoRoot "_analysis\ilspy\latest"
$ilspy = if ($env:ILSPYCMD_PATH) { $env:ILSPYCMD_PATH } else { "ilspycmd" }

if (-not (Test-Path $clientDir)) {
  throw "Bannerlord client directory not found: $clientDir"
}

$dllNames = @(
  "TaleWorlds.CampaignSystem.dll",
  "TaleWorlds.Core.dll",
  "TaleWorlds.MountAndBlade.dll",
  "TaleWorlds.CampaignSystem.ViewModelCollection.dll",
  "Sandbox.dll",
  "SandBoxCore.dll"
)

$foundAssemblies = @()
foreach ($dll in $dllNames) {
  $path = Join-Path $clientDir $dll
  if (Test-Path $path) {
    $foundAssemblies += $path
  }
}

if ($foundAssemblies.Count -eq 0) {
  throw "No target Bannerlord assemblies were found in: $clientDir"
}

New-Item -ItemType Directory -Force -Path $outputRoot | Out-Null

foreach ($assemblyPath in $foundAssemblies) {
  $assemblyName = [System.IO.Path]::GetFileNameWithoutExtension($assemblyPath)
  $assemblyOut = Join-Path $outputRoot $assemblyName
  New-Item -ItemType Directory -Force -Path $assemblyOut | Out-Null

  Write-Host "Decompiling $assemblyName ..."
  & $ilspy -p --nested-directories --disable-updatecheck -o $assemblyOut -r $clientDir $assemblyPath
  if ($LASTEXITCODE -ne 0) {
    throw "ilspycmd failed for $assemblyName"
  }
}

$targetMethodsPattern = "AddSkillXp|GainRawXp|AddXpToTroopAtIndex|CanTroopGainXp|AddResearchPoints|GetPartResearchGainForSmithingItem"
$summaryPath = Join-Path $outputRoot "method-hits.txt"

$hits = Select-String -Path (Join-Path $outputRoot "**\*.cs") -Pattern $targetMethodsPattern -CaseSensitive:$false | ForEach-Object {
  "{0}:{1}: {2}" -f $_.Path, $_.LineNumber, $_.Line.Trim()
}

if ($hits) {
  $hits | Set-Content -Path $summaryPath -Encoding UTF8
  Write-Host "Method hit summary written to: $summaryPath"
}
else {
  "No target method names found." | Set-Content -Path $summaryPath -Encoding UTF8
  Write-Warning "No target method names found in decompiled output."
}

Write-Host "Done. Decompile output: $outputRoot"
