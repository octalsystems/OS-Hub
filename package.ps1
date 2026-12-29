# Builds Release and zips the Hub with the Octal Systems plugins deployed on this PC:
#   dist\OS-Hub-v<version>.zip  ->  OS-Hub\ (OS-Hub.exe, README.md, 0Harmony-LICENSE.txt, Plugins\<name>\...)
# Only each plugin's DLLs and plugin.json go in: a .pdb holds this PC's paths, other files are your own settings.
param([string]$Version = "0.1.0", [string]$Plugins = (Join-Path $env:USERPROFILE "SE2Plugins"))
$ErrorActionPreference = "Stop"
$repo = $PSScriptRoot

dotnet build $repo -c Release --nologo -v q "-p:Version=$Version"
if ($LASTEXITCODE -ne 0) { throw "Release build failed" }

$dist = Join-Path $repo "dist"
$stage = Join-Path $dist "stage"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
$root = Join-Path $stage "OS-Hub"
New-Item -ItemType Directory -Force $root | Out-Null
Copy-Item (Join-Path $repo "bin\Release\OS-Hub.exe"), (Join-Path $repo "bin\Release\OS-Hub.exe.config"), (Join-Path $repo "README.md") $root
# Harmony is MIT: its licence text must travel with 0Harmony.dll.
Copy-Item (Join-Path $repo "0Harmony-LICENSE.txt") $root

$names = Get-ChildItem $Plugins -Directory -Filter "OS-*" | Where-Object { Test-Path (Join-Path $_.FullName "$($_.Name).dll") }
if (-not $names) { throw "No OS- plugins in $Plugins" }
foreach ($p in $names) {
    $to = Join-Path $root "Plugins\$($p.Name)"
    New-Item -ItemType Directory -Force $to | Out-Null
    Copy-Item (Join-Path $p.FullName "*.dll") $to
    Copy-Item (Join-Path $p.FullName "plugin.json") $to
}

$zip = Join-Path $dist "OS-Hub-v$Version.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::Open($zip, 'Create')
try {
    foreach ($f in Get-ChildItem $stage -Recurse -File) {
        # Forward slashes: Windows PowerShell's own zipping writes backslashes, which other unzip tools misread.
        $entry = $f.FullName.Substring($stage.Length + 1).Replace('\', '/')
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $f.FullName, $entry) | Out-Null
    }
} finally { $archive.Dispose() }
Remove-Item $stage -Recurse -Force
Write-Host "Package created: $zip ($($names.Name -join ', '))"
