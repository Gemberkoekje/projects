@echo off
rem Double-click this on the second PC to undo setup.cmd. Windows asks for administrator rights.
set "here=%~dp0"
powershell -NoProfile -Command "Start-Process powershell -Verb RunAs -ArgumentList ('-NoProfile -ExecutionPolicy Bypass -File \"{0}setup-second-pc.ps1\" -Remove' -f $env:here)"
if errorlevel 1 pause
