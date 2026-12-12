# ADR 0029 — Offres et limites : Free, Essentiel, Pro

- **Statut** : remplacée par l'ADR 0033 (2026-12-12)
- **Date** : 2026-12-09
- **Décidé par** : Ludovic Prieur (analyse « Linkivi : analyse du pack Free », 2026-12-09 : « Un seul écran dans le free avec 150 Mo et 30 médias max… Pour le reste ok avec tes recommandations », puis « peux-tu implémenter la règle des plans free ») ; mise en œuvre proposée par Claude

## Contexte
La V1 devient l'offre gratuite Free, avec des limites ; Essentiel et Pro viendront avec Stripe. Le code ne connaissait aucune offre. Il faut une offre par entreprise, lue par plusieurs modules, et des limites tenues par le serveur, pas seulement par les pages.

## Décision
- **Où** : l'offre est une colonne `plan` (texte `Free`, `Essential`, `Pro`) de `organizations.organizations`. Le contrat `Linkivi.Organizations.Contracts` expose `Plan`, `PlanLimits` (une seule table des limites, `PlanLimits.For`) et `IPlanLimits.CurrentAsync`, lu une fois par requête. Les modules Médias, Écrans et Listes comptent eux-mêmes ce qu'ils possèdent et comparent à `PlanLimits`.
- **Nouveaux comptes** : Free, sauf si le serveur dit autre chose (`Plans__NewAccounts`). Les tests automatiques démarrent en Essential et passent en Free là où ils l'éprouvent.
- **Comptes existants** : la migration `AddPlans` les met en Essential : ils gardent tout ce qu'ils avaient.
- **Contrôles** : à l'import (fichier par fichier, une seule addition à la fois par entreprise sur ce serveur), à la retouche, à la connexion d'un écran, à la création d'une liste, d'une composition (enregistrement et « Dupliquer ») et d'une scène. Une limite atteinte refuse avec un message ; rien n'est jamais supprimé.
- **Changer d'offre** : en attendant la console de la plateforme (admin.linkivi.duckdns.org, brique à venir) et Stripe, une requête SQL sur le serveur.

## Options écartées
- Limites dans la configuration du serveur — une offre est une règle produit ; un seul fichier de code la rend testable et lisible.
- Un module « Facturation » dès maintenant — rien à facturer avant Stripe ; la colonne suffit et migrera.
- Verrou en base (advisory lock) pour les imports simultanés — un seul serveur aujourd'hui ; à revoir si Linkivi tourne sur plusieurs instances.

## Conséquences
- Toute nouvelle création d'un objet limité doit passer par le contrôle de son module ; les tests `FreePlanTests` le prouvent pour chaque limite.
- La taille d'une vidéo en conversion compte pour le fichier envoyé, puis pour le fichier converti : une conversion peut dépasser légèrement la limite.
- Le passage d'Essentiel à Free (abonnement arrêté) n'existe pas encore ; ses règles (écrans en pause, scènes en lecture seule) viendront avec Stripe.
