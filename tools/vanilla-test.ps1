# Turns the Mods folder into a near-vanilla one for testing and screenshots, and puts it
# back exactly as it was afterwards.
#
#   .\vanilla-test.ps1 -On     disables every mod except the keep-list
#   .\vanilla-test.ps1 -Off    restores exactly what -On disabled
#
# Nothing is ever deleted. Every mod it touches is renamed to .vanilla-off and recorded in
# a manifest, so -Off can put back precisely those files and leave alone the ones that were
# already disabled before.

param(
    [switch]$On,
    [switch]$Off,
    [string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Schedule I',
    # Mods that stay enabled. Add S1API here if you are testing a mod that needs it.
    [string[]]$Keep = @('SmartChemist.dll')
)

$modsDir = Join-Path $GameDir 'Mods'
$manifest = Join-Path $GameDir 'Mods\vanilla-test-manifest.txt'
$suffix = '.vanilla-off'

if (-not (Test-Path $modsDir)) { Write-Error "No Mods folder at $modsDir"; exit 1 }
if ($On -eq $Off) { Write-Error 'Pass exactly one of -On or -Off.'; exit 1 }

# A running game holds its DLLs open, and a half-renamed Mods folder is worse than none.
$running = Get-Process -Name 'Schedule I' -ErrorAction SilentlyContinue
if ($running) { Write-Error 'Close the game first -- it holds the mod files open.'; exit 1 }

if ($On) {
    if (Test-Path $manifest) {
        Write-Error "A manifest already exists. Run -Off first, or delete $manifest by hand."
        exit 1
    }

    $moved = @()
    Get-ChildItem $modsDir -Filter *.dll -File | ForEach-Object {
        if ($Keep -contains $_.Name) { return }
        $target = "$($_.FullName)$suffix"
        Move-Item $_.FullName $target
        $moved += $_.Name
    }

    $moved | Set-Content $manifest -Encoding UTF8
    Write-Output "Disabled $($moved.Count) mod(s). Kept: $($Keep -join ', ')"
    Write-Output "Manifest: $manifest"
    Write-Output ''
    Write-Output 'Start a NEW save. Loading a modded save without its mods can lose items.'
}

if ($Off) {
    if (-not (Test-Path $manifest)) { Write-Error "No manifest at $manifest -- nothing to restore."; exit 1 }

    $restored = 0
    $missing = @()

    Get-Content $manifest | Where-Object { $_ -ne '' } | ForEach-Object {
        $source = Join-Path $modsDir "$_$suffix"
        if (Test-Path $source) {
            Move-Item $source (Join-Path $modsDir $_)
            $restored++
        } else {
            $missing += $_
        }
    }

    Remove-Item $manifest
    Write-Output "Restored $restored mod(s)."
    if ($missing.Count -gt 0) {
        Write-Warning "Could not find: $($missing -join ', ') -- check the Mods folder by hand."
    }
}
