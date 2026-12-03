# ADR 0019 — Applications désactivées par entreprise

- **Statut** : acceptée
- **Date** : 2026-12-03
- **Décidé par** : Ludovic Prieur (« oui pour tes recommandations tu peux coder », maquette `parametres-applications.html`, décisions 3, 5, 7 et 8)

## Contexte
L'onglet Réglages > Applications montre les applications de Linkivi et permet à une entreprise d'en désactiver : une application désactivée n'est plus proposée dans les listes. Les applications elles-mêmes sont du code (Image, Vidéo aujourd'hui) ; le catalogue montre aussi celles qui sont prévues, marquées « Bientôt ».

## Décision
- **Une table `playlists.disabled_applications`** (organisation, application), dans le module Listes, qui possède les applications (ADR 0009). Une ligne = une application désactivée pour cette entreprise. Sans ligne, l'application est activée : une nouvelle entreprise a tout d'office, et une application ajoutée plus tard à Linkivi arrive activée.
- Filtre global par organisation, comme toutes les tables.
- **Le catalogue** (applications et widgets prévus) est une liste fixe dans le code, avec les textes dans les fichiers de ressources ; rien n'est enregistré pour une application « Bientôt ».
- Désactiver ne touche jamais aux contenus : ils restent dans les listes, passent sur les écrans et restent modifiables. Seuls l'ajout par la colonne des applications et l'adresse `?add=` sont refusés.

## Options écartées
- Une table des applications **installées** (une ligne par application activée) : chaque nouvelle entreprise et chaque nouvelle application demanderaient de remplir la table.
- Un réglage JSON de l'entreprise dans le module Organisations : il devrait connaître les applications, qui appartiennent aux Listes.

## Conséquences
- La colonne des applications d'une liste et le refus d'ajout lisent la table (une petite requête par page).
- Quand une application payante ou partenaire arrivera (Store), il faudra peut-être une table des applications installées ; celle-ci restera valable pour les applications de base.
