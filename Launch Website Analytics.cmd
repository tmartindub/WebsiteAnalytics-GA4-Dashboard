@echo off
set "analyticsArchitecture=win-x64"
if "%PROCESSOR_ARCHITECTURE%"=="x86" if not defined PROCESSOR_ARCHITEW6432 set "analyticsArchitecture=win-x86"
start "" "%~dp0bin\Standalone\%analyticsArchitecture%\WebsiteAnalytics.exe"
