# Genere l'installateur Vision (Inno Setup 6) : lance d'abord la publication,
# puis cherche ISCC.exe dans les emplacements habituels.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

& (Join-Path $PSScriptRoot 'publish.ps1')
if ($LASTEXITCODE -ne 0) { throw "La publication a echoue (code $LASTEXITCODE)." }

$candidates = @(
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
)
$iscc = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) {
    Write-Host ""
    Write-Host "Inno Setup 6 n'a pas ete trouve sur cette machine." -ForegroundColor Yellow
    Write-Host "Installez-le depuis https://jrsoftware.org/isinfo.php (page de telechargement),"
    Write-Host "puis relancez ce script. La compilation produit installer\output\Vision-Setup-1.0.0.exe."
    exit 1
}

$script = Join-Path $root 'installer\Vision.iss'
& $iscc $script
if ($LASTEXITCODE -ne 0) { throw "La compilation de l'installateur a echoue (code $LASTEXITCODE)." }

$setup = Join-Path $root 'installer\output\Vision-Setup-1.0.0.exe'
Write-Host "Installateur genere : $setup"
