# Publication Vision : dossier publish/ propre, binaire win-x64
# auto-contenu (sans trimming : WPF ne le supporte pas), verification
# qu'aucune donnee locale ne se retrouve dans le dossier publie.
param([switch]$SkipClean)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$publishDir = Join-Path $root 'publish'

if (-not $SkipClean -and (Test-Path $publishDir)) {
    Write-Host "Nettoyage de $publishDir ..."
    Remove-Item $publishDir -Recurse -Force
}
New-Item -ItemType Directory -Force -Path $publishDir | Out-Null

Push-Location $root
try {
    dotnet publish Vision.Desktop/Vision.Desktop.csproj -c Release -r win-x64 --self-contained true -p:PublishReadyToRun=true -o publish
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish a echoue (code $LASTEXITCODE)." }
}
finally {
    Pop-Location
}

$ffmpegSource = Join-Path $root 'tools\ffmpeg'
if (Test-Path $ffmpegSource) {
    $ffmpegDest = Join-Path $publishDir 'tools\ffmpeg'
    New-Item -ItemType Directory -Force -Path $ffmpegDest | Out-Null
    Copy-Item (Join-Path $ffmpegSource '*') $ffmpegDest -Recurse -Force
    Write-Host "FFmpeg copie depuis tools\ffmpeg\."
}
else {
    Write-Warning "FFmpeg introuvable dans tools\ffmpeg\ : placez ffmpeg.exe et ffprobe.exe dans tools\ffmpeg\ puis relancez ce script (sans quoi les fonctionnalites video seront limitees, l'import reste possible)."
}

# Garde-fou : aucune donnee locale ne doit partir dans l'installateur
$forbidden = Get-ChildItem $publishDir -Recurse -File | Where-Object {
    $_.Name -eq 'vision.db' -or $_.Name -like 'secrets*' -or $_.Name -like '*.local.json' -or $_.FullName -match '\\logs\\'
}
if ($forbidden) {
    $forbidden | ForEach-Object { Write-Error "Fichier interdit dans publish : $($_.FullName)" }
    throw "Verification echouee : des donnees locales sont presentes dans publish\."
}

$exe = Join-Path $publishDir 'Vision.Desktop.exe'
if (-not (Test-Path $exe)) { throw "Vision.Desktop.exe absent de publish\ apres la publication." }
$sizeMo = [math]::Round(((Get-ChildItem $publishDir -Recurse -File | Measure-Object Length -Sum).Sum / 1MB), 1)
Write-Host "Publication terminee : $exe ($sizeMo Mo au total)."
