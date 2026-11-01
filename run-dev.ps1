<#
.SYNOPSIS
    Starts the HRMS API (http://localhost:5019) and Angular UI (http://localhost:4300) for local development.

.DESCRIPTION
    Each component runs in its own PowerShell window; close the window (or press Ctrl+C in it) to stop it.
    Components that are already listening on their port are left running.

.EXAMPLE
    .\run-dev.ps1
.EXAMPLE
    .\run-dev.ps1 -WithScheduler     # also start the background worker (invoice emails, monthly billing)
#>
[CmdletBinding()]
param(
    [switch]$WithScheduler,
    [switch]$NoBrowser
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$uiDir = Join-Path $root 'src\hotel-rental-ui'
$apiPort = 5019
$uiPort = 4300

function Test-PortListening([int]$Port) {
    [bool](Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue)
}

function Wait-Url([string]$Url, [int]$TimeoutSeconds) {
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        try {
            Invoke-WebRequest -Uri $Url -UseBasicParsing -TimeoutSec 5 | Out-Null
            return $true
        }
        catch {
            Start-Sleep -Seconds 2
        }
    }
    return $false
}

# -EncodedCommand avoids Windows PowerShell 5.1 argument-quoting problems with Start-Process.
function Start-DevWindow([string]$Title, [string]$Command) {
    $safeRoot = $root -replace "'", "''"
    $script = "`$Host.UI.RawUI.WindowTitle = '$Title'; Set-Location '$safeRoot'; $Command"
    $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($script))
    Start-Process powershell -ArgumentList "-NoExit -NoProfile -EncodedCommand $encoded" | Out-Null
}

function Invoke-Build([string]$Project) {
    Write-Host "Building $Project ..." -ForegroundColor Cyan
    dotnet build (Join-Path $root $Project) -nologo -v q
    if ($LASTEXITCODE -ne 0) {
        throw "Build failed for $Project. Fix the errors above and run the script again."
    }
}

foreach ($tool in 'dotnet', 'npm') {
    if (-not (Get-Command $tool -ErrorAction SilentlyContinue)) {
        throw "'$tool' was not found on PATH. Install it and open a new terminal."
    }
}

# API
if (Test-PortListening $apiPort) {
    Write-Host "API already running on port $apiPort." -ForegroundColor Yellow
}
else {
    Invoke-Build 'src\HotelRental.Api\HotelRental.Api.csproj'
    Start-DevWindow 'HRMS API' 'dotnet run --project src\HotelRental.Api --launch-profile http --no-build'
    Write-Host "Waiting for the API on http://localhost:$apiPort ..." -ForegroundColor Cyan
    if (-not (Wait-Url "http://localhost:$apiPort/health/live" 120)) {
        throw 'The API did not start within 2 minutes. Check the "HRMS API" window for errors.'
    }
    Write-Host 'API is up.' -ForegroundColor Green
}

# Scheduler worker (optional)
if ($WithScheduler) {
    if (Get-Process HotelRental.Scheduler -ErrorAction SilentlyContinue) {
        Write-Host 'Scheduler already running.' -ForegroundColor Yellow
    }
    else {
        Invoke-Build 'src\HotelRental.Scheduler\HotelRental.Scheduler.csproj'
        Start-DevWindow 'HRMS Scheduler' "`$env:DOTNET_ENVIRONMENT = 'Development'; dotnet run --project src\HotelRental.Scheduler --no-build"
        Write-Host 'Scheduler started.' -ForegroundColor Green
    }
}

# UI
if (Test-PortListening $uiPort) {
    Write-Host "UI already running on port $uiPort." -ForegroundColor Yellow
}
else {
    if (-not (Test-Path (Join-Path $uiDir 'node_modules'))) {
        Write-Host 'Installing UI packages (first run) ...' -ForegroundColor Cyan
        npm ci --prefix $uiDir
        if ($LASTEXITCODE -ne 0) {
            throw 'npm ci failed.'
        }
    }
    Start-DevWindow 'HRMS UI' 'Set-Location src\hotel-rental-ui; npm start'
    Write-Host "Waiting for the UI on http://localhost:$uiPort ..." -ForegroundColor Cyan
    if (-not (Wait-Url "http://localhost:$uiPort/" 120)) {
        throw 'The UI did not start within 2 minutes. Check the "HRMS UI" window for errors.'
    }
    Write-Host 'UI is up.' -ForegroundColor Green
}

Write-Host ''
Write-Host "  UI : http://localhost:$uiPort" -ForegroundColor Green
Write-Host "  API: http://localhost:$apiPort (health: /health/ready)" -ForegroundColor Green
Write-Host '  Close the HRMS windows to stop.'

if (-not $NoBrowser) {
    Start-Process "http://localhost:$uiPort"
}
