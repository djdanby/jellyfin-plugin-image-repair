# Adds / updates a version entry in manifest.json (Jellyfin plugin repository manifest).
# Jellyfin reads it from: https://raw.githubusercontent.com/djdanby/jellyfin-plugin-image-repair/main/manifest.json
param(
    [Parameter(Mandatory)] [string]$Version,
    [Parameter(Mandatory)] [string]$Zip,
    [Parameter(Mandatory)] [string]$Changelog,
    [string]$TargetAbi = '12.4.0.0',
    [string]$Repo = 'djdanby/jellyfin-plugin-image-repair'
)

$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$manifestPath = Join-Path $root 'manifest.json'
$zipName = Split-Path $Zip -Leaf

$entry = [ordered]@{
    version   = $Version
    changelog = $Changelog
    targetAbi = $TargetAbi
    sourceUrl = "https://github.com/$Repo/releases/download/v$Version/$zipName"
    checksum  = (Get-FileHash $Zip -Algorithm MD5).Hash.ToLower()
    timestamp = (Get-Date).ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ssZ')
}

# Keep older versions, replace the entry of this version, newest first.
$versions = @()
if (Test-Path $manifestPath) {
    $existing = @(Get-Content $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json)
    if ($existing.Count -gt 0 -and $existing[0].versions) {
        $versions = @($existing[0].versions | Where-Object { $_.version -ne $Version })
    }
}
$versions = @([pscustomobject]$entry) + $versions | Sort-Object { [version]$_.version } -Descending

$plugin = [ordered]@{
    guid        = '6f1d2c7a-3b8e-4f5a-9c21-7e4b0d9a1f63'
    name        = 'Image Repair'
    description = '[WORK IN PROGRESS - still in testing, please create a backup first] Image Repair scans all actors and crew members for missing or broken images - the grey tiles in "Cast & Crew" - and re-downloads them from your metadata providers. It can also restore the cast of movies and series that lost it. Live status page, nightly scheduled task, single-title repair with search, one-click database backup. Available in English, German, French, Spanish, Italian, Dutch, Polish and Portuguese.'
    overview    = '[Work in progress] Finds and repairs missing or broken cast & crew images.'
    owner       = 'RostigerSpieler'
    category    = 'Metadata'
    imageUrl    = "https://raw.githubusercontent.com/$Repo/main/logo.png"
    versions    = @($versions)
}

$json = ConvertTo-Json -InputObject @([pscustomobject]$plugin) -Depth 6
[System.IO.File]::WriteAllText($manifestPath, $json, (New-Object System.Text.UTF8Encoding $false))
Write-Output "manifest.json updated: $Version ($($entry.checksum))"
