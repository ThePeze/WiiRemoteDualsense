@echo off
setlocal
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install-And-Run.ps1"
if errorlevel 1 (
  echo.
  echo Setup did not finish. Follow the message above, then double-click this file again.
  pause
)
endlocal
