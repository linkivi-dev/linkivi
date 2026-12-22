# ADR 0042 — Limites par offre et stockage en plus sur l'abonnement

- **Statut** : proposée (2026-12-22)
- **Date** : 2026-12-22
- **Décidé par** : Ludovic Prieur (« ok pour tes recommandations », 2026-12-22, maquette `medias-limites-par-offre.html`) ; schéma proposé par Claude

## Contexte
Chaque offre a maintenant un poids et une durée de vidéo au plus, et un stockage (`facturation.md`, règle 19). Le propriétaire peut acheter du stockage en plus, autant de fois que nécessaire, sur l'abonnement par carte existant (ADR 0038), qui n'avait qu'une ligne : les écrans.

## Décision
- **Limites** : dans la ligne unique `billing_settings` (Mo, minutes, Go par offre ; taille et prix d'un ajout). Le module Organisations les expose par `IOfferLimits` (limites de l'entreprise courante, stockage acheté et offert compris ; limites des offres ; ce que la personne peut acheter). `null` = pas de limite d'offre (On premise). Les plafonds techniques de `ImportLimits` (2 Go, 2 h) restent au-dessus.
- **Contrôle** : un seul endroit, l'import du module Médias (médiathèque, fichiers gardés avec un contenu, Canva, Immich). `IImportRules` donne aux autres modules ce qui est refusable avant une copie et la phrase à montrer. Le navigateur vérifie d'abord, pour ne rien envoyer d'inutile ; il ne fait jamais foi.
- **Place utilisée** : somme des tailles en base, une vidéo en conversion comptant pour son poids envoyé. Pas de compteur à tenir à jour. Deux imports simultanés peuvent dépasser de peu : accepté.
- **Achat** : une deuxième ligne sur l'abonnement Stripe, produit « Linkivi Stockage en plus », **quantité 1** et pour prix le total du stockage en plus. Des ajouts faits à des prix différents tiennent ainsi dans une seule ligne ; un retrait garde une part proportionnelle du prix. Les Go et le prix par mois sont dans les métadonnées de l'abonnement, comme l'offre. Une ligne dont le prix ne change pas n'est pas renvoyée à Stripe, pour ne pas créer de prorata inutile.
- **Ajout** : prorata prélevé tout de suite. **Retrait** : Stripe facture le nouveau total dès le prochain prélèvement, sans prorata ; Linkivi garde la place jusqu'à l'échéance (`next_storage_gigabytes`), comme le passage à Essentiel. Ajouter alors qu'un retrait attend annule d'abord le retrait, sinon la place déjà payée le serait deux fois.
- **Stockage offert** : colonne `given_storage_gigabytes` de l'entreprise, réglée dans la console, hors Stripe.

## Options écartées
- Une ligne Stripe par ajout — une liste à tenir et à retirer dans l'ordre, pour une facture plus longue.
- Quantité = nombre d'ajouts — un seul prix par ligne : impossible de garder l'ancien prix des ajouts en cours.
- Un abonnement séparé pour le stockage — deux prélèvements, deux échéances.
- Un compteur d'octets par entreprise — peut se décaler des fichiers.

## Conséquences
- Un changement en attente (offre ou retrait) s'applique dès que Stripe annonce la nouvelle période, et non plus seulement au passage de la tâche de fond : si l'avis arrivait avant elle, le changement attendait une période de plus.
- Migration `AddOfferLimits` : les entreprises existantes prennent les limites de leur offre à la mise en service ; leurs médias ne changent pas.
- À vérifier avec un vrai compte Stripe en mode test (`verifications-reelles.md`).
- Complète l'ADR 0038 et remplace, dans l'ADR 0033, l'absence de limite de quantité.
