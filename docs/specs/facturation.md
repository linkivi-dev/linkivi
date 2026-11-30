# Plans, facturation, paiement

- **Statut** : inventaire fait (à valider)
- **Plan minimum** : Essential
- **Mode** : Simple et Expert
- **Maquettes** : à reprendre du POC : `acquisition-plans.html`

## But
Choisir un plan, payer par écran et par mois ou par an, et ajouter des écrans sans démarche.

## Inventaire du POC
| Fonction du POC | Décision | Remarque |
|---|---|---|
| Plans Free, Essential, Pro, Enterprise ; fonctions réservées visibles mais verrouillées | simplifier | Deux plans seulement : **Essential** et **Pro** (décision du 2026-11-30). En V1, toutes les fonctions sont dans les deux plans ; le mécanisme « fonction réservée au plan Pro » existe mais ne verrouille rien. |
| Prix par écran et par mois, remise annuelle | garder | Montants réglés par la plateforme. |
| Moteur maison : date anniversaire, prorata, renouvellements, paiements enregistrés à la main | abandonner | Définitif : confié à Stripe Billing (Checkout, portail client, quantité = nombre d'écrans). |
| Paiement simulé | simplifier | Devient le faux fournisseur Stripe des tests et du staging. |
| Écrans facturés = écrans appairés ; écran ajouté facturé au prorata | garder | Prorata calculé par Stripe. |
| Pendant l'essai, rien n'est prélevé | garder |  |
| Passage à un plan inférieur à l'échéance, résiliation | garder | Par le portail Stripe. |
| Blocage pour défaut de paiement | garder |  |
| Commission et versement des revendeurs | abandonner | Hors V1 (décision du 2026-11-30). Suit la marque blanche. |
| Licence pour une instance sur site, vérification en ligne | abandonner | Définitif pour l'instant : pas d'instance sur site. |

## Questions ouvertes
1. Contenu de chaque plan : à définir après la V1. Aucun prix à fixer pour l'instant (décision du 2026-11-30).
2. Devise : CHF seulement ?

## Règles
À rédiger une fois l'inventaire validé.

## Parcours
À rédiger une fois l'inventaire validé.

## Cas limites et erreurs
À rédiger une fois l'inventaire validé.

## Droits
Propriétaire : voit et gère l'abonnement. Administrateur et Éditeur : connectent un écran sans voir le montant.

## Dépendances
Dépend de : `organisations`, `ecrans` (comptage). Expose : plan courant à tous les modules.

## Hors périmètre
- Commissions revendeurs
- Instance sur site

## Vérifications réelles
- Paiement réel par carte via Stripe en mode production
