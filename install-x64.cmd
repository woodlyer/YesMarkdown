@echo off
setlocal

net session >nul 2>&1
if %errorlevel% neq 0 (
    echo Requesting Administrator privileges...
    powershell -NoProfile -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
    exit /b
)

set "SRC=%~dp0Release\YesMarkdown-x64"
set "DST=C:\Program Files\Notepad++\plugins\YesMarkdown"

if not exist "%SRC%\YesMarkdown.dll" (
    echo [ERROR] Cannot find "%SRC%\YesMarkdown.dll"
    pause
    exit /b 1
)

echo Installing YesMarkdown (x64) to "%DST%" ...
powershell -NoProfile -ExecutionPolicy Bypass -Command "if (Test-Path 'C:\Program Files\Notepad++\plugins\NppMarkdown') { Remove-Item -LiteralPath 'C:\Program Files\Notepad++\plugins\NppMarkdown' -Recurse -Force }; if (Test-Path '%DST%') { Remove-Item -LiteralPath '%DST%' -Recurse -Force }; New-Item -ItemType Directory -Force -Path '%DST%' | Out-Null; Copy-Item -Path '%SRC%\*' -Destination '%DST%' -Recurse -Force"

if %errorlevel% neq 0 (
    echo [ERROR] Install failed. Make sure Notepad++ is closed and try again.
    pause
    exit /b 1
)

echo.
echo [OK] YesMarkdown installed successfully! Please restart Notepad++.
pause
