$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$project = Join-Path $root 'WiiRemotePlayPad.csproj'
$dotnet = Get-Command dotnet -ErrorAction Stop
& $dotnet.Source restore $project
if ($LASTEXITCODE -ne 0) { throw 'Restore failed.' }
& $dotnet.Source build $project --configuration Release --no-restore
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
Write-Host "Built: $(Join-Path $root 'bin\Release\net48\WiiRemotePlayPad.exe')" -ForegroundColor Green
