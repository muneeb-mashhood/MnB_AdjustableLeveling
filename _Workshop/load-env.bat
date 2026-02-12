@echo off
set "ENV_FILE=%~dp0..\.env"
if exist "%ENV_FILE%" (
  for /f "usebackq eol=# delims=" %%A in ("%ENV_FILE%") do (
    if not "%%A"=="" set "%%A"
  )
)