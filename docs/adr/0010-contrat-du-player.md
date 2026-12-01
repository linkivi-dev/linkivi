# ADR 0010 — Contrat du player : appairage, jeton, mise à jour en direct

- **Statut** : acceptée
- **Date** : 2026-11-30
- **Décidé par** : Ludovic Prieur, le 2026-11-30

## Contexte
L'ADR 0001 a fixé un player web unique en TypeScript compilé vers ES2017, et un contrat OpenAPI versionné (`/api/player/v1`). Les coquilles Android TV, Raspberry Pi et Windows ouvriront ce même player. Il reste à choisir comment l'appareil s'appaire, comment il prouve qui il est, comment il apprend qu'il doit se mettre à jour, et comment le contrat reste juste des deux côtés.

## Décision
- **Appairage** :
  - Le player demande un code (`POST /api/player/v1/pairing`, sans jeton, limité par adresse IP). Il reçoit le code à 6 chiffres, sa date d'expiration (30 min) et un **secret de demande** connu de lui seul.
  - Il interroge ensuite `GET /api/player/v1/pairing` avec ce secret, toutes les 3 secondes, jusqu'à apprendre que le code a été saisi.
  - Précision du 2026-12-01 : ce secret devient le jeton d'écran. Le serveur garde l'empreinte de la demande comme empreinte du jeton ; le jeton ne circule donc qu'une fois, à la demande du code.
  - Le code seul ne suffit donc pas à prendre le jeton d'un autre appareil.
  - Les codes en attente vivent dans une table `screens.pairing_requests` sans organisation : ils n'appartiennent à personne tant que personne ne les a saisis. C'est une exception notée au filtre global, comme les comptes. Les demandes expirées sont effacées.
- **Jeton d'écran** :
  - 32 octets aléatoires (le secret de la demande), envoyés une fois, puis dans l'en-tête `Authorization: Bearer`. Le serveur ne garde que leur empreinte SHA-256.
  - Retrouver l'écran par son jeton se fait sans filtre d'organisation, puis la requête entre dans l'organisation de l'écran, comme les liens d'invitation. C'est la seconde exception notée.
  - Supprimer l'écran rend le jeton inutile (401). Le player oublie alors le jeton et redemande un code.
- **État et signe de vie** :
  - `GET /api/player/v1/state` rend le nom de l'écran, la langue, la version à diffuser et les images (adresse, durée).
  - `POST /api/player/v1/heartbeat`, toutes les 30 secondes, envoie le type et la version du player et la version diffusée. Ce signe de vie sert aussi d'accusé de réception.
  - `GET /api/player/v1/media/{id}` rend une image de la liste diffusée, et rien d'autre.
- **Mise à jour en direct** :
  - **Server-Sent Events** sur `GET /api/player/v1/events`, lus par `fetch` pour pouvoir envoyer le jeton dans l'en-tête. Le serveur n'envoie qu'une chose : « nouvelle version N ».
  - Le player se reconnecte avec un délai croissant et interroge `state` toutes les 60 secondes en filet de sécurité.
  - En V1 il y a une seule instance du serveur, donc l'avis passe par la mémoire du serveur. Il faudra un relais (LISTEN/NOTIFY de PostgreSQL) le jour où il y aura plusieurs instances.
- **Contrat** :
  - Le document OpenAPI est produit par ASP.NET Core (`Microsoft.AspNetCore.OpenApi`) et rangé dans le dépôt (`contracts/player-v1.json`). Un test échoue s'il ne correspond plus au code, donc tout changement de contrat se voit dans la PR.
  - Les types TypeScript en sont générés par `openapi-typescript`.
  - Un changement incompatible crée `/api/player/v2` à côté de v1, qui reste servi.
- **Construction du player** :
  - TypeScript strict, compilé par **esbuild** vers ES2017, dans `src/Linkivi.Player` (Node 22 LTS, `npm ci`).
  - Le résultat est servi à `/player` par l'application. La CI installe Node et compile le player avant les tests.
  - La logique pure (rotation des images, délais de reconnexion) a des tests `node --test`. Le parcours complet est couvert par Playwright.
- **Coquilles** : elles chargent `/player` et peuvent poser `window.LinkiviShell = { type, version }` avant le chargement. Le player n'en a pas besoin pour fonctionner.

## Options écartées
- SignalR — il faut sa bibliothèque cliente dans le player, et des connexions plus lourdes pour un message d'une ligne. Les SSE passent partout en HTTP simple.
- `EventSource` natif — il ne peut pas envoyer d'en-tête, donc le jeton irait dans l'adresse et finirait dans les journaux.
- Sondage seul toutes les 10 secondes — publication lente et beaucoup de requêtes inutiles par écran.
- Écran créé dès la demande de code, comme dans le POC — des écrans fantômes, et une table d'écrans sans organisation.
- Jeton stocké en clair — une fuite de la base donnerait la main sur tous les écrans.
- Types TypeScript écrits à la main — ils divergeraient du serveur sans que rien ne le signale.

## Conséquences
- `scripts/verifier.ps1` et la CI compilent le player : Node 22 devient nécessaire en local pour tout vérifier.
- Le proxy du serveur (staging, prod) ne doit pas mettre en mémoire tampon `/api/player/v1/events`.
- Le cache hors ligne (service worker) viendra dans la 4e PR sans changer le contrat.
