# Builds the plugin and creates dist\Image Repair_<version>\ + a zip, ready to copy into Jellyfin's plugins folder.
param(
    [string]$Version = '1.8.0.0',
    [string]$TargetAbi = '12.4.0.0',
    # What is new in this version (shown in Jellyfin's plugin catalog).
    [string]$VersionChangelog = 'New list "Repaired in the last run" with all repaired people (green "Repaired", previous problem on hover), kept until the next run repairs something. Limit text now says "up to" people per run. All 8 languages.'
)

$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$dist = Join-Path $root 'dist'
$name = "Image Repair_$Version"
$folder = Join-Path $dist $name

dotnet build (Join-Path $root 'Jellyfin.Plugin.ImageRepair.csproj') -c Release -p:AssemblyVersion=$Version -p:FileVersion=$Version
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }

if (Test-Path $folder) { Remove-Item $folder -Recurse -Force -Confirm:$false }
New-Item -ItemType Directory -Force $folder | Out-Null

Copy-Item (Join-Path $root 'bin\Release\net10.0\Jellyfin.Plugin.ImageRepair.dll') $folder
Copy-Item (Join-Path $root 'logo.png') $folder

$meta = [ordered]@{
    category    = 'Metadata'
    changelog   = '1.8: List of people repaired in the last run; up-to wording for the per-run limit. 1.7: One-click database backup. 1.6.1: Larger red limit hint, more spacing. 1.6: Notice about the per-run repair limit and remaining people. 1.5.1: Shorter, colour-coded open-issue texts. 1.5: Clearer text for people without image (no image found in any online database, next try date). 1.4: "Repair a single title" now searches your library while typing (poster, year, movie/series) - no item ID needed. 1.3: Multilingual - settings page and scheduled tasks in English, German, French, Spanish, Italian, Dutch, Polish and Portuguese (follows the Jellyfin language). 1.2: "Restore missing cast & images" re-fetches the cast of movies and series that lost it; scan shows titles without cast. 1.1: Settings page shows the storage locations (cast & crew image folder, metadata, data, plugins) for Windows and Docker. 1.0: Scan & repair of missing or broken cast and crew images, live status page, scheduled task.'
    description = 'Image Repair scans all actors and crew members for missing or broken images - the grey tiles in "Cast & Crew" - and re-downloads them from your metadata providers. Includes a live status page with scan progress, found and fixed images, a nightly scheduled task and a one-click repair for single titles. Available in English, German, French, Spanish, Italian, Dutch, Polish and Portuguese.'
    guid        = '6f1d2c7a-3b8e-4f5a-9c21-7e4b0d9a1f63'
    name        = 'Image Repair'
    overview    = 'Finds and repairs missing or broken cast & crew images.'
    owner       = 'RostigerSpieler'
    targetAbi   = $TargetAbi
    timestamp   = (Get-Date).ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ss.fffffffZ')
    version     = $Version
    status      = 'Active'
    autoUpdate  = $false
    imagePath   = 'logo.png'
    assemblies  = @()
}
$json = $meta | ConvertTo-Json -Depth 3
[System.IO.File]::WriteAllText((Join-Path $folder 'meta.json'), $json, (New-Object System.Text.UTF8Encoding $false))

$zip = Join-Path $dist "image-repair_$Version.zip"
if (Test-Path $zip) { Remove-Item $zip -Force -Confirm:$false }
Compress-Archive -Path (Join-Path $folder '*') -DestinationPath $zip

$md5 = (Get-FileHash $zip -Algorithm MD5).Hash.ToLower()
Write-Output "Plugin folder: $folder"
Write-Output "Zip:           $zip (md5 $md5)"

# Plugin repository manifest (the zip must then be uploaded as release v<Version>).
& (Join-Path $PSScriptRoot 'update-manifest.ps1') -Version $Version -Zip $zip -Changelog $VersionChangelog -TargetAbi $TargetAbi
