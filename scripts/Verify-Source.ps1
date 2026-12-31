$ErrorActionPreference = 'Stop'

$project = Join-Path $PSScriptRoot '..\tests\Itachi.Tests\Itachi.Tests.csproj'
$project = [IO.Path]::GetFullPath($project)

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw '.NET SDK was not found. Install the .NET 10 SDK, reopen PowerShell, and run this script again.'
}

Write-Host 'Running ZeroTraceX / ITACHI unit tests...' -ForegroundColor Cyan
dotnet test $project --configuration Release
if ($LASTEXITCODE -ne 0) { throw "dotnet test failed with exit code $LASTEXITCODE" }
Write-Host 'Unit tests completed successfully.' -ForegroundColor Green
