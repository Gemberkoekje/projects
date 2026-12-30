<#
.SYNOPSIS
    Prepares a second PC, so that the PC with GPU Stick can run tests on it.

.DESCRIPTION
    Start it on the second PC with setup.cmd. That asks for administrator rights. It needs the file key.pub next to it: the public
    key of the main PC. In order, it

    1. installs the SSH server that comes with Windows;
    2. makes the account "gpustick", without administrator rights, that the tests run in;
    3. lets only that account in through SSH, only with that key, and only from the same network;
    4. installs the Java versions that the tests need.

    Nobody can connect before step 3 is complete. It stops without changing anything when the SSH server is already in use.
    Running it again is fine. remove.cmd takes away everything but the SSH server itself, which is then off, and Java.

    At the end it shows what the main PC needs to connect, and writes that to result.txt next to it.

.PARAMETER Java
    The Java versions to install. A version that is already there is kept.

.PARAMETER Remove
    Undoes the setup.
#>
[CmdletBinding()]
param(
    [int[]]$Java = @(21, 25),
    [switch]$Remove
)

$ErrorActionPreference = 'Stop'
$account = 'gpustick'
$about = 'Runs tests for the main PC (GPU Stick)'
$mark = '# Made by GPU Stick (setup-second-pc.ps1).'
$rule = 'OpenSSH-Server-In-TCP'
$hidden = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon\SpecialAccounts\UserList'
$bin = Join-Path $env:SystemRoot 'System32\OpenSSH'
$ssh = Join-Path $env:ProgramData 'ssh'
$config = Join-Path $ssh 'sshd_config'
$before = Join-Path $ssh 'sshd_config.before-gpustick'
$keys = Join-Path $ssh 'gpustick_authorized_keys'
$hostKey = Join-Path $ssh 'ssh_host_ed25519_key.pub'
$isChanging = $false

function Write-Step([string]$text) {
    Write-Host ''
    Write-Host $text -ForegroundColor Cyan
}

