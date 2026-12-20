@echo off
setlocal
cd /d "%~dp0"
dotnet "%~dp0ChangeLab.dll" serve --port 0 --open
if errorlevel 1 pause
