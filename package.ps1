# Release packaging for a Schedule I MelonLoader mod.
#
# Vortex reads the archive layout literally: a bare dll lands in the game root
# and nothing loads, so the zip has to carry the Mods\ folder itself.
#
#   pwsh -File package.ps1

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$name = 'SmartChemist'

dotnet build -c Release "$root\$name.csproj"

$dll = "$root\bin\Release\net6.0\$name.dll"
if (-not (Test-Path $dll)) { throw "no build output at $dll" }

# Version comes from the MelonInfo attribute, so the archive name can never drift
# from what the game reports -- and from what the Nexus page must say, since the
# update check compares those two as plain text.
$src = Get-Content "$root\Main.cs" -Raw
if ($src -notmatch 'MelonInfo\(.*?,\s*"[^"]*",\s*"([0-9][^"]*)"') { throw "no version in MelonInfo" }
$version = $Matches[1]

$stage = "$root\bin\package"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory "$stage\Mods" | Out-Null
Copy-Item $dll "$stage\Mods\"

$zip = "$root\bin\$name-$version.zip"
if (Test-Path $zip) { Remove-Item $zip }
Compress-Archive -Path "$stage\Mods" -DestinationPath $zip

Write-Output "packaged $zip"