function Test-Admin {
    $me = New-Object Security.Principal.WindowsPrincipal ([Security.Principal.WindowsIdentity]::GetCurrent())
    $me.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

function Test-Ours { (Test-Path -LiteralPath $config) -and (Get-Content -LiteralPath $config -TotalCount 1) -eq $mark }

function Stop-IfSshIsInUse {
    $service = Get-Service sshd -ErrorAction SilentlyContinue
    if (-not $service -or (Test-Ours)) { return }

    $default = Join-Path $bin 'sshd_config_default'
    $isChanged = (Test-Path -LiteralPath $config) -and
        (-not (Test-Path -LiteralPath $default) -or (Get-FileHash -LiteralPath $config).Hash -ne (Get-FileHash -LiteralPath $default).Hash)
    if ($isChanged -or $service.Status -eq 'Running' -or $service.StartType -eq 'Automatic') {
        throw 'The SSH server is already in use on this PC. Nothing was changed. Tell Claude, so that it can add to those settings instead.'
    }
}

function Read-Key {
    $file = Join-Path $PSScriptRoot 'key.pub'
    if (-not (Test-Path -LiteralPath $file)) { throw 'key.pub is missing. Put all files in one folder, and extract them first if they are in a zip file.' }
    $lines = @(Get-Content -LiteralPath $file | Where-Object { $_.Trim() })
    if ($lines.Count -eq 1 -and $lines[0] -match '^(ssh-ed25519 [A-Za-z0-9+/]{68})(\s|$)') { return $Matches[1] }
    throw 'key.pub does not hold one ed25519 key.'
}

function Install-Ssh {
    Write-Step '1 of 4: the SSH server of Windows'
    if (-not (Get-Service sshd -ErrorAction SilentlyContinue)) {
        Write-Host 'Windows downloads it now. That can take a few minutes.'
        $null = Add-WindowsCapability -Online -Name 'OpenSSH.Server~~~~0.0.1.0'
        if (-not (Get-Service sshd -ErrorAction SilentlyContinue)) { throw 'Windows wants to restart first. Restart this PC and run setup.cmd again.' }
    }

    # Nobody gets in until the settings are there.
    if (Get-NetFirewallRule -Name $rule -ErrorAction SilentlyContinue) {
        Disable-NetFirewallRule -Name $rule
    }
    else {
        $null = New-NetFirewallRule -Name $rule -DisplayName 'OpenSSH Server (sshd)' -Enabled False -Direction Inbound -Protocol TCP -LocalPort 22 -Action Allow
    }

    Write-Host 'Installed.'
}

function Add-Account {
    Write-Step "2 of 4: the account $account"
    $user = Get-LocalUser -Name $account -ErrorAction SilentlyContinue
    if ($user -and $user.Description -ne $about) { throw "This PC already has an account called $account, for something else." }

    if (-not $user) {
        # Nobody needs the password: the account only gets in with the key. It isn't shown or kept.
        $bytes = New-Object byte[] 32
        $random = [Security.Cryptography.RandomNumberGenerator]::Create()
        $random.GetBytes($bytes)
        $random.Dispose()
        $password = ConvertTo-SecureString ('Aa1!' + [Convert]::ToBase64String($bytes)) -AsPlainText -Force
        $null = New-LocalUser -Name $account -FullName 'GPU Stick' -Description $about -Password $password -PasswordNeverExpires -UserMayNotChangePassword
    }

    # Keep it off the sign-in screen.
    if (-not (Test-Path -LiteralPath $hidden)) { $null = New-Item -Path $hidden -Force }
    $null = New-ItemProperty -LiteralPath $hidden -Name $account -Value 0 -PropertyType DWord -Force
    Write-Host 'Ready. It has no administrator rights.'
}

function Set-Access([string]$key) {
    Write-Step '3 of 4: who gets in'
    if (-not (Test-Path -LiteralPath $config) -or -not (Test-Path -LiteralPath $hostKey)) {
        # The first start makes the folder, the keys of this PC and the default settings.
        Start-Service sshd
        for ($i = 0; $i -lt 40 -and -not ((Test-Path -LiteralPath $config) -and (Test-Path -LiteralPath $hostKey)); $i++) { Start-Sleep -Milliseconds 500 }
    }

    if (-not (Test-Path -LiteralPath $config)) { throw 'The SSH server did not start.' }
    Stop-Service sshd
    if (-not (Test-Ours)) { Copy-Item -LiteralPath $config -Destination $before -Force }

    $lines = @(
        $mark
        '# Only the account of GPU Stick gets in, and only with the key of the main PC.'
        "AllowUsers $account"
        'AuthenticationMethods publickey'
        'PubkeyAuthentication yes'
        'PasswordAuthentication no'
        'AuthorizedKeysFile __PROGRAMDATA__/ssh/gpustick_authorized_keys'
        'Subsystem sftp sftp-server.exe'
    )
    [IO.File]::WriteAllText($config, ($lines -join "`r`n") + "`r`n", [Text.Encoding]::ASCII)
    [IO.File]::WriteAllText($keys, "$key main-pc`r`n", [Text.Encoding]::ASCII)

    # The SSH server ignores a key file that others can write to, or that belongs to somebody else. These numbers are SYSTEM and the
    # administrators; their names depend on the language of Windows.
    & icacls.exe $keys /setowner '*S-1-5-32-544' /q | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Could not protect the key file.' }
    & icacls.exe $keys /inheritance:r /grant:r '*S-1-5-18:F' '*S-1-5-32-544:F' "${account}:R" /q | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Could not protect the key file.' }

    & (Join-Path $bin 'sshd.exe') -t
    if ($LASTEXITCODE -ne 0) { throw 'The SSH server does not accept its new settings.' }

    Set-Service sshd -StartupType Automatic
    Start-Service sshd
    Set-NetFirewallRule -Name $rule -Enabled True -Profile Any -RemoteAddress LocalSubnet
    if (-not (Test-Answer)) { throw 'The SSH server runs, but does not answer.' }
    Write-Host 'Only this account, with the key of the main PC, from the same network.'
}

function Test-Answer {
    for ($i = 0; $i -lt 10; $i++) {
        $client = New-Object Net.Sockets.TcpClient
        try {
            $client.Connect('127.0.0.1', 22)
            $client.ReceiveTimeout = 3000
            $reader = New-Object IO.StreamReader $client.GetStream()
            if ($reader.ReadLine() -like 'SSH-2.0-*') { return $true }
        }
        catch { Start-Sleep -Milliseconds 500 }
        finally { $client.Close() }
    }

    $false
}

function Get-Java {
    foreach ($folder in Get-ChildItem -Path "$env:ProgramFiles\Eclipse Adoptium", "$env:ProgramFiles\Java", "$env:ProgramFiles\Microsoft" -Directory -Filter 'jdk*' -ErrorAction SilentlyContinue) {
        $release = Join-Path $folder.FullName 'release'
        if ((Test-Path -LiteralPath $release) -and (Get-Content -LiteralPath $release -Raw) -match 'JAVA_VERSION="((\d+)[^"]*)"') {
            [pscustomobject]@{ Version = $Matches[1]; Major = [int]$Matches[2]; Folder = $folder.FullName }
        }
    }
}

function Install-Java {
    Write-Step "4 of 4: Java $($Java -join ' and ')"
    foreach ($major in $Java) {
        if ((Get-Java).Major -contains $major) { Write-Host "Java $major is already there."; continue }
        if (Get-Command winget -ErrorAction SilentlyContinue) {
            & winget install --id "EclipseAdoptium.Temurin.$major.JDK" --exact --source winget --scope machine | Out-Host
        }

        # The rest works without it, so go on.
        if ((Get-Java).Major -notcontains $major) { Write-Warning "Java $major is not installed. Get it from https://adoptium.net (JDK $major, Windows x64, .msi)." }
    }
}

function Write-Result {
    $addresses = Get-NetIPConfiguration | Where-Object { $_.IPv4DefaultGateway } | ForEach-Object { "$($_.IPv4Address.IPAddress -join ', ') ($($_.InterfaceAlias))" }
    $print = ((& (Join-Path $bin 'ssh-keygen.exe') -l -f $hostKey) -split ' ')[1]
    $javas = Get-Java | Where-Object { $Java -contains $_.Major } | ForEach-Object { "$($_.Version) in $($_.Folder)" }
    $lines = @(
        "Name:     $env:COMPUTERNAME"
        "Address:  $($addresses -join '; ')"
        "Account:  $account"
        "Key:      $print"
        "Java:     $(if ($javas) { $javas -join '; ' } else { 'none' })"
    )
    Write-Step 'Done. Give this to Claude on the main PC:'
    $lines | ForEach-Object { Write-Host $_ }
    try {
        $file = Join-Path $PSScriptRoot 'result.txt'
        [IO.File]::WriteAllText($file, ($lines -join "`r`n") + "`r`n", [Text.Encoding]::UTF8)
        Write-Host ''
        Write-Host "It is also in $file"
    }
    catch { Write-Warning 'Could not write result.txt here. A photo of this window is fine too.' }
}

function Undo-Setup {
    if (-not (Test-Ours)) { throw 'This PC was not set up for GPU Stick, so there is nothing to remove.' }
    Disable-NetFirewallRule -Name $rule
    Stop-Service sshd
    Set-Service sshd -StartupType Manual

    $user = Get-LocalUser -Name $account -ErrorAction SilentlyContinue
    if ($user -and $user.Description -eq $about) {
        try { Get-CimInstance Win32_UserProfile -Filter "SID = '$($user.SID)'" | Remove-CimInstance }
        catch { Write-Warning "The folder of the account is still in use. Delete it later: $env:SystemDrive\Users\$account" }
        Remove-LocalUser -Name $account
    }

    Remove-ItemProperty -LiteralPath $hidden -Name $account -ErrorAction SilentlyContinue
    if (Test-Path -LiteralPath $keys) { Remove-Item -LiteralPath $keys }

    # Last, because these settings show that there is something to remove.
    if (Test-Path -LiteralPath $before) { Move-Item -LiteralPath $before -Destination $config -Force } else { Remove-Item -LiteralPath $config }
    Write-Step 'Removed. The SSH server is off; Java is still installed.'
}

try {
    if (-not (Test-Admin)) { throw 'This needs administrator rights. Start it with setup.cmd.' }
    if ($Remove) { Undo-Setup }
    else {
        Stop-IfSshIsInUse
        $key = Read-Key
        $isChanging = $true
        Install-Ssh
        Add-Account
        Set-Access $key
        $isChanging = $false
        Install-Java
        Write-Result
    }
}
catch {
    Write-Host ''
    Write-Host "Not done: $($_.Exception.Message)" -ForegroundColor Red
    if ($isChanging) {
        # Half a setup lets nobody in.
        Disable-NetFirewallRule -Name $rule -ErrorAction SilentlyContinue
        Stop-Service sshd -ErrorAction SilentlyContinue
        Set-Service sshd -StartupType Manual -ErrorAction SilentlyContinue
        Write-Host 'The SSH server is off, so nobody can connect. You can run setup.cmd again.'
    }
}

Write-Host ''
$null = Read-Host 'Press Enter to close this window'
