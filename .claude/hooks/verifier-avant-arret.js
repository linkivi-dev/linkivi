// Hook Stop : quand Claude rend la main avec du code modifié, lance la vérification rapide.
// En cas d'échec, code 2 : Claude reçoit l'erreur et doit corriger avant de s'arrêter.
// Une seule relance (stop_hook_active) pour ne jamais tourner en boucle.
const fs = require('fs');
const { execSync, spawnSync } = require('child_process');

let entree = {};
try { entree = JSON.parse(fs.readFileSync(0, 'utf8') || '{}'); } catch { /* entrée vide */ }
if (entree.stop_hook_active) process.exit(0);

const racine = process.env.CLAUDE_PROJECT_DIR || process.cwd();
if (!fs.readdirSync(racine).some((f) => /^Linkivi\.sln/.test(f))) process.exit(0);

let modifies = '';
try {
  modifies = execSync('git status --porcelain -- src tests', { cwd: racine, encoding: 'utf8' });
} catch { process.exit(0); }
if (!/\.(cs|razor|css|js|ts|json|csproj)\s*$/m.test(modifies)) process.exit(0);

const shell = process.platform === 'win32' ? 'powershell' : 'pwsh';
const r = spawnSync(shell, ['-NoProfile', '-File', 'scripts/verifier.ps1', '-Rapide'], { cwd: racine, encoding: 'utf8' });
if (r.status === 0) process.exit(0);

const sortie = `${r.stdout || ''}\n${r.stderr || ''}`.trim().split('\n').slice(-60).join('\n');
process.stderr.write(`La vérification rapide échoue (scripts/verifier.ps1 -Rapide). Corriger avant de rendre la main, ou dire précisément ce qui reste rouge :\n${sortie}`);
process.exit(2);
