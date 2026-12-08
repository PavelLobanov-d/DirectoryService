param(
    [string]$Version = "1.1.0",
    [string]$OutputPath = (Join-Path $PSScriptRoot "..\backend\nuget-packages")
)

$ErrorActionPreference = "Stop"

$outputDirectory = [IO.Path]::GetFullPath($OutputPath)
New-Item -ItemType Directory -Force -Path $outputDirectory | Out-Null

dotnet pack (Join-Path $PSScriptRoot "FileService.Contracts\FileService.Contracts.csproj") `
    -c Release `
    -p:Version=$Version `
    -p:PackageVersion=$Version `
    -o $outputDirectory `
    --nologo

dotnet pack (Join-Path $PSScriptRoot "FileService.Client\FileService.Client.csproj") `
    -c Release `
    -p:Version=$Version `
    -p:PackageVersion=$Version `
    -o $outputDirectory `
    --nologo

Write-Host "File Service packages $Version are in $outputDirectory"
