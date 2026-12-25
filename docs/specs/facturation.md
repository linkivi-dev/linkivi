# Plans, facturation, paiement

- **Statut** : modèle des offres changé le 2026-12-12 (l'offre Free devient un essai de 7 jours) ; « Free » renommé « Essai » le 2026-12-19 ; achat par le client et paiement par carte (Stripe) validés en maquette le 2026-12-19 (règles 6 à 15, ADR 0038) ; limites par offre et stockage en plus validés le 2026-12-22 (règles 19 à 25, ADR 0042) ; pilotage à distance réservé à Pro le 2026-12-23 (règle 26)
- **Plan minimum** : Essai
- **Mode** : Simple et Expert
- **Maquettes** : `reglages-offre.html` et `admin-console-clients.html` (validées le 2026-12-12), `reglages-offre-achat.html` (validée le 2026-12-19), `medias-limites-par-offre.html` (validée le 2026-12-22) ; à reprendre du POC : `acquisition-plans.html`

## But
Choisir un plan, payer par écran et par mois ou par an, et ajouter des écrans sans démarche.

## Inventaire du POC
| Fonction du POC | Décision | Remarque |
|---|---|---|
| Plans Free, Essential, Pro, Enterprise ; fonctions réservées visibles mais verrouillées | simplifier | Quatre offres : **Essai** (essai de 7 jours), **Essentiel**, **Pro** et **On premise** (décision du 2026-12-12, qui remplace celles du 2026-11-30 et du 2026-12-09). Plus de limites de quantité ni de fonctions verrouillées. |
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
1. ~~Ce que Pro a de plus qu'Essentiel~~ : tranché le 2026-12-22, complété le 2026-12-23. Pro permet de piloter les écrans à distance (règle 26), accepte des vidéos plus lourdes et plus longues, et donne plus de stockage (règle 19).
2. Devise : CHF seulement pour l'instant (décision du 2026-12-19).
3. On premise : nom affiché, ce qui le distingue de Pro et facturation. Proposé dans les maquettes validées : mêmes fonctions que Pro, installé sur le serveur du client, licence annuelle hors Stripe ; à confirmer avant de coder.

## Règles
1. **Offres** (utilisateur, 2026-12-12, remplace la décision du 2026-12-09) : chaque entreprise a une offre parmi **Essai**, **Essentiel**, **Pro** et **On premise** (en anglais : Trial, Essential, Pro, On premise ; dans le code et la base, l'essai garde le nom technique `Free`). Essentiel, Pro et On premise n'ont **pas de fin** ; seul Essai est limité dans le temps.
2. **Essai** : un nouveau compte commence en Essai, pour **7 jours** par défaut, avec **toutes les fonctions de Pro** et pour seules limites celles de la règle 19 (décision du 2026-12-22, qui remplace « aucune limite de quantité » du 2026-12-12). Rien n'est prélevé. L'équipe Linkivi peut prolonger l'essai d'une entreprise depuis la console de la plateforme (`administration.md`).
3. **Pendant l'essai** : un bandeau rappelle au propriétaire et aux administrateurs les jours restants, avec le bouton « Choisir une offre ». Réglages › Offre montre l'offre et sa date de fin.
4. **Fin de l'essai sans offre payée** : l'entreprise est **suspendue**.
   - Les écrans affichent à la place du contenu, sur fond Nuit, « Compte suspendu » et « Contactez le responsable de cet écran. », avec le petit logo Linkivi en bas.
   - Le propriétaire et les administrateurs gardent l'accès **en lecture seule** : ils voient tout, ne peuvent rien créer, modifier, publier ni supprimer. Un bandeau en haut de chaque page dit que le compte est suspendu, avec « Choisir une offre ».
   - Les données sont **conservées 30 jours** après la fin de l'essai, puis supprimées. Le bandeau donne la date de suppression.
   - Payer une offre réactive l'entreprise aussitôt : l'accès complet revient, les écrans reprennent au prochain contact.
   - Les éditeurs et lecteurs voient une page « Accès suspendu » qui nomme le propriétaire à contacter.
   - Le propriétaire reçoit un e-mail de rappel 7 jours puis 1 jour avant la suppression.
   - Les boutons d'action restent à leur place, grisés.
4 bis. **Bandeau de l'essai** : sur chaque page, gris de J-7 à J-4, orange de J-3 à J-1, en gras le dernier jour (« Demain, le compte sera suspendu ») ; il ne se referme pas. La pastille de l'offre et les jours restants sont aussi en bas du menu latéral et dans le menu du compte.
4 ter. **Réglages › Offre** : onglet après Entreprise, visible par tous les rôles. Le propriétaire voit le montant et « Choisir une offre » ou « Changer d'offre » ; les autres voient l'offre sans montant ni bouton, avec le nom du propriétaire. Avant Stripe, « Choisir une offre » finit par « Contacter Linkivi » et le paiement par carte est marqué « Bientôt ». On premise affiche « Géré par votre service informatique ».
5. **Changer d'offre** : de deux façons (décision du 2026-12-19) : l'équipe Linkivi depuis la console de la plateforme (`administration.md`, règles 5 et 18), pour une offre offerte sans paiement ; le propriétaire en achetant Essentiel ou Pro depuis son compte (règles 6 à 15).

### Achat par le client (maquette `reglages-offre-achat.html`, validée le 2026-12-19 ; ADR 0038)
6. **Choisir une offre** : fenêtre du propriétaire, depuis le bandeau de l'essai ou Réglages › Offre. Deux cartes, Essentiel et Pro, avec le nom, le prix HT par écran et par mois et trois points : le stockage, le poids et la durée d'une vidéo, puis « Toutes les fonctions, sauf le pilotage des écrans à distance et l'application Page HTML » pour Essentiel, « Toutes les fonctions, avec le pilotage des écrans à distance » pour Pro (règles 19, 26 et 27). Choix « Par mois » ou « Par an » (« N mois offerts ») ; avec 0 mois offert, le paiement par an n'est pas proposé. Dessous : « <Entreprise> a N écrans connectés », le total HT (écrans × prix, au moins 1 écran) et le total TVA comprise. Pendant l'essai : « Votre essai continue : rien n'est prélevé avant le <fin de l'essai>. » On premise ne s'achète pas en ligne. « Continuer vers le paiement » ouvre la page de paiement.
7. **Paiement** : sur la page sécurisée de Stripe, hors de Linkivi, qui ne voit jamais la carte. **Carte de crédit seulement**, en **CHF**. Les prix sont **hors TVA** ; la TVA suisse (8,1 %) s'ajoute sur la facture (10 CHF HT = 10,81 CHF TTC). L'e-mail du propriétaire est prérempli ; la page demande la carte, le nom de l'entreprise et l'adresse de facturation. « Retour » ramène à Réglages › Offre sans rien changer.
8. **Acheter pendant l'essai** : l'offre s'active dès le paiement accepté ; le premier prélèvement a lieu à la fin de l'essai. Si l'essai finit dans moins de 2 jours, ou est déjà fini, le premier prélèvement a lieu tout de suite. Une entreprise suspendue à la fin de l'essai est réactivée aussitôt.
9. **Retour dans Linkivi** : tant que Stripe n'a pas confirmé, Réglages › Offre montre « Paiement reçu, activation en cours… » et se met à jour seule ; ensuite un message « Votre offre <offre> est active. »
10. **Offre payée** (propriétaire) : l'offre, « Payé par mois » ou « Payé par an », écrans facturés, montant HT par mois ou par an (et TTC), prochain prélèvement, carte (marque et 4 derniers chiffres). « Gérer l'abonnement » ouvre la page Stripe du client (changer de carte, factures, résilier). « Passer à Pro » en Essentiel, « Passer à Essentiel » en Pro. Les autres rôles voient l'offre sans montant ni bouton (règle 4 ter).
11. **Changer d'offre** : monter à Pro est immédiat, la différence pour les jours restants de la période est prélevée tout de suite (rien pendant l'essai) ; la fenêtre en donne une estimation. Descendre à Essentiel prend effet à l'échéance, sans remboursement : jusque-là, l'onglet Offre dit « Essentiel à partir du <date> » avec « Garder Pro ». Si les médias prennent plus de place que ce qu'Essentiel et le stockage en plus donnent, la fenêtre prévient sans bloquer : rien n'est supprimé, seul l'import s'arrête ; elle dit combien libérer ou ajouter.
12. **Écrans facturés** : les écrans connectés de l'entreprise, au moins 1. Linkivi met l'abonnement à jour dans les 5 minutes : un écran ajouté est facturé au prorata ; un écran supprimé baisse le montant au prochain prélèvement. Pour le propriétaire d'une entreprise qui paie, « Connecter un écran » dit : « Ce <N>e écran ajoute <prix> CHF HT par mois à votre abonnement, au prorata pour ce mois. »
13. **Paiement refusé** : un bandeau orange en haut de chaque page, pour le propriétaire (avec « Mettre à jour la carte », qui ouvre la page Stripe) et les administrateurs (sans bouton) : « Le paiement du <date> a échoué. Mettez à jour la carte avant le <date + 14 jours>, sinon le compte sera suspendu. » Passé ce délai, suspension comme à la fin de l'essai (règle 4, données gardées 30 jours). Payer réactive aussitôt.
14. **Résiliation** : depuis la page Stripe. L'offre court jusqu'à l'échéance ; l'onglet Offre dit « Résilié : jusqu'au <date> », avec « Reprendre l'abonnement ». À l'échéance, le compte est suspendu comme à la fin de l'essai (données gardées 30 jours) ; « Choisir une offre » le réactive.
15. **Prix** : réglés par l'équipe Linkivi dans la console (`administration.md`, règle 18) : prix HT par écran et par mois d'Essentiel et de Pro, mois offerts pour le paiement annuel (un an = prix × (12 − mois offerts)). Un nouveau prix vaut pour les nouveaux abonnements ; les entreprises déjà abonnées gardent le leur (décision du 2026-12-19).

16. **Compte et mode de Stripe** : la clé de Stripe se règle dans la console (`administration.md`, règle 19). Un abonnement n'existe que dans le compte et le mode (test ou production) où il a été pris : on ne change de compte ou de mode, et on ne débranche Stripe, que lorsqu'aucun abonnement payé par carte ne court. Les produits Essentiel et Pro et le taux de TVA sont recréés chez Stripe au premier achat après un changement de compte ou de mode. Console › Offres signale « Paiements en mode test » tant que la clé est de test, et « Stripe n'est pas branché » sans clé (décision du 2026-12-19).

### Rappels par e-mail (demande du 2026-12-21 ; forme : `comptes.md`, règle 28)
17. **Fin de l'essai** : le propriétaire reçoit un e-mail **2 jours** puis **1 jour** avant la fin de l'essai : « Votre essai Linkivi se termine le <date> », avec la date et l'heure de fin, ce qui se passe ensuite (compte suspendu, écrans sur « Compte suspendu », données gardées 30 jours puis supprimées) et le lien « choisissez une offre » vers Réglages › Offre. Rien si l'entreprise a pris une offre entre-temps. Un essai prolongé depuis la console reçoit à nouveau ses rappels pour la nouvelle date. Si les deux rappels tombent en même temps (essai créé avec une fin proche), un seul part.
18. **Paiement à venir** : le propriétaire d'une entreprise qui paie par carte reçoit un e-mail **7 jours** avant chaque prélèvement, et aussi **30 jours** avant pour un paiement annuel : « Prochain paiement Linkivi le <date> » (« Premier paiement… » à la fin de l'essai), avec l'offre, « payée par mois » ou « par an », le nombre d'écrans, le montant HT et TVA comprise, la carte et le lien vers Réglages › Offre pour changer de carte ou d'offre, ou résilier. Un passage à Essentiel qui attend l'échéance donne l'offre et le montant d'Essentiel. Rien pour un abonnement résilié ou dont un paiement a échoué. Le montant est celui des écrans facturés au moment de l'e-mail ; le stockage en plus y est compté et nommé.

