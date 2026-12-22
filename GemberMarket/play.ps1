<#
.SYNOPSIS
    Builds GemberMarket Logistics and starts it: the planning view on a scenario, or the 3D world.

.DESCRIPTION
    Finds Godot (the .NET build of the version game/GemberMarket.Godot.csproj names), builds the game,
    brings Godot's import of the assets up to date (a pull that adds models needs it, or the game
    fails to load them), then starts the game in its own window.

    Godot is looked for in -Godot, the GODOT environment variable, the PATH, Downloads, Program Files
    and %LOCALAPPDATA%\Programs. Another version is refused: its import rewrites the project file's
    Godot version.

.PARAMETER Scenario
    The scenario to plan, from game/content/scenarios. Default: baseline.

.PARAMETER Seed
    The world seed; the same seed and the same plan give the same days. Default: 1.

.PARAMETER World
    Opens the 3D world instead of the planning view. Its buttons switch between a village, a town, a city,
    the places on the tour and the country between them.

.PARAMETER Size
    The place the 3D world opens with: village, town, city, noordijk, outlet, zeeduin, gembermond or hogedijk,
    or a stretch of the country between them: old-river, wood, motorway, bulb-fields, dunes, level-crossing
    or big-river.
    Opens the world by itself. Default: town.

.PARAMETER Film
    Plays a film in the 3D world, from game/world/films: centrum-delivery is a van's delivery in the town, and
    noordijk-delivery and so on are those in the other places; wood-drive and so on are drives through the
    country. Opens the world by itself.

.PARAMETER Godot
    The Godot executable (or the folder it is in), when it isn't found by itself.

.EXAMPLE
    .\play.ps1

.EXAMPLE
    .\play.ps1 -Seed 2

.EXAMPLE
    .\play.ps1 -World

.EXAMPLE
    .\play.ps1 -Size city

.EXAMPLE
    .\play.ps1 -Film centrum-delivery
#>
[CmdletBinding()]
param(
    [string]$Scenario = 'baseline',
    [uint64]$Seed = 1,
    [switch]$World,
    [ValidateSet('', 'village', 'town', 'city', 'noordijk', 'outlet', 'zeeduin', 'gembermond', 'hogedijk',
        'old-river', 'wood', 'motorway', 'bulb-fields', 'dunes', 'level-crossing', 'big-river')]
    [string]$Size = '',
    [string]$Film = '',
    [string]$Godot = $env:GODOT
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$game = Join-Path $root 'game'
$project = Join-Path $game 'GemberMarket.Godot.csproj'

function Get-GodotVersion([string]$exe) {
    # The GUI build prints nothing to a console; its _console twin does.
    $console = $exe -replace '\.exe$', '_console.exe'
    if (-not (Test-Path -LiteralPath $console)) { $console = $exe }
    try { return ((& $console --version) | Out-String).Trim() } catch { return '' }
}

function Find-Godot([string]$version, [string]$hint) {
    $candidates = New-Object System.Collections.Generic.List[string]
    if ($hint) {
        if (Test-Path -LiteralPath $hint -PathType Container) {
            Get-ChildItem -LiteralPath $hint -Filter 'Godot*.exe' -Recurse -Depth 2 -ErrorAction SilentlyContinue |
                Where-Object { $_.Name -notlike '*_console.exe' } | ForEach-Object { $candidates.Add($_.FullName) }
        } elseif (Test-Path -LiteralPath $hint) {
            $candidates.Add((Resolve-Path -LiteralPath $hint).Path)
        } else {
            throw "GODOT or -Godot points at '$hint', which doesn't exist."
        }
    }

    foreach ($name in 'godot', 'godot4', 'godot-mono') {
        Get-Command $name -CommandType Application -ErrorAction SilentlyContinue |
            ForEach-Object { $candidates.Add($_.Source) }
    }

    $folders = @(
        (Join-Path $env:USERPROFILE 'Downloads'),
        (Join-Path $env:ProgramFiles 'Godot'),
        (Join-Path $env:LOCALAPPDATA 'Programs')
    )
    foreach ($folder in $folders) {
        if (-not (Test-Path -LiteralPath $folder)) { continue }
        Get-ChildItem -LiteralPath $folder -Filter "Godot_v$version-stable_mono_win64*.exe" -Recurse -Depth 3 -ErrorAction SilentlyContinue |
            Where-Object { $_.Name -notlike '*_console.exe' } | ForEach-Object { $candidates.Add($_.FullName) }
    }

    $seen = @{}
    foreach ($exe in $candidates) {
        if ($seen.ContainsKey($exe)) { continue }
        $seen[$exe] = $true
        $found = Get-GodotVersion $exe
        if ($found.StartsWith("$version.stable.mono.")) { return $exe }
        if ($hint) { Write-Warning "Skipping $exe (version '$found'; the project needs $version, the .NET build)." }
    }

    return $null
}

# The Godot version the project builds against, so this script follows the project when it moves on.
$sdk = Select-String -LiteralPath $project -Pattern 'Godot\.NET\.Sdk/([0-9.]+)' | Select-Object -First 1
if ($null -eq $sdk) { throw "Can't read the Godot version from $project." }
$version = $sdk.Matches[0].Groups[1].Value

if ($null -eq (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw 'dotnet was not found. Install the .NET 10 SDK: https://dotnet.microsoft.com/download/dotnet/10.0'
}

$exe = Find-Godot $version $Godot
if ($null -eq $exe) {
    Write-Host "Godot $version (.NET) was not found." -ForegroundColor Red
    Write-Host "Download 'Godot Engine - .NET' $version for Windows from https://godotengine.org/download/archive/$version-stable/,"
    Write-Host 'unzip it into Downloads (or Program Files\Godot) and run this again, or set GODOT to the .exe.'
    exit 1
}

Write-Host "Godot:    $exe"
Write-Host 'Building...'
# Windows PowerShell turns a native program's stderr into errors, which 'Stop' would throw on;
# the exit codes decide instead.
$ErrorActionPreference = 'Continue'
& dotnet build $project -nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'The build failed (see above).' }

# Start-Process joins its arguments with spaces, so the path is quoted by hand.
$path = '"{0}"' -f $game

# Godot prints some harmless errors while importing; they go to out/, and are shown only if it fails.
Write-Host 'Importing assets...'
$console = $exe -replace '\.exe$', '_console.exe'
if (-not (Test-Path -LiteralPath $console)) { $console = $exe }
$out = Join-Path $root 'out'
New-Item -ItemType Directory -Force -Path $out | Out-Null
$log = Join-Path $out 'godot-import.log'
$errors = Join-Path $out 'godot-import.errors.log'
$import = Start-Process -FilePath $console -ArgumentList @('--headless', '--path', $path, '--import') `
    -NoNewWindow -Wait -PassThru -RedirectStandardOutput $log -RedirectStandardError $errors
if ($import.ExitCode -ne 0) {
    Get-Content -LiteralPath $errors | Write-Host
    throw "Godot's import failed (exit code $($import.ExitCode)); its output is in $log."
}

$arguments = @('--path', $path, '--')
if ($World -or $Size -or $Film) {
    $arguments += '--world'
    if ($Size) { $arguments += @('--size', $Size) }
    if ($Film) { $arguments += @('--film', $Film) }
    Write-Host 'Starting the 3D world...'
} else {
    $arguments += @('--scenario', $Scenario, '--seed', $Seed)
    Write-Host "Starting $Scenario, seed $Seed..."
}

Start-Process -FilePath $exe -ArgumentList $arguments -WorkingDirectory $root
