# ADR 0044 — Les tableaux Google Sheets : des valeurs lues par le serveur, dessinées par l'écran

- **Statut** : acceptée (2026-12-22)
- **Date** : 2026-12-22
- **Décidé par** : Ludovic Prieur (maquette `applications-google.html`, recommandations 5 et 9 validées le 2026-12-22) ; schéma proposé par Claude

## Contexte
Google Sheets montre un tableau dont les valeurs changent dans la journée (`applications.md`, règle 128). Les nouvelles valeurs doivent arriver sur les écrans sans « Publier », alors que Google Slides passe par une copie en images et attend « Publier » (ADR 0043).

## Décision
- **Même modèle que Flux RSS** (ADR 0024) : la liste publiée ne garde que les **réglages** (fichier, onglet, plage, apparence) ; les **valeurs** sont lues par le serveur et demandées à part par l'écran.
- **Lecture** par Google Sheets API v4 (`spreadsheets.get` avec `ranges` et `fields`), avec l'accès `drive.file` déjà accordé : textes tels que Google les affiche, couleurs, gras, alignement. Au plus 200 lignes et 20 colonnes, l'onglet est retrouvé par son identifiant stable (il peut être renommé).
- **Au plus une lecture toutes les 10 minutes par tableau**, à la demande d'un écran ; une minute pour les fenêtres du back-office. Une table **`google.tables`** garde les dernières valeurs, l'heure de lecture et la raison d'un échec : un écran garde son tableau quand Google ne répond pas. Un tableau que personne ne demande depuis 30 jours est effacé, sauf si Google ne le donne plus. Drive est interrogé avant chaque lecture : Sheets donne encore les cellules d'un fichier mis à la corbeille.
- **Contrat du player** (ajout, version inchangée) : `PlayerImage.table` (adresse, titre, apparence, lignes et durée par page) et `GET /api/player/v1/tables/{key}`, réservé à l'écran qui montre ce tableau. La clé est une empreinte : elle ne dit rien du fichier. Un player qui ne connaît pas `table` saute le contenu.
- **Dessin dans le player** (`src/sheet`), le même dans l'aperçu de la fenêtre. L'écran garde les dernières valeurs sur l'appareil.
- `files` gagne le type de fichier et ses onglets ; `IGoogleSheets` rejoint les contrats du module.

## Options écartées
- Une image du tableau faite par le serveur : il faudrait un navigateur sur le serveur, et une nouvelle image à chaque valeur.
- La page de Google dans l'écran (« Publier sur le Web ») : publique, illisible de loin, rien hors ligne.
- Export en CSV : sans couleurs ni formats, un seul onglet.

## Conséquences
- Une migration `AddGoogleSheets` ; les fichiers déjà choisis deviennent des présentations, rien n'est perdu.
- Chez Google, activer en plus **Google Sheets API** avant de proposer l'application.
- Les graphiques, images et cases à cocher dessinées ne sont pas repris.
- Une valeur modifiée arrive au plus une douzaine de minutes après sur un écran en ligne.
