<#
.SYNOPSIS
    Builds TimeTrack and installs (or updates) it into a per-user folder.

.DESCRIPTION
    1. Publishes a self-contained single-file TimeTrack.exe (Release, win-x64).
    2. Backs up the installed database (if any) into <InstallDir>\backups\.
    3. Copies the new build into <InstallDir>, never touching existing database files.

    The app stores its data (timetrack.db, backups, logs) next to the exe, so the
    install folder must be user-writable. Re-run this script after every change to update.

.PARAMETER InstallDir
    Target folder. Default: %LOCALAPPDATA%\Programs\TimeTrack

.PARAMETER NoLaunch
    Do not start TimeTrack after installing.
#>
[CmdletBinding()]
param(
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA 'Programs\TimeTrack'),
    [switch]$NoLaunch
)

$ErrorActionPreference = 'Stop'

$repoRoot   = Split-Path -Parent $PSScriptRoot
$project    = Join-Path $repoRoot 'src\TimeTrack\TimeTrack.csproj'
$publishDir = Join-Path $repoRoot 'src\TimeTrack\bin\install-publish'
$dbName     = 'timetrack.db'

function Write-Step([string]$msg) { Write-Host "==> $msg" -ForegroundColor Cyan }

# --- 0. The exe is locked while the app runs, and we want a consistent DB backup. ---
$running = Get-Process -Name 'TimeTrack' -ErrorAction SilentlyContinue
if ($running) {
    Write-Host "TimeTrack is running (PID $($running.Id -join ', '))." -ForegroundColor Yellow
    Write-Host "Quit it from the tray icon (right-click > Quit) and run the install again." -ForegroundColor Yellow
    exit 1
}

# --- 1. Publish ---
Write-Step "Publishing Release build"
if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
& dotnet publish $project -c Release -r win-x64 --self-contained `
    /p:PublishSingleFile=true /p:IncludeNativeLibrariesForSelfExtract=true `
    -o $publishDir -nologo
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed (exit code $LASTEXITCODE)." }

# --- 2. Back up existing database ---
New-Item -ItemType Directory -Force -Path $InstallDir | Out-Null
$dbPath = Join-Path $InstallDir $dbName
if (Test-Path $dbPath) {
    $backupDir = Join-Path $InstallDir 'backups'
    New-Item -ItemType Directory -Force -Path $backupDir | Out-Null
    $stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
    Write-Step "Backing up database to $backupDir"
    # Include SQLite side files so the backup is complete even if WAL mode is used.
    foreach ($suffix in '', '-wal', '-shm') {
        $src = "$dbPath$suffix"
        if (Test-Path $src) {
            Copy-Item $src (Join-Path $backupDir "pre-install-$stamp.db$suffix") -Force
        }
    }
} else {
    Write-Step "No existing database - fresh install"
}

# --- 3. Copy build, never overwriting the database ---
Write-Step "Installing to $InstallDir"
Get-ChildItem $publishDir -File |
    Where-Object { $_.Name -notlike "$dbName*" -and $_.Extension -ne '.pdb' } |
    ForEach-Object {
        Copy-Item $_.FullName (Join-Path $InstallDir $_.Name) -Force
        Write-Host "    $($_.Name)"
    }

$exe = Join-Path $InstallDir 'TimeTrack.exe'
Write-Host ""
Write-Host "Installed: $exe" -ForegroundColor Green

if (-not $NoLaunch) {
    Write-Step "Starting TimeTrack"
    Start-Process -FilePath $exe -WorkingDirectory $InstallDir
}
