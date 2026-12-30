# Builds the development-only diagnostics into dist-development\, never into dist\. See README.md in this folder.
$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent

if (-not (Test-Path "$env:AUTOCAD_ROOT\AcDbMgd.dll") -or -not (Test-Path "$env:CIVIL3D_ROOT\AeccDbMgd.dll")) {
    throw 'Set AUTOCAD_ROOT and CIVIL3D_ROOT to a local installation first.'
}

$manifest = Get-Content (Join-Path $PSScriptRoot 'pkg.json') -Raw | ConvertFrom-Json
$target = Join-Path $root "dist-development\$($manifest.name)"
if (Test-Path $target) { Remove-Item $target -Recurse -Force }

dotnet build (Join-Path $PSScriptRoot 'CivilDynamoTools.Development.csproj') -c Release -v q -nologo --no-incremental
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

New-Item -ItemType Directory -Force (Join-Path $target 'bin'), (Join-Path $target 'dyf'), (Join-Path $target 'extra') | Out-Null
Copy-Item (Join-Path $PSScriptRoot 'pkg.json') $target
Copy-Item (Join-Path $PSScriptRoot 'bin\Release\CivilDynamoTools.Development.dll') (Join-Path $target 'bin')

Write-Host "DEVELOPMENT-ONLY package assembled at: $target"
