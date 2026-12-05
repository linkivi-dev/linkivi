# Vérification de Linkivi, identique à la CI.
#   powershell -NoProfile -File scripts/verifier.ps1          tout, E2E compris
#   powershell -NoProfile -File scripts/verifier.ps1 -Rapide  format, compilation, tests hors E2E
# Docker doit tourner dans les deux cas : les tests démarrent un PostgreSQL 19 éphémère.
# Node 22 doit être installé : le player web est compilé avant l'application (ADR 0010).
# ffmpeg doit être installé (dans le PATH) : les tests convertissent de vraies vidéos (ADR 0012).
# Compatible Windows PowerShell 5.1 (poste) et PowerShell 7 (CI).
param([switch]$Rapide)

$ErrorActionPreference = 'Stop'
$racine = Split-Path -Parent $PSScriptRoot
Set-Location $racine

$solution = Get-ChildItem -Path $racine -File | Where-Object { $_.Name -like 'Linkivi.sln*' } | Select-Object -First 1
if ($null -eq $solution) {
    Write-Host 'Pas encore de solution .NET : rien à vérifier.'
    exit 0
}

function Invoke-Etape([string]$nom, [scriptblock]$commande) {
    Write-Host "== $nom"
    & $commande
    if ($LASTEXITCODE -ne 0) {
        Write-Host "ÉCHEC : $nom" -ForegroundColor Red
        exit $LASTEXITCODE
    }
}

if ($null -eq (Get-Command ffmpeg -ErrorAction SilentlyContinue)) {
    Write-Host 'ÉCHEC : ffmpeg est introuvable. Installez-le (Windows : winget install Gyan.FFmpeg ; Debian : apt install ffmpeg).' -ForegroundColor Red
    exit 1
}

$player = Join-Path $racine 'src/Linkivi.Player'
Invoke-Etape 'Player : dépendances' { npm ci --prefix $player --no-audit --no-fund }
Invoke-Etape 'Player : compilation' { npm run build --prefix $player }
Invoke-Etape 'Player : tests' { npm test --prefix $player }
$android = Join-Path $racine 'src/Linkivi.AndroidTv'
if ($env:ANDROID_HOME -or (Test-Path (Join-Path $android 'local.properties'))) {
    $gradlew = if ($IsWindows -or $env:OS -eq 'Windows_NT') { Join-Path $android 'gradlew.bat' } else { Join-Path $android 'gradlew' }
    Invoke-Etape 'Android TV : tests' { & $gradlew -p $android --no-daemon -q testReleaseUnitTest }
} else {
    Write-Host '== Android TV : pas de SDK Android ici (ANDROID_HOME), la CI le vérifie.'
}
Invoke-Etape 'Format' { dotnet format $solution.FullName --verify-no-changes --verbosity quiet }
Invoke-Etape 'Compilation' { dotnet build $solution.FullName -c Release -warnaserror --nologo -v q }
Invoke-Etape 'Tests (hors E2E)' { dotnet test --solution $solution.FullName -c Release --no-build --filter-not-trait 'Category=E2E' --ignore-exit-code 8 }
if (-not $Rapide) {
    Invoke-Etape 'Tests E2E' { dotnet test --project tests/Linkivi.E2E -c Release --no-build }
}

Write-Host 'Tout est vert.' -ForegroundColor Green
