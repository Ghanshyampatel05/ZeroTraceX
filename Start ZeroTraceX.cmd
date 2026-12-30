@echo off
rem Opens ZeroTraceX. If it is already open, this brings its cockpit back.
cd /d "%~dp0"
if not exist "dist\v2\ZeroTraceXSpatial.exe" (echo ZeroTraceX is not built yet. Run setup.ps1 first. & pause & exit /b 1)
tasklist /fi "imagename eq ZeroTraceX.exe" | find /i "ZeroTraceX.exe" >nul && "dist\app\zerotracex-cli.exe" quit >nul
start "" "dist\v2\ZeroTraceXSpatial.exe"
