# Builds Release and assembles a ready-to-load Dynamo package folder under dist\.
# Load it by adding dist\ (or a copy of the package folder's parent) to Dynamo's
# Preferences > Package Settings > Node and Package Paths.
# Development-only diagnostics are never included. They have their own script and output folder, see
# development\CivilDynamoTools.Development\README.md.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent

$manifest = Get-Content (Join-Path $PSScriptRoot 'pkg.json') -Raw | ConvertFrom-Json
$target = Join-Path $root "dist\$($manifest.name)"

# Removed before building, so that a failed build leaves no package rather than an old one.
if (Test-Path $target) { Remove-Item $target -Recurse -Force }

dotnet build (Join-Path $root 'src\CivilDynamoTools.Diagnostics\CivilDynamoTools.Diagnostics.csproj') -c Release -v q -nologo --no-incremental
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

New-Item -ItemType Directory -Force (Join-Path $target 'bin'), (Join-Path $target 'dyf'), (Join-Path $target 'extra') | Out-Null

Copy-Item (Join-Path $PSScriptRoot 'pkg.json') $target
$bin = Join-Path $root 'src\CivilDynamoTools.Diagnostics\bin\Release'
# Only the node library is listed in pkg.json node_libraries; the geometry DLL ships as a dependency.
foreach ($dll in 'CivilDynamoTools.Diagnostics.dll', 'CivilDynamoTools.Diagnostics.Geometry.dll') {
    Copy-Item (Join-Path $bin $dll) (Join-Path $target 'bin')
}

# Type and namespace names are stored in a DLL as plain text, so a search is enough to find experimental code.
foreach ($dll in Get-ChildItem $target -Recurse -Filter *.dll) {
    $content = [Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($dll.FullName))
    if ($content.Contains('CivilDynamoTools.Development') -or $content.Contains('AnnotationProbe')) {
        Remove-Item $target -Recurse -Force
        throw "$($dll.Name) contains development-only diagnostics. The package was deleted."
    }
}

Write-Host "Package assembled at: $target"