### Limites par offre et stockage en plus (maquette `medias-limites-par-offre.html`, validée le 2026-12-22 ; ADR 0042)
19. **Trois limites par offre**, pour toute l'entreprise et jamais par écran : une vidéo jouée sur plusieurs écrans compte une fois. Valeurs de départ :

    | | Essai | Essentiel | Pro | On premise |
    |---|---|---|---|---|
    | Poids d'une vidéo | 500 Mo | 500 Mo | 2 Go | pas de limite d'offre |
    | Durée d'une vidéo | 5 min | 15 min | 60 min | pas de limite d'offre |
    | Stockage | 2 Go | 20 Go | 100 Go | pas de limite d'offre |

    Dans tous les cas, 2 Go et 2 heures au plus par vidéo (`medias.md`, règle 11). Le poids et la durée des vidéos distinguent Pro d'Essentiel, avec le pilotage à distance (règle 26). Les limites se règlent dans la console (`administration.md`, règle 18) et valent tout de suite pour tous les clients ; les médias déjà importés restent utilisables, même au-delà.
20. **Stockage en plus** : en Essentiel comme en Pro, par ajouts de 50 Go à 10 CHF HT par mois (taille et prix réglés dans la console), autant de fois que nécessaire. Il donne de la place, jamais des vidéos plus lourdes ou plus longues. Il est sur le même abonnement et la même carte ; en paiement par an, les mois offerts valent aussi pour lui. Un nouveau prix vaut pour les nouveaux ajouts ; ceux en cours gardent le leur.
21. **Ajouter** : Réglages › Offre montre une ligne « Stockage » et le bouton « Ajouter du stockage », qui ouvre la fenêtre « Stockage » : place utilisée, place comprise dans l'offre, « En plus » (− et +, par ajout), nouveau total, prix par mois, montant d'aujourd'hui au prorata et carte. L'ajout est immédiat ; pendant l'essai, rien n'est prélevé avant sa fin. En Essentiel, la fenêtre rappelle que des vidéos plus lourdes ou plus longues demandent Pro.
22. **Retirer** : dans la même fenêtre, en baissant « En plus ». Le retrait prend effet à la fin de la période payée, sans remboursement ; d'ici là la ligne « Stockage » le dit et remettre l'ancienne valeur l'annule. Le prix restant est proportionnel à la place gardée. Si les médias dépassent alors la place, rien n'est supprimé : seuls les imports sont bloqués.
23. **Qui achète** : le propriétaire, quand il paie par carte et que son abonnement est en règle (ni résilié, ni paiement refusé). Pendant l'essai, il choisit d'abord une offre. Pour une offre donnée par l'équipe Linkivi, sans carte, le stockage en plus se donne depuis la console, sans paiement (`administration.md`, règle 5 bis) ; la ligne « Stockage » propose « Contacter Linkivi ».
24. **Changer d'offre** : le stockage en plus reste entièrement, en montant comme en descendant. Il s'arrête avec l'abonnement.
25. **Place utilisée** : voir `medias.md`, règle 10.

