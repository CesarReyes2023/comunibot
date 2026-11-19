@echo off
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0backend\scripts\Start-LocalPanel.ps1" -OpenBrowser
if errorlevel 1 pause
