# Plans, facturation, paiement

- **Statut** : offre Free validée le 2026-12-09 (analyse « Linkivi : analyse du pack Free ») ; paiement à venir
- **Plan minimum** : Free
- **Mode** : Simple et Expert
- **Maquettes** : à reprendre du POC : `acquisition-plans.html`

## But
Choisir un plan, payer par écran et par mois ou par an, et ajouter des écrans sans démarche.

## Inventaire du POC
| Fonction du POC | Décision | Remarque |
|---|---|---|
| Plans Free, Essential, Pro, Enterprise ; fonctions réservées visibles mais verrouillées | simplifier | Trois offres : **Free**, **Essentiel** et **Pro** (décision du 2026-12-09, qui remplace celle du 2026-11-30). Free a des limites ; Essentiel et Pro n'en ont pas pour l'instant. |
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
1. Contenu d'Essentiel et de Pro, prix : à définir avec Stripe. Les applications futures diront une à une si elles sont dans Free.
2. Devise : CHF seulement ?

## Règles
1. **Offre** : chaque entreprise a une offre, Free, Essentiel ou Pro (nom affiché « Free » en français comme en anglais). Un nouveau compte commence en **Free**, sans essai ; les comptes créés avant les offres sont passés en **Essentiel** (ADR 0029).
2. **Limites de Free** (utilisateur, 2026-12-09) : **1 écran** connecté ; médiathèque de **150 Mo** et **30 médias** au plus ; **10 listes** ; **10 compositions** ; personnes **sans limite** ; pas de limite par fichier propre à Free (les limites générales de `medias.md` restent). Essentiel et Pro : sans limite pour l'instant.
3. **Applications et scènes** : Free a les six applications standard (Image, Vidéo, Diaporama d'images, Diaporama de vidéos, Composition, Flux RSS) et **pas de scènes**, donc pas de découpage de l'écran. Le menu Scènes reste à sa place avec un petit cadenas (« Pas dans l'offre Free ») ; sa page présente les scènes en deux phrases et dit que l'offre Essentiel arrive bientôt. Ailleurs, rien ne parle des scènes : pas d'onglet Scènes dans la fenêtre d'un écran ni dans « Programmer », pas de « Scène » dans la colonne Applications d'une liste. Les applications à installer depuis le Store n'y sont pas (Météo, 2026-12-11) : leur carte dit « Pas dans l'offre Free » avec le cadenas, et le serveur refuse leur installation (`applications.md`, règle 62).
4. **Jauge** : en Free, la page Médias montre l'offre, l'espace pris (« 120 Mo sur 150 Mo ») et le nombre de médias (« 24 médias sur 30 »), en orange à partir de 80 % de l'une des deux, avec une phrase une fois pleine.
5. **Limite atteinte** : l'action est refusée avec un message court qui dit l'offre et la limite ; **rien n'est jamais supprimé** à la place de la personne. Import : chaque fichier en trop est refusé à son tour dans la fenêtre (« Nombre de médias de votre offre atteint », « Médiathèque pleine pour votre offre »), les autres passent. Retouche : « Enregistrer » et « Enregistrer une copie » refusés si l'image dépasse l'espace (et, pour la copie, le nombre). Écran : la fenêtre « Connecter un écran » le dit dès l'ouverture et refuse le code, en proposant « Remplacer l'appareil ». Liste, composition (premier enregistrement ou « Dupliquer ») : refusées avec le message de l'offre.
6. **Compter** : un média compte une fois tant qu'il est dans la médiathèque ; l'espace compte chaque fichier gardé, y compris l'image d'origine cachée derrière une retouche ; une vidéo compte la taille du fichier envoyé pendant sa conversion, puis celle du fichier converti. Les vignettes et bandes d'images ne comptent pas. Les limites se comptent par entreprise.
7. **Changer d'offre** : en attendant la console de la plateforme et Stripe, l'équipe Linkivi change l'offre d'une entreprise sur le serveur. « Passer à Essentiel » n'existe pas encore ; les messages disent « l'offre Essentiel arrive bientôt ».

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
- Pour plus tard (analyse du 2026-12-09, décisions acceptées, non codées) : limite de 3 flux RSS différents ; badge « Linkivi » discret sur les écrans Free ; suppression d'un compte Free inactif depuis 12 mois (e-mails à J-30 et J-7) ; passage d'Essentiel à Free (écrans en trop en pause, scènes en lecture seule) ; onglet Réglages › Offre ; console de la plateforme sur admin.linkivi.duckdns.org

## Vérifications réelles
- Paiement réel par carte via Stripe en mode production