### Fonctions réservées à Pro (décisions du 2026-12-23 et du 2026-12-25)
26. **Piloter les écrans à distance** (`ecrans.md`, règles 52 à 61) : en Pro, pendant l'essai (qui a toutes les fonctions de Pro, règle 2) et en On premise. En Essentiel, l'onglet « À distance » d'un écran explique la fonction et propose au propriétaire « Passer à Pro » ; rien ne s'arrête sur les écrans quand on descend à Essentiel. La mise à jour des players (`ecrans.md`, règles 62 à 68) est dans toutes les offres.
27. **Application Page HTML** (`applications.md`, règles 139 à 150) : en Pro, pendant l'essai et en On premise. En Essentiel, elle est visible dans le Store avec la pastille « Pro » et « Voir les offres » ; rien ne s'arrête sur les écrans quand on descend à Essentiel, mais les pages ne se modifient plus.

Écarts du code (brique `brique/offres-free-essai`, ADR 0033) :
- En lecture seule, les boutons qui modifient sont retirés et non grisés : le propriétaire et les administrateurs voient tout (y compris Membres, Zones, Entreprise et Journal), sans bouton pour modifier ; le formulaire Entreprise est désactivé.
- Pas de montant : les prix ne sont pas encore fixés. La pastille du menu du compte n'est pas codée ; celle du bas du menu latéral l'est.
- Un écran déjà allumé passe à « Compte suspendu » au plus tard une minute après la suspension (il redemande son état chaque minute) ; un écran en veille programmée, à son réveil.
- Pendant une suspension, les publications planifiées attendent : elles partent dès la réactivation. Une invitation envoyée avant la suspension reste valable.
- Une entreprise passée à une offre payante est réactivée au plus tard 5 minutes après, quelle que soit la façon dont l'offre a changé.

