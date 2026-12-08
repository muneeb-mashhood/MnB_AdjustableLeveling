$ErrorActionPreference = "Stop"

. "$PSScriptRoot\load-env.ps1"
Load-EnvFile (Join-Path $PSScriptRoot "..\.env")

if ($env:USE_MSBUILD -eq "1" -and $env:MSBUILD_PATH -and (Test-Path $env:MSBUILD_PATH)) {
  & $env:MSBUILD_PATH "AdjustableLeveling.sln" "/t:Restore" "/t:Build" "/p:Configuration=Release" "/p:Platform=x64" "/p:RuntimeIdentifier=win-x64" "/p:RuntimeIdentifiers=win-x64"
}
else {
  if ($env:USE_MSBUILD -eq "1" -and $env:MSBUILD_PATH) {
    Write-Warning "USE_MSBUILD=1 but MSBUILD_PATH is invalid ('$env:MSBUILD_PATH'); falling back to dotnet build."
  }
  elseif ($env:MSBUILD_PATH) {
    Write-Host "MSBUILD_PATH is set but dotnet build is preferred for SDK-style projects. Set USE_MSBUILD=1 to force MSBuild."
  }

  & dotnet restore "AdjustableLeveling.sln"
  if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
  }

  & dotnet build "AdjustableLeveling.sln" -c Release -p:Platform=x64
}
if ($LASTEXITCODE -ne 0) {
  exit $LASTEXITCODE
}

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot "..")
$modRoot = if ($env:MOD_ROOT) { $env:MOD_ROOT } elseif ($env:GAME_MODULE_DIR) { $env:GAME_MODULE_DIR } else { Join-Path $repoRoot "_deploy\AdjustableLeveling" }
$binDest = Join-Path $modRoot "bin\Win64_Shipping_Client"
Write-Host "Deploy target: $modRoot"
New-Item -ItemType Directory -Force -Path $binDest, (Join-Path $modRoot "ModuleData") | Out-Null
Copy-Item ".\_Module\SubModule.xml" -Destination (Join-Path $modRoot "SubModule.xml") -Force
Copy-Item ".\_Module\ModuleData\*" -Destination (Join-Path $modRoot "ModuleData") -Recurse -Force

function Test-FileLocked {
  param([string]$Path)
  if (-not (Test-Path $Path)) {
    return $false
  }

  try {
    $stream = [System.IO.File]::Open($Path, [System.IO.FileMode]::Open, [System.IO.FileAccess]::ReadWrite, [System.IO.FileShare]::None)
    $stream.Close()
    return $false
  }
  catch {
    return $true
  }
}

$sourceRoot = @(
  ".\bin\x64\Release",
  ".\bin\Release"
) | Where-Object { Test-Path $_ } | Select-Object -First 1

if (-not $sourceRoot) {
  Write-Error "Could not find release output folder. Checked: .\\bin\\x64\\Release and .\\bin\\Release"
  exit 1
}

Write-Host "Deploy source: $sourceRoot"

$sourceDlls = Get-ChildItem $sourceRoot -File -Filter "AdjustableLeveling.dll"
$sourcePdbs = Get-ChildItem $sourceRoot -File -Filter "AdjustableLeveling.pdb"
$sourceFiles = @(@($sourceDlls) + @($sourcePdbs) | Sort-Object -Property FullName -Unique)

if ($sourceFiles.Count -eq 0) {
  Write-Warning "No DLL/PDB files found under $sourceRoot"
}

$skipCopy = $false
foreach ($file in $sourceFiles) {
  $dest = Join-Path $binDest $file.Name
  if (Test-FileLocked $dest) {
    Write-Warning "Deploy skipped for locked file: $dest"
    $skipCopy = $true
    continue
  }

  Copy-Item $file.FullName -Destination $dest -Force
}

Write-Host "Copied files: $($sourceFiles.Count)"

if ($skipCopy) {
  Write-Warning "Close Bannerlord and re-run the task to copy DLL/PDB files."
}
