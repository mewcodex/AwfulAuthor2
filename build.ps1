param(
    [string]$GameDir = $env:STS2_GAME_DIR,
    [string]$RitsuLibDir = $env:STS2_RITSULIB_DIR,
    [string]$Godot = 'godot'
)

$ErrorActionPreference = 'Stop'
if (!$GameDir) { throw 'Set STS2_GAME_DIR or pass -GameDir with the STS2 installation directory.' }
$GameDir = (Resolve-Path -LiteralPath $GameDir).Path
if (!$RitsuLibDir) { $RitsuLibDir = Join-Path $GameDir '../../workshop/content/2868840/3747602295' }
if (!(Test-Path -LiteralPath (Join-Path $RitsuLibDir 'RitsuLib.References.props'))) {
    throw 'Subscribe to RitsuLib on Steam Workshop or pass -RitsuLibDir with the complete RitsuLib bundle.'
}
$RitsuLibDir = (Resolve-Path -LiteralPath $RitsuLibDir).Path
$release = Get-Content -LiteralPath (Join-Path $GameDir 'release_info.json') -Raw | ConvertFrom-Json
if ($release.version -ne 'v0.114.0') { throw "Expected STS2 v0.114.0. Found $($release.version)." }

$assetProject = Join-Path $PSScriptRoot 'assets'
foreach ($asset in 'AwfulAuthor2/art/cards/Strika.png', 'AwfulAuthor2/art/cards/OriginalRecycle_p.png', 'AwfulAuthor2/art/powers/Mantra32.png') {
    if (!(Test-Path -LiteralPath (Join-Path $assetProject $asset))) {
        throw 'Import the STS1 artwork and audio from both JARs using tools/import_original_art.py before building.'
    }
}

dotnet build (Join-Path $PSScriptRoot 'AwfulAuthor2.csproj') -c Release "-p:GameDir=$GameDir" "-p:RitsuLibDir=$RitsuLibDir"
if ($LASTEXITCODE) { throw 'C# build failed' }

$dist = Join-Path $PSScriptRoot 'dist/AwfulAuthor2'
New-Item -ItemType Directory -Path $dist -Force | Out-Null
& $Godot --headless --path $assetProject --editor --import
if ($LASTEXITCODE) { throw 'Godot asset import failed' }
& $Godot --headless --path $assetProject --export-pack Mod (Join-Path $dist 'AwfulAuthor2.pck')
if ($LASTEXITCODE) { throw 'PCK build failed' }

Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'AwfulAuthor2.json'), (Join-Path $PSScriptRoot 'bin/Release/net9.0/AwfulAuthor2.dll') -Destination $dist
Get-ChildItem -LiteralPath $dist | Select-Object Name, Length
