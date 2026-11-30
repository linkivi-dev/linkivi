# Comptes, connexion, inscription, essai

- **Statut** : inventaire fait (à valider)
- **Plan minimum** : Essential
- **Mode** : Simple et Expert
- **Maquettes** : à reprendre du POC : `login-mur-ecrans.html`, `acquisition-plans.html`

## But
Permettre à une personne de créer seule l'espace de son organisation, de s'y connecter en sécurité et d'essayer Linkivi sans parler à personne.

## Inventaire du POC
| Fonction du POC | Décision | Remarque |
|---|---|---|
| Connexion par e-mail et mot de passe (8 caractères minimum) | garder | Sur ASP.NET Core Identity, pas de hachage maison. |
| Mot de passe oublié | garder | Absent du POC ; indispensable en libre-service. |
| Limitation des tentatives de connexion | garder | Absente du POC. |
| Création d'un espace en libre-service (organisation, nom, e-mail, mot de passe) | garder |  |
| Vérification de l'adresse e-mail avant l'accès | garder |  |
| Essai gratuit avec un plan d'essai réglable | garder | Durée et plan d'essai réglés par la plateforme. |
| Codes d'essai (lien avec code, durée d'essai propre au code) | abandonner | Hors V1 ; utile pour les salons, revient avec le marketing. |
| « Se connecter avec Microsoft » et « avec Google » | simplifier | Un seul lot après l'e-mail ; jamais vérifié avec de vrais comptes dans le POC. |
| Connexion LinkedIn et GitHub | abandonner | Définitif : aucun intérêt pour les clients. |
| Changement de mot de passe, page Mon compte | garder |  |
| Création du premier compte plateforme avec mot de passe affiché une fois dans la console | simplifier | Un compte super-administrateur créé par la configuration du serveur ; aucun compte du POC repris. |
| Page de connexion « mur d'écrans vivant » | simplifier | Garder l'idée visuelle, en image fixe animée légère. |
| Assistant de démarrage « écran en service en moins de 2 minutes » (chronomètre, confettis) | simplifier | La promesse devient un critère mesuré du parcours : importer → connecter l'écran → publier. Un assistant court, pas trois versions. |
| Premiers pas guidés par l'IA (adresse du site ou phrase → écran prêt) | abandonner | Hors V1, voir `ia.md`. |
| Conservation puis suppression d'un espace d'essai non converti (30 jours, avertissements) | simplifier | Garder la règle ; les avertissements par e-mail se limitent à J-7 et J-1. |
| Parcours d'e-mails (bienvenue, J+1, J+3, J+10, rappel de fin d'essai…) | simplifier | V1 : bienvenue, rappel de fin d'essai, fin d'essai. |
| Formulaire « offre Entreprise » sans compte | abandonner | Hors V1 ; un lien de contact sur le site vitrine suffit. |

## Questions ouvertes
1. Connexion par empreinte ou clé d'accès (passkey) : à prévoir dès la V1 ou plus tard ?

## Règles
À rédiger une fois l'inventaire validé, sauf le choix de la langue ci-dessous.

### Choix de la langue (livré avec le squelette)
- L'interface existe en anglais et en français (ADR 0003).
- Sans choix enregistré, la langue est celle du navigateur si elle est proposée, sinon l'anglais.
- Le sélecteur de l'en-tête enregistre le choix dans le navigateur pour un an, puis ramène à la page d'où l'on venait. Une adresse de retour qui sort du site, ou mal formée, ramène à l'accueil.
- C'est provisoire : à la brique comptes, le choix est enregistré sur le compte de la personne et l'emporte sur celui du navigateur ; le choix déjà fait dans le navigateur est repris à la première connexion.

## Parcours
À rédiger une fois l'inventaire validé.

## Cas limites et erreurs
À rédiger une fois l'inventaire validé.

## Droits
Toute personne peut créer un espace. Seul le titulaire du compte modifie son mot de passe.

## Dépendances
Exposé : identité de la personne connectée et son organisation. Dépend de : `organisations` (création de l'organisation), `facturation` (plan d'essai), `notifications` (e-mails).

## Hors périmètre
- Connexion LinkedIn, GitHub
- Codes d'essai
- Offre Entreprise

## Vérifications réelles
- Connexion Microsoft et Google avec de vrais comptes
- Réception réelle des e-mails (délivrabilité, spam)
