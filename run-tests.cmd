@echo off
cd /d "%~dp0"
echo Running tests...
dotnet test WCF_Core_Project.slnx
echo.
pause
