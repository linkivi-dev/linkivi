# ADR 0038 — Le client paie son offre par carte, avec Stripe

- **Statut** : acceptée (2026-12-19)
- **Date** : 2026-12-19
- **Décidé par** : Ludovic Prieur (maquette `reglages-offre-achat.html` validée le 2026-12-19 avec ses 13 décisions ; « le prix des plans doit être des paramètres dans le BO », « que des prix CHF », « carte de crédit via Stripe », prix hors TVA) ; mise en œuvre proposée par Claude

## Contexte
Jusqu'ici, « Choisir une offre » finit par « Contacter Linkivi » et seule l'équipe change l'offre d'un client, dans la console (ADR 0033). Le client doit pouvoir passer lui-même à Essentiel ou à Pro et payer par carte (`facturation.md`, règles 6 à 15). La spec a déjà écarté un moteur de facturation maison : Stripe Billing tient l'abonnement, la quantité (le nombre d'écrans), le prorata, les relances et les factures.

## Décision
- **Bibliothèque** : `Stripe.net` (SDK officiel), dans le module `Linkivi.Organizations` seulement, derrière l'interface interne `IPaymentProvider`. Deux fournisseurs : `StripePaymentProvider` (vrai) et `FakePaymentProvider` (tests, démo, poste de développement), choisis par `Billing:Source` (`Stripe` par défaut, `Fake` pour les tests et le poste de développement). Avec `Fake`, « Continuer vers le paiement » mène à une page de paiement factice de Linkivi qui simule ce que Stripe renverrait. Sans clé Stripe sur le serveur, « Choisir une offre » garde « Contacter Linkivi » : on ne peut jamais obtenir une offre sans payer.
- **Clés** : `Stripe:SecretKey` et `Stripe:WebhookSecret` dans les variables d'environnement du serveur (`Stripe__SecretKey`, `Stripe__WebhookSecret`), comme le SMTP : ce sont des clés d'argent, pas une intégration de la console.
- **Prix** : réglés dans la console (Console › Offres), table `organizations.billing_settings` (une seule ligne, sans organisation, lue par le serveur et le super-administrateur seulement) : prix HT par écran et par mois d'Essentiel et de Pro, en CHF, et mois offerts pour le paiement annuel. Aucun objet « Price » n'est tenu à la main chez Stripe : chaque abonnement est créé avec un prix en ligne (`price_data`) calculé à ce moment-là. Les produits « Linkivi Essentiel » et « Linkivi Pro » et le taux de TVA (8,1 %, hors prix) sont créés chez Stripe au premier besoin et leurs identifiants gardés dans `billing_settings`.
- **Prix figé** : l'abonnement garde le prix du jour où il a été pris (décision du 2026-12-19). Changer de quantité ou d'offre reprend le prix figé de l'abonnement pour la même offre, le prix du jour pour une autre offre.
- **Abonnement d'une entreprise** : table `organizations.subscriptions` (une ligne par entreprise, filtrée par organisation) : identifiants Stripe du client et de l'abonnement, offre, période (mois ou an), prix figé, écrans facturés, début et fin de la période, carte (marque et 4 derniers chiffres), état, paiement refusé depuis, fin demandée (résiliation), offre prévue à l'échéance. `organizations.organizations.plan` reste la seule source des fonctions.
- **Notifications** : `POST /billing/stripe` reçoit les événements de Stripe, vérifie leur signature, relit l'abonnement chez Stripe et le recopie dans `subscriptions`, puis met l'offre de l'entreprise à jour. L'entreprise est retrouvée par la métadonnée `organization_id` posée à la création. Un même événement reçu deux fois ne change rien de plus.
- **Écrans facturés** : la tâche de fond des offres (toutes les 5 minutes) compare les écrans de chaque entreprise abonnée (nouveau contrat `IScreenCount` de `Linkivi.Screens.Contracts`) et met la quantité à jour chez Stripe : au prorata quand elle monte, au prochain prélèvement quand elle baisse, au moins 1.
- **Descendre à Essentiel** : l'abonnement passe tout de suite au prix d'Essentiel chez Stripe, sans prorata, donc dès la prochaine facture ; Linkivi garde Pro jusqu'à la fin de la période, puis la tâche de fond applique Essentiel.
- **Fin d'un abonnement** (paiement refusé 14 jours, ou résiliation arrivée à échéance) : nouvelle valeur `PaymentEnded` de `Suspension`, mêmes effets que `FreeEnded` (lecture seule, écrans « Compte suspendu », données supprimées 30 jours après, rappels). Payer de nouveau réactive.

## Options écartées
- Prix tenus chez Stripe et recopiés dans Linkivi — deux endroits pour la même valeur ; l'utilisateur veut les régler dans la console.
- Stripe Tax — demande une inscription fiscale et des réglages chez Stripe ; un taux fixe de TVA suisse suffit tant que les prix sont en CHF.
- Abonnements planifiés de Stripe (« subscription schedules ») pour descendre à Essentiel — plus lourds qu'un changement de prix sans prorata.
- Synchroniser la quantité à chaque connexion d'écran — demande un appel du module Écrans vers la facturation ; 5 minutes de retard ne coûtent rien au client.

## Conséquences
- Avant la mise en ligne : un compte Stripe, ses clés sur le serveur, l'adresse `https://<serveur>/billing/stripe` déclarée comme point de notification, le portail client activé (changer de carte, factures, résilier ; changement d'offre désactivé). Noté dans `docs/verifications-reelles.md`.
- Les notifications de Stripe exigent une adresse publique : le paiement réel attend le serveur ou le VPS ; tout le reste se teste avec le faux fournisseur.
- La console ne change plus l'offre d'un client qui paie par carte (`administration.md`, règle 5).