Écarts du code (achat par carte, ADR 0038) :
- La carte comme seul moyen de paiement se règle dans le tableau de bord Stripe, pas dans le code.
- Le nombre d'écrans facturés est envoyé à Stripe au plus tard 5 minutes après le changement.
- Après le paiement, l'onglet Offre attend la confirmation de Stripe (« Paiement en cours de confirmation… », page rechargée toutes les 3 s).

## Parcours
À rédiger une fois l'inventaire validé.

## Cas limites et erreurs
À rédiger une fois l'inventaire validé.

## Droits
Propriétaire : voit et gère l'abonnement, seul à acheter ou changer d'offre. Administrateur et Éditeur : connectent un écran sans voir le montant. Entreprise suspendue : propriétaire et administrateurs en lecture seule (règle 4).

## Dépendances
Dépend de : `organisations`, `ecrans` (comptage). Expose : plan courant à tous les modules.

## Hors périmètre
- Commissions revendeurs
- Pour plus tard : console de la plateforme sur admin.linkivi.duckdns.org

## Vérifications réelles
- Stockage en plus avec un vrai compte Stripe en mode test : deuxième ligne de l'abonnement, prorata, retrait à l'échéance, facture (ADR 0042)
- Paiement réel par carte via Stripe en mode production (compte Stripe, clés, point de notification, portail client : ADR 0038)
