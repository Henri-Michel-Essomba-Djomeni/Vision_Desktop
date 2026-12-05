# Lance Vision en supprimant les projets temporaires WPF
# Usage : pwsh scripts/run.ps1

$root = Split-Path -Parent $PSScriptRoot
Get-ChildItem -Path (Join-Path $root "Vision.Desktop") -Filter "*_wpftmp.csproj" -File -ErrorAction SilentlyContinue |
    Remove-Item -Force -ErrorAction SilentlyContinue

Push-Location $root
try {
    dotnet run --project Vision.Desktop/Vision.Desktop.csproj
}
finally {
    Pop-Location
}
