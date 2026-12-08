@echo off
if not exist "%~dp0TimeScheduleMaintenanceGui.ps1" (
    echo Missing TimeScheduleMaintenanceGui.ps1. Extract all files together.
    pause
    exit /b 1
)
start "" "%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -STA -ExecutionPolicy Bypass -WindowStyle Hidden -File "%~dp0TimeScheduleMaintenanceGui.ps1"
