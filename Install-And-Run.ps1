$ErrorActionPreference = 'Stop'

if (-not $IsWindows -and $env:OS -ne 'Windows_NT') {
    throw 'This project is for Windows 10/11 (64-bit).'
}

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$driverFile = Join-Path $env:WINDIR 'System32\drivers\ViGEmBus.sys'

if (-not (Test-Path $driverFile)) {
    Write-Host ''
    Write-Host 'ViGEmBus is not installed.' -ForegroundColor Yellow
    Write-Host 'The program needs it to create a virtual DualShock 4 controller.'
    Write-Host 'Opening the official Nefarius release page. Install the x64 driver and reboot if requested.'
    Start-Process 'https://github.com/nefarius/ViGEmBus/releases/tag/v1.22.0'
    Write-Host ''
    Write-Host 'After installing the driver, run this script again.'
    exit 1
}

$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
if (-not $dotnet) {
    Write-Host '.NET SDK not found. Installing the .NET 10 SDK into your user profile (no admin rights needed)...' -ForegroundColor Cyan
    $installDir = Join-Path $env:LOCALAPPDATA 'WiiRemotePlayPad\dotnet'
    $installerScript = Join-Path $env:TEMP 'dotnet-install-wrpp.ps1'
    Invoke-WebRequest -Uri 'https://dot.net/v1/dotnet-install.ps1' -OutFile $installerScript
    & $installerScript -Channel 10.0 -InstallDir $installDir -NoPath
    if ($LASTEXITCODE -ne 0) { throw '.NET SDK installation failed.' }
    $env:PATH = "$installDir;$env:PATH"
    $env:DOTNET_ROOT = $installDir
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    $dotnet = Get-Command (Join-Path $installDir 'dotnet.exe') -ErrorAction SilentlyContinue
    if (-not $dotnet) { throw 'dotnet.exe was not found after installing the SDK. Open a new terminal and rerun this script.' }
}

$project = Join-Path $root 'WiiRemotePlayPad.csproj'
Write-Host 'Restoring NuGet packages...' -ForegroundColor Cyan
& $dotnet.Source restore $project
if ($LASTEXITCODE -ne 0) { throw 'Package restore failed.' }

Write-Host 'Building Wii Remote Play Pad...' -ForegroundColor Cyan
& $dotnet.Source build $project --configuration Release --no-restore
if ($LASTEXITCODE -ne 0) { throw 'Build failed. See the messages above.' }

$exe = Join-Path $root 'bin\Release\net48\WiiRemotePlayPad.exe'
if (-not (Test-Path $exe)) { throw "Build completed but the executable was not found at $exe" }

Write-Host 'Launching Wii Remote Play Pad...' -ForegroundColor Green
Start-Process -FilePath $exe
