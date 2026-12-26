<#
.SYNOPSIS
    Builds GPU Stick and its gpu command, puts them in %USERPROFILE%\.gpustick\app and starts the app.

.DESCRIPTION
    Run it again to update: it closes the running app first. The switch and the settings are kept. It
    refuses while a session runs or waits through the gpu command.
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

function Stop-IfInUse {
    $jobs = @(Get-Process -Name gpu -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $gpu })
    if ($jobs.Count -gt 0) { throw 'A session is using the GPU, or waits for it. Update when it is done; the installed app is unchanged.' }
}

Stop-IfInUse

if (Test-Path -LiteralPath $new) { Remove-Item -LiteralPath $new -Recurse -Force }
foreach ($project in 'GpuStick.App\GpuStick.App.csproj', 'GpuStick.Cli\GpuStick.Cli.csproj') {
    & dotnet publish (Join-Path $PSScriptRoot $project) -c Release -o $new --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { throw 'The build failed; the installed app is unchanged.' }
}

Stop-IfInUse

if (Test-Path -LiteralPath $exe) {
    Start-Process $exe -ArgumentList '--exit' -Wait
    $running = @(Get-Process -Name GpuStick -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe })
    if ($running.Count -gt 0 -and -not $running[0].WaitForExit(10000)) {
        throw 'GPU Stick is still running. Close it from its menu by the clock, then try again.'
    }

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
