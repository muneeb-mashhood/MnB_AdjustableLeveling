$ErrorActionPreference = "Stop"

. "$PSScriptRoot\load-env.ps1"
Load-EnvFile (Join-Path $PSScriptRoot "..\.env")

if ($env:USE_MSBUILD -eq "1" -and $env:MSBUILD_PATH -and (Test-Path $env:MSBUILD_PATH)) {
  & $env:MSBUILD_PATH "AdjustableLeveling.sln" "/t:Restore" "/t:Build" "/p:Configuration=Debug" "/p:Platform=x64" "/p:RuntimeIdentifier=win-x64" "/p:RuntimeIdentifiers=win-x64"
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

  & dotnet build "AdjustableLeveling.sln" -c Debug -p:Platform=x64
}
if ($LASTEXITCODE -ne 0) {
  exit $LASTEXITCODE
}
