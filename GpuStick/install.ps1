<#
.SYNOPSIS
    Builds GPU Stick and its gpu command, puts them in %USERPROFILE%\.gpustick\app and starts the app.

.DESCRIPTION
    Run it again to update: it closes the running app first. The switch and the settings are kept. It
    refuses while a session runs or waits through "gpu run". A "gpu watch" ends by itself when the app closes.
    Once started from there, the app registers itself to start with Windows, unless that was turned
    off in its tray menu.

    Run it from Explorer or a terminal (the Terminal panel of the Claude app is fine), not through a
    Claude session's own tools: registry changes made there stay private to the Claude app, so Windows
    would not start GPU Stick at sign-in.

    Set GPUSTICK_HOME to try it in another folder.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$root = if ($env:GPUSTICK_HOME) { [IO.Path]::GetFullPath($env:GPUSTICK_HOME) } else { Join-Path $env:USERPROFILE '.gpustick' }
$app = Join-Path $root 'app'
$new = Join-Path $root 'app.new'
$old = Join-Path $root 'app.old'
$exe = Join-Path $app 'GpuStick.exe'
$gpu = Join-Path $app 'gpu.exe'

function Get-Gpu { @(Get-CimInstance Win32_Process -Filter "Name = 'gpu.exe'" | Where-Object { $_.ExecutablePath -eq $gpu }) }

function Stop-IfInUse {
    $jobs = @(Get-Gpu | Where-Object { $_.CommandLine -notmatch '\swatch\s*$' })
    if ($jobs.Count -gt 0) { throw 'A session has a job running or in line. Update when it is done; the installed app is unchanged.' }
}

Stop-IfInUse

if (Test-Path -LiteralPath $new) { Remove-Item -LiteralPath $new -Recurse -Force }
foreach ($project in 'GpuStick.App\GpuStick.App.csproj', 'GpuStick.Cli\GpuStick.Cli.csproj') {
    & dotnet publish (Join-Path $PSScriptRoot $project) -c Release -o $new --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { throw 'The build failed; the installed app is unchanged.' }
}

# The gpu for the second PC: one file, with .NET in it, because that PC may not have that. It has a lock file of its own,
# or this would change the one of the project.
$there = '-r', 'win-x64', '--self-contained', '-p:PublishSingleFile=true', '-p:EnableCompressionInSingleFile=true', '-p:DebugType=none', '-p:NuGetLockFilePath=obj\there.lock.json'
& dotnet publish (Join-Path $PSScriptRoot 'GpuStick.Cli\GpuStick.Cli.csproj') -c Release -o (Join-Path $new 'there') @there --nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw 'The build for the second PC failed; the installed app is unchanged.' }

Stop-IfInUse

if (Test-Path -LiteralPath $exe) {
    Start-Process $exe -ArgumentList '--exit' -Wait
    $running = @(Get-Process -Name GpuStick -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe })
    if ($running.Count -gt 0 -and -not $running[0].WaitForExit(10000)) {
        throw 'GPU Stick is still running. Close it from its menu by the clock, then try again.'
    }

    # The watchers end with the app.
    for ($i = 0; $i -lt 50 -and @(Get-Gpu).Count -gt 0; $i++) { Start-Sleep -Milliseconds 200 }

    # Moving works or fails as a whole, so a file in use can't leave half an app behind.
    try {
        if (Test-Path -LiteralPath $old) { Remove-Item -LiteralPath $old -Recurse -Force }
        Move-Item -LiteralPath $app -Destination $old
    }
    catch {
        Start-Process $exe
        throw "The installed app is in use and unchanged. Try again. ($_)"
    }
}

Move-Item -LiteralPath $new -Destination $app
Start-Process $exe
if (Test-Path -LiteralPath $old) { Remove-Item -LiteralPath $old -Recurse -Force }
Write-Host "GPU Stick is installed in $app and running. Its icon is by the clock."
