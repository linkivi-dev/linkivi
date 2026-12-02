# ADR 0016 — Page d'accueil et journal d'activité partagé

- **Statut** : proposée
- **Date** : 2026-12-02
- **Décidé par** : à valider par Ludovic Prieur (découle de la maquette `accueil-tableau-de-bord.html`, décisions 9 et 10, validées le 2026-12-02)

## Contexte
L'accueil réunit des informations de quatre modules : écrans, listes, médias et organisations. Il montre aussi l'activité récente sur les médias, les listes et les écrans ; la décision 9 veut un seul journal, celui de Réglages > Journal, qui ne notait jusque-là que les membres et les zones (ADR 0008). Un module ne lit jamais les tables d'un autre (ADR 0004).

## Décision
- **Contrat `IActivityJournal`** dans `Linkivi.Organizations.Contracts` : les modules Médias, Listes et Écrans y écrivent une ligne (`Activity`) après la modification qu'elle décrit ; l'accueil y lit les dernières lignes visibles par la personne. Les lignes restent dans `organizations.journal_entries`, avec les mêmes 12 mois de conservation et les nouvelles actions nommées comme `ActivityKind`.
- **Pas de transaction commune** : la ligne est enregistrée par son propre contexte, juste après la modification. Une panne entre les deux laisse une modification sans ligne, jamais une ligne sans modification.
- **Regroupement** : imports successifs, et modifications d'une même liste, par la même personne en moins de 15 minutes font une seule ligne.
- **Zones** : une ligne sur des écrans garde les zones de ces écrans ; elle n'apparaît à l'accueil que pour qui voit l'une d'elles.
- **Lecture des autres modules** : chaque module expose une interface publique de résumé (`IScreenOverview`, `IPlaylistOverview`, `IMediaOverview`) que seul l'hôte (la page d'accueil) utilise, comme `IScreenPublication` pour la marque du menu.

## Options écartées
- Un journal par module : quatre tables et une fusion à l'affichage, contre la décision 9.
- Écrire la ligne dans la même transaction : il faudrait partager un contexte entre schémas, contraire à l'ADR 0004.
- Une ligne par modification d'une liste : chaque contenu déplacé ou réglé noierait le journal.

## Conséquences
- Réglages > Journal montre aussi ces lignes, avec les mêmes textes que l'accueil.
- Un nouveau module qui veut figurer dans l'activité ajoute une valeur à `ActivityKind` et ses textes.
