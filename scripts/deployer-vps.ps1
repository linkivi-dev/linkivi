# Déploie Linkivi sur le VPS depuis le PC : l'application (scripts/deployer.sh) et les players Android et Raspberry Pi compilés par la CI.
#   .\scripts\deployer-vps.ps1                         tout : application (main) et players du dernier passage réussi de la CI sur main
#   .\scripts\deployer-vps.ps1 -Cibles android,pi      seulement les players
#   .\scripts\deployer-vps.ps1 -Cibles app             seulement l'application
#   .\scripts\deployer-vps.ps1 -Run 12345678901        les players d'un passage précis de la CI (artefacts gardés 30 jours)
#   .\scripts\deployer-vps.ps1 -Branche ma-branche     l'application depuis une autre branche
#   .\scripts\deployer-vps.ps1 -Simulation             télécharger les players et montrer ce qui serait fait, sans rien toucher sur le serveur
#   .\scripts\deployer-vps.ps1 -Serveur debian@200.234.82.124 -Cle C:\chemin\cle
# La version d'un player est 1.0.<numéro du passage de la CI> ; le serveur garde les 5 précédentes (scripts/deployer-players.sh).
# Prérequis : client OpenSSH de Windows (ssh, scp) avec une clé acceptée par le VPS ; pour les players, GitHub CLI
# (winget install GitHub.cli) connecté une fois par « gh auth login ».
param(
    [ValidateSet('app', 'android', 'pi')][string[]]$Cibles = @('app', 'android', 'pi'),
    [string]$Serveur = 'debian@app.linkivi.com',
    [string]$Cle,
    [string]$Run,
    [string]$Branche = 'main',
    [switch]$Simulation
)
$ErrorActionPreference = 'Stop'
$depot = 'linkivi-dev/linkivi'
$ici = $PSScriptRoot
$sshOptions = @('-o', 'ServerAliveInterval=30')
if ($Cle) { $sshOptions += @('-i', $Cle) }

function Etape($texte) { Write-Host ''; Write-Host "== $texte" -ForegroundColor Cyan }
function Echec($texte) { Write-Host ''; Write-Host "Échec : $texte" -ForegroundColor Red; exit 1 }
function Distant([string]$commande) {
    if ($Simulation) { "  ssh $Serveur $commande"; return }
    & ssh -t @sshOptions $Serveur $commande
    if ($LASTEXITCODE) { Echec "commande sur le serveur en échec : $commande" }
}
function Copier([string[]]$fichiers) {
    foreach ($f in $fichiers) { "  copie de {0} ({1:N1} Mo)" -f (Split-Path $f -Leaf), ((Get-Item $f).Length / 1MB) }
    if ($Simulation) { return }
    & scp @sshOptions @fichiers "${Serveur}:/tmp/"
    if ($LASTEXITCODE) { Echec 'copie vers le serveur en échec' }
}

if (-not (Get-Command ssh -ErrorAction SilentlyContinue)) { Echec "ssh introuvable : installez le client OpenSSH de Windows." }
$players = @($Cibles | Where-Object { $_ -ne 'app' })

if ($Cibles -contains 'app') {
    Etape "Application (branche $Branche)"
    Copier @(Join-Path $ici 'deployer.sh')
    Distant "sudo BRANCHE=$Branche bash /tmp/deployer.sh"
}

if ($players.Count) {
    Etape 'Players compilés par la CI'
    if (-not (Get-Command gh -ErrorAction SilentlyContinue)) { Echec "GitHub CLI introuvable : winget install GitHub.cli, puis gh auth login." }
    if (-not $Run) {
        $Run = & gh run list -R $depot --workflow ci.yml --branch main --event push --status success --limit 1 --json databaseId --jq '.[0].databaseId'
        if ($LASTEXITCODE -or -not $Run) { Echec "aucun passage réussi de la CI sur main (gh auth login fait ?)." }
    }
    $infos = & gh run view $Run -R $depot --json number,headSha,displayTitle | ConvertFrom-Json
    if ($LASTEXITCODE) { Echec "passage de la CI $Run introuvable." }
    $version = "1.0.$($infos.number)"
    "  passage $Run, version $version : $($infos.headSha.Substring(0, 7)) $($infos.displayTitle)"

    $dossier = Join-Path ([IO.Path]::GetTempPath()) "linkivi-players-$version"
    if (Test-Path $dossier) { Remove-Item -Recurse -Force $dossier }
    $fichiers = @()
    foreach ($cible in $players) {
        $artefact = if ($cible -eq 'android') { 'linkivi-android-tv' } else { 'linkivi-raspberry-pi' }
        & gh run download $Run -R $depot -n $artefact -D (Join-Path $dossier $cible)
        if ($LASTEXITCODE) { Echec "artefact $artefact absent du passage $Run (expiré après 30 jours ?)." }
        if ($cible -eq 'android') {
            $apk = Get-ChildItem (Join-Path $dossier $cible) -Filter *.apk | Select-Object -First 1
            if (-not $apk) { Echec "pas d'APK dans l'artefact $artefact." }
            $nom = Join-Path $dossier "Linkivi-$version.apk"
            Move-Item $apk.FullName $nom
        } else {
            $nom = Join-Path (Join-Path $dossier $cible) "linkivi-player_${version}_all.deb"
            if (-not (Test-Path $nom)) { Echec "pas de linkivi-player_${version}_all.deb dans l'artefact $artefact." }
        }
        $fichiers += $nom
    }
    $fichiers += Join-Path $ici 'deployer-players.sh'
    Copier $fichiers
    $distants = ($fichiers | Select-Object -SkipLast 1 | ForEach-Object { "/tmp/$(Split-Path $_ -Leaf)" }) -join ' '
    Distant "sudo bash /tmp/deployer-players.sh $distants && rm -f $distants"
    if (-not $Simulation) { Remove-Item -Recurse -Force $dossier }
}

Write-Host ''
Write-Host "Terminé : https://app.linkivi.com" -ForegroundColor Green
