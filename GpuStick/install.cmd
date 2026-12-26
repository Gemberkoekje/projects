@echo off
rem Double-click to build GPU Stick, put it in %USERPROFILE%\.gpustick\app and start it (see install.ps1).
rem Run it again to update.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0install.ps1"
if errorlevel 1 pause
