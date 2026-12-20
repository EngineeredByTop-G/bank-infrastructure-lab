@echo off
setlocal
cd /d "%~dp0"
dotnet "%~dp0FeedRecovery.dll" serve --port 0 --open
if errorlevel 1 pause
