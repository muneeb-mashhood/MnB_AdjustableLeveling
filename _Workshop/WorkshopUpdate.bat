@echo off
setlocal

call "%~dp0load-env.bat"
set "TOOL=%GAME_DIR%\bin\Win64_Shipping_Client\TaleWorlds.MountAndBlade.SteamWorkshop.exe"
set "XML_TEMPLATE=%~dp0WorkshopUpdate.xml"

if defined GAME_MODULE_DIR (
	set "MODULE_FOLDER=%GAME_MODULE_DIR%"
) else if defined MOD_ROOT (
	set "MODULE_FOLDER=%MOD_ROOT%"
) else (
	echo Missing module path. Set GAME_MODULE_DIR or MOD_ROOT in .env
	pause
	exit /b 1
)

set "XML_TEMP=%TEMP%\AdjustableLeveling.WorkshopUpdate.generated.xml"

if not exist "%TOOL%" (
	echo Steam Workshop tool not found:
	echo %TOOL%
	pause
	exit /b 1
)

if not exist "%XML_TEMPLATE%" (
	echo Workshop XML not found:
	echo %XML_TEMPLATE%
	pause
	exit /b 1
)

powershell -NoProfile -ExecutionPolicy Bypass -Command "$module=[System.Security.SecurityElement]::Escape($env:MODULE_FOLDER); (Get-Content -Raw $env:XML_TEMPLATE).Replace('__MODULE_FOLDER__',$module) | Set-Content -Encoding UTF8 $env:XML_TEMP"

if not exist "%XML_TEMP%" (
	echo Failed to generate workshop XML:
	echo %XML_TEMP%
	pause
	exit /b 1
)

"%TOOL%" "%XML_TEMP%"
del "%XML_TEMP%" >nul 2>nul
pause