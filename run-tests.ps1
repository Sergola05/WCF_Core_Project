Set-Location $PSScriptRoot
Write-Host "Running tests..." -ForegroundColor Cyan
dotnet test WCF_Core_Project.slnx
Read-Host "Press Enter to close"
