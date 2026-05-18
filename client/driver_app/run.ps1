# Run Fleet Driver (Flutter). Execute from repo root or this folder.
# Usage: .\run.ps1
# Requires: Flutter SDK on PATH, Chrome (web) or Windows desktop enabled.

$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

if (-not (Get-Command flutter -ErrorAction SilentlyContinue)) {
    Write-Error "flutter not found on PATH. Add Flutter bin to PATH and retry."
}

if (-not (Test-Path "android")) {
    Write-Host "Generating platform folders (android, windows, ios, ...)"
    flutter create . --project-name fleet_driver
}

flutter pub get

$api = "http://localhost:5095"
Write-Host "API_BASE = $api (change in script if needed)"
Write-Host "Tip: Android emulator default in app is http://10.0.2.2:5095"
Write-Host "Tip: Real phone on Wi-Fi — use PC IPv4, e.g.:"
Write-Host "  flutter run -d <deviceId> --dart-define=API_BASE=http://192.168.1.8:5095"
Write-Host "  FleetManagement.Api must use http://0.0.0.0:5095 (see launchSettings http profile)."

flutter devices
$chrome = flutter devices 2>&1 | Select-String -Pattern "Chrome"
if ($chrome) {
    flutter run -d chrome --dart-define=API_BASE=$api --dart-define=FLAVOR_BANNER=WEB
} else {
    flutter run -d windows --dart-define=API_BASE=$api --dart-define=FLAVOR_BANNER=WIN
}
