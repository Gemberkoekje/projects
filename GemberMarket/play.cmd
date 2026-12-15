@echo off
rem Double-click to build and start GemberMarket Logistics (see play.ps1 for the options).
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0play.ps1" %*
if errorlevel 1 pause
