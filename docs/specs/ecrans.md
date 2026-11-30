# Écrans, appairage, murs, état en ligne

- **Statut** : inventaire fait (à valider)
- **Plan minimum** : Essential
- **Mode** : Simple et Expert
- **Maquettes** : à reprendre du POC : `ecran-carte-allegee.html`, `ajout-ecran-fausses-listes.html`

## But
Relier un appareil à l'organisation en quelques secondes, savoir à tout moment si chaque écran diffuse bien la dernière version, et régler son format.

## Inventaire du POC
| Fonction du POC | Décision | Remarque |
|---|---|---|
| Appairage par code à 6 chiffres affiché par le player, saisi dans le back-office | garder | Cœur de la tranche verticale n° 1. Le code identifie l'organisation. |
| Jeton d'écran stocké sur l'appareil après l'appairage | garder |  |
| Assistant « Connecter un écran » en 4 étapes (code, nom, liste, format) | simplifier | Trois étapes : code, nom et zone, liste diffusée. |
| Associer un nouveau code à un écran existant (changer d'appareil) | garder | Jamais essayé dans le POC. |
| États En ligne / Mise à jour / Hors ligne (90 s sans signe de vie) | garder |  |
| Révision attendue = liste publiée + format + fuseau + réglages ; tout changement réveille l'écran | garder |  |
| Format : matériel (libellé), orientation, résolution ; changement à chaud | garder |  |
| Résolution réelle remontée par l'appareil | garder |  |
| Carte écran (aperçu, liste diffusée, état, dernier contact) | simplifier | Partir de la dernière version allégée ; une seule carte. |
| Page Écrans : en ligne et hors ligne séparés, filtre, recherche | garder |  |
| Vue arborescence aire › zone › écran | abandonner | Hors V1 ; pas d'aires en V1. |
| Dossiers d'écrans | abandonner | Hors V1 (décision du 2026-11-30). Les zones suffisent à ranger. |
| Écran découpé en 2 ou 3 zones, une liste par zone | abandonner | Hors V1, premier candidat au retour. |
| Murs d'écrans (grille, identification, réorganiser, dissoudre) | abandonner | Hors V1 (plan Pro). |
| Lecture synchronisée entre écrans d'une zone | abandonner | Hors V1 ; le principe (position déduite de l'heure du serveur) est à conserver pour plus tard. |
| Commandes à distance : pause, recharger, redémarrer, éteindre l'écran, aperçu du direct | abandonner | Hors V1 (plan Pro) ; capture jamais vérifiée sur un vrai boîtier. |
| Batterie et santé de l'appareil | abandonner | Hors V1. |
| Écran ajouté chez un abonné : prorata payé avant l'appairage | simplifier | Délégué à Stripe (quantité d'écrans), voir `facturation.md`. |
| Code du menu de l'écran, un par organisation, ancien code valable 24 h | simplifier | Garder un code par organisation ; voir `players.md`. |
| Écrans de test sur un PC (plusieurs écrans sur un poste) | abandonner | Hors V1 ; le player web dans un onglet suffit. |

## Questions ouvertes
1. Faut-il un nombre d'écrans maximum pendant l'essai ?

## Règles
À rédiger une fois l'inventaire validé.

## Parcours
À rédiger une fois l'inventaire validé.

## Cas limites et erreurs
À rédiger une fois l'inventaire validé.

## Droits
Propriétaire et Administrateur : tous les écrans. Éditeur : appaire et gère les écrans de ses zones. Lecteur : voit les écrans de ses zones.

## Dépendances
Dépend de : `organisations`, `listes` (liste diffusée), `players` (contrat d'appairage et de révision). Expose : état des écrans aux modules `notifications`, `statistiques`, `administration`.

## Hors périmètre
- Écran découpé
- Murs
- Lecture synchronisée
- Commandes à distance

## Vérifications réelles
- Appairage sur un vrai boîtier Android TV
- Passage Hors ligne puis En ligne après une vraie coupure réseau
