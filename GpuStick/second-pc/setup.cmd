@echo off
rem Double-click this on the second PC. It lets the PC with GPU Stick run tests here (see setup-second-pc.ps1).
rem Windows asks for administrator rights. remove.cmd undoes it.
set "here=%~dp0"
if not exist "%here%setup-second-pc.ps1" (
    echo Extract all files from the zip file first, and run setup.cmd from that folder.
    pause
    exit /b 1
)
powershell -NoProfile -Command "Start-Process powershell -Verb RunAs -ArgumentList ('-NoProfile -ExecutionPolicy Bypass -File \"{0}setup-second-pc.ps1\"' -f $env:here)"
if errorlevel 1 pause
