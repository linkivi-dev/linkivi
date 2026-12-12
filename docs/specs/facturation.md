# Plans, facturation, paiement

- **Statut** : modèle des offres changé le 2026-12-12 (Free devient un essai de 7 jours) ; paiement à venir
- **Plan minimum** : Free
- **Mode** : Simple et Expert
- **Maquettes** : `reglages-offre.html` et `admin-console-clients.html` (validées le 2026-12-12) ; à reprendre du POC : `acquisition-plans.html`

## But
Choisir un plan, payer par écran et par mois ou par an, et ajouter des écrans sans démarche.

## Inventaire du POC
| Fonction du POC | Décision | Remarque |
|---|---|---|
| Plans Free, Essential, Pro, Enterprise ; fonctions réservées visibles mais verrouillées | simplifier | Quatre offres : **Free** (essai de 7 jours), **Essentiel**, **Pro** et **On premise** (décision du 2026-12-12, qui remplace celles du 2026-11-30 et du 2026-12-09). Plus de limites de quantité ni de fonctions verrouillées. |
| Prix par écran et par mois, remise annuelle | garder | Montants réglés par la plateforme. |
| Moteur maison : date anniversaire, prorata, renouvellements, paiements enregistrés à la main | abandonner | Définitif : confié à Stripe Billing (Checkout, portail client, quantité = nombre d'écrans). |
| Paiement simulé | simplifier | Devient le faux fournisseur Stripe des tests et du staging. |
| Écrans facturés = écrans appairés ; écran ajouté facturé au prorata | garder | Prorata calculé par Stripe. |
| Pendant l'essai, rien n'est prélevé | garder |  |
| Passage à un plan inférieur à l'échéance, résiliation | garder | Par le portail Stripe. |
| Blocage pour défaut de paiement | garder |  |
| Commission et versement des revendeurs | abandonner | Hors V1 (décision du 2026-11-30). Suit la marque blanche. |
| Licence pour une instance sur site, vérification en ligne | simplifier | Offre **On premise** (2026-12-12) ; facturation et vérification de licence à définir. |

## Questions ouvertes
1. Contenu d'Essentiel et de Pro, prix : à définir avec Stripe.
2. Devise : CHF seulement ?
3. On premise : nom affiché, ce qui le distingue de Pro et facturation. Proposé dans les maquettes validées : mêmes fonctions que Pro, installé sur le serveur du client, licence annuelle hors Stripe ; à confirmer avant de coder.

## Règles
1. **Offres** (utilisateur, 2026-12-12, remplace la décision du 2026-12-09) : chaque entreprise a une offre parmi **Free**, **Essentiel**, **Pro** et **On premise** (noms identiques en français et en anglais). Essentiel, Pro et On premise n'ont **pas de fin** ; seul Free est limité dans le temps.
2. **Free = essai** : un nouveau compte commence en Free, pour **7 jours** par défaut, avec **toutes les fonctions de Pro** et aucune limite de quantité. Rien n'est prélevé. L'équipe Linkivi peut prolonger Free d'une entreprise depuis la console de la plateforme (`administration.md`).
3. **Pendant Free** : un bandeau rappelle au propriétaire et aux administrateurs les jours restants, avec le bouton « Choisir une offre ». Réglages › Offre montre l'offre et sa date de fin.
4. **Fin de Free sans offre payée** : l'entreprise est **suspendue**.
   - Les écrans affichent à la place du contenu, sur fond Nuit, « Compte suspendu » et « Contactez le responsable de cet écran. », avec le petit logo Linkivi en bas.
   - Le propriétaire et les administrateurs gardent l'accès **en lecture seule** : ils voient tout, ne peuvent rien créer, modifier, publier ni supprimer. Un bandeau en haut de chaque page dit que le compte est suspendu, avec « Choisir une offre ».
   - Les données sont **conservées 30 jours** après la fin de Free, puis supprimées. Le bandeau donne la date de suppression.
   - Payer une offre réactive l'entreprise aussitôt : l'accès complet revient, les écrans reprennent au prochain contact.
   - Les éditeurs et lecteurs voient une page « Accès suspendu » qui nomme le propriétaire à contacter.
   - Le propriétaire reçoit un e-mail de rappel 7 jours puis 1 jour avant la suppression.
   - Les boutons d'action restent à leur place, grisés.
4 bis. **Bandeau de Free** : sur chaque page, gris de J-7 à J-4, orange de J-3 à J-1, en gras le dernier jour (« Demain, le compte sera suspendu ») ; il ne se referme pas. La pastille de l'offre et les jours restants sont aussi en bas du menu latéral et dans le menu du compte.
4 ter. **Réglages › Offre** : onglet après Entreprise, visible par tous les rôles. Le propriétaire voit le montant et « Choisir une offre » ou « Changer d'offre » ; les autres voient l'offre sans montant ni bouton, avec le nom du propriétaire. Avant Stripe, « Choisir une offre » finit par « Contacter Linkivi » et le paiement par carte est marqué « Bientôt ». On premise affiche « Géré par votre service informatique ».
5. **Changer d'offre** : en attendant Stripe, l'équipe Linkivi change l'offre d'une entreprise depuis la console de la plateforme (`administration.md`).

Écarts du code (brique `brique/offres-free-essai`, ADR 0033) :
- En lecture seule, les boutons qui modifient sont retirés et non grisés : le propriétaire et les administrateurs voient tout (y compris Membres, Zones, Entreprise et Journal), sans bouton pour modifier ; le formulaire Entreprise est désactivé.
- Pas de montant : les prix ne sont pas encore fixés. La pastille du menu du compte n'est pas codée ; celle du bas du menu latéral l'est.
- Un écran déjà allumé passe à « Compte suspendu » au plus tard une minute après la suspension (il redemande son état chaque minute) ; un écran en veille programmée, à son réveil.
- Pendant une suspension, les publications planifiées attendent : elles partent dès la réactivation. Une invitation envoyée avant la suspension reste valable.
- Une entreprise passée à une offre payante est réactivée au plus tard 5 minutes après, quelle que soit la façon dont l'offre a changé.

## Parcours
À rédiger une fois l'inventaire validé.

## Cas limites et erreurs
À rédiger une fois l'inventaire validé.

## Droits
Propriétaire : voit et gère l'abonnement. Administrateur et Éditeur : connectent un écran sans voir le montant. Entreprise suspendue : propriétaire et administrateurs en lecture seule (règle 4).

## Dépendances
Dépend de : `organisations`, `ecrans` (comptage). Expose : plan courant à tous les modules.

## Hors périmètre
- Commissions revendeurs
- Pour plus tard : console de la plateforme sur admin.linkivi.duckdns.org

## Vérifications réelles
- Paiement réel par carte via Stripe en mode production
