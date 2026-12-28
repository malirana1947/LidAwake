# LidAwake installer
# Downloads the latest LidAwake.exe release to %LocalAppData%\LidAwake and starts it.
# Review before running: https://github.com/malirana1947/LidAwake/blob/main/install.ps1

$ErrorActionPreference = 'Stop'

$installDir = Join-Path $env:LOCALAPPDATA 'LidAwake'
$exePath = Join-Path $installDir 'LidAwake.exe'
$downloadUrl = 'https://github.com/malirana1947/LidAwake/releases/latest/download/LidAwake.exe'

New-Item -ItemType Directory -Force -Path $installDir | Out-Null
Write-Host "Downloading LidAwake to $exePath ..."
Invoke-WebRequest -Uri $downloadUrl -OutFile $exePath -UseBasicParsing

Write-Host 'Starting LidAwake. Look for the laptop icon in the system tray ("Show hidden icons"), then left-click it to toggle ON/OFF.'
Start-Process -FilePath $exePath
