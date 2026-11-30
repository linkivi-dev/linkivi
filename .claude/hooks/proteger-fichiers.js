// Hook PreToolUse (Edit|Write) : refuse l'écriture dans les fichiers sensibles.
// Code de sortie 2 = action bloquée, le message d'erreur est renvoyé à Claude.
const fs = require('fs');

let entree = {};
try { entree = JSON.parse(fs.readFileSync(0, 'utf8') || '{}'); } catch { process.exit(0); }

const chemin = String((entree.tool_input && (entree.tool_input.file_path || entree.tool_input.path)) || '')
  .replace(/\\/g, '/');
if (!chemin) process.exit(0);

const interdits = [
  { motif: /(^|\/)\.env(\.|$)/i, raison: 'fichier de secrets (.env)' },
  { motif: /appsettings\.(Production|Staging)\.json$/i, raison: 'configuration de serveur : passer par les variables d’environnement' },
  { motif: /\.(pfx|p12|pem|key|snk)$/i, raison: 'certificat ou clé privée' },
  { motif: /(^|\/)secrets?(\.[\w-]+)?\.json$/i, raison: 'fichier de secrets' },
  { motif: /(^|\/)\.git\//, raison: 'dossier interne de git' },
];

for (const { motif, raison } of interdits) {
  if (motif.test(chemin)) {
    process.stderr.write(`Écriture refusée dans ${chemin} : ${raison}. Voir CLAUDE.md, « Aucun secret dans le dépôt ».`);
    process.exit(2);
  }
}

// Une migration EF Core déjà présente sur main ne se modifie pas : on en crée une nouvelle.
if (/\/Migrations\/\d{14}_[^/]+\.cs$/.test(chemin) && fs.existsSync(entree.tool_input.file_path)) {
  const { execSync } = require('child_process');
  try {
    const relatif = chemin.slice(chemin.indexOf('src/'));
    execSync(`git cat-file -e origin/main:${relatif}`, { stdio: 'ignore', cwd: process.env.CLAUDE_PROJECT_DIR || process.cwd() });
    process.stderr.write(`Migration déjà sur main (${relatif}) : ne pas la modifier, créer une nouvelle migration.`);
    process.exit(2);
  } catch { /* absente de main : modification permise */ }
}

process.exit(0);
