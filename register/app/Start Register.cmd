@echo off
setlocal
cd /d "%~dp0"
dotnet "%~dp0Register.dll" serve --port 0 --open
if errorlevel 1 pause
