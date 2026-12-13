# Comptes, connexion, inscription, essai

- **Statut** : validée le 2026-11-30 ; connexion avec un fournisseur proposée le 2026-12-13 (règles 19 à 26, à valider)
- **Plan minimum** : Essential
- **Mode** : Simple et Expert
- **Maquettes** : `maquettes/comptes-connexion.html` (validée le 2026-11-30)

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
| Page de connexion « mur d'écrans vivant » | simplifier | Garder l'idée visuelle, en image fixe animée légère (règle 3 ter). Sans boutons Microsoft ni Google. |
| Assistant de démarrage « écran en service en moins de 2 minutes » (chronomètre, confettis) | simplifier | La promesse devient un critère mesuré du parcours : importer → connecter l'écran → publier. Un assistant court, pas trois versions. |
| Premiers pas guidés par l'IA (adresse du site ou phrase → écran prêt) | abandonner | Hors V1, voir `ia.md`. |
| Conservation puis suppression d'un espace d'essai non converti (30 jours, avertissements) | simplifier | Garder la règle ; les avertissements par e-mail se limitent à J-7 et J-1. |
| Parcours d'e-mails (bienvenue, J+1, J+3, J+10, rappel de fin d'essai…) | simplifier | V1 : bienvenue, rappel de fin d'essai, fin d'essai. |
| Formulaire « offre Entreprise » sans compte | abandonner | Hors V1 ; un lien de contact sur le site vitrine suffit. |

## Questions ouvertes
1. Connexion par clé d'accès (passkey) : proposition, après la V1.

## Règles
Livrées par la brique « Comptes et organisation » : 1 à 18. L'essai, les e-mails de parcours et la connexion Microsoft ou Google viennent avec leurs propres briques.

### Compte
1. Un compte est identifié par son adresse e-mail, unique sans tenir compte des majuscules.
2. Un mot de passe compte au moins 8 caractères et au plus 128. Il est haché par ASP.NET Core Identity, jamais stocké en clair.
3. Le compte enregistre le nom affiché de la personne et sa langue. La langue se choisit toujours dans une liste déroulante (en haut à droite des pages de connexion, dans le menu du compte une fois connecté, dans Mon compte ; jamais en bas de page), car d'autres langues viendront (espagnol, italien…) ; en V1 la liste propose anglais et français.

3 bis. Le compte enregistre aussi l'apparence choisie : « Comme mon appareil » (par défaut), « Clair » ou « Sombre ». Elle se choisit dans le menu du compte, s'applique tout de suite à toutes les pages et suit la personne sur un autre navigateur. Avant connexion, le dernier choix fait dans ce navigateur s'applique, sinon celui de l'appareil (décision du 2026-12-01).

3 ter. Les pages avant connexion (connexion, création d'espace, mot de passe oublié, nouveau mot de passe, vérification, invitation) ont la même mise en page (décision du 2026-12-04, reprise de la page de connexion du POC) : à gauche un grand panneau sombre « En direct sur vos écrans · Informez tout le monde, en 30 secondes. » avec des écrans d'exemple inclinés (événement, météo, programme du jour, objectif du mois, salle libre) et un bandeau défilant d'écrans « en ligne » ; à droite, sur fond clair ou sombre selon l'apparence, le logo en grand, le formulaire, puis en bas « Ouvrir le player web » vers `/player` et « Télécharger l'app Android » vers `/android` (`players.md`, règle 27). Le panneau est décoratif (caché aux lecteurs d'écran), immobile si la personne a demandé moins d'animations, et disparaît sous 860 px de large. Les boutons Microsoft et Google et le séparateur « ou avec votre e-mail » du POC ne sont pas repris.

### Inscription
4. L'inscription demande : nom de l'organisation, nom de la personne, adresse e-mail, mot de passe. La langue du compte est celle choisie sur la page ; le fuseau horaire de l'organisation est celui du navigateur, modifiable ensuite dans les réglages de l'organisation.
5. L'inscription crée en une fois le compte, l'organisation, sa zone « Défaut », et fait de la personne le propriétaire. Si une étape échoue, rien n'est créé.
6. Une adresse déjà utilisée est refusée avec le message « Cette adresse a déjà un compte » et un lien vers la connexion.
7. Tant que l'adresse n'est pas vérifiée, la personne ne peut pas se connecter. Un e-mail contient un lien de vérification valable 24 heures, qu'on peut renvoyer depuis la page de connexion.

### Connexion
8. On se connecte avec l'adresse e-mail et le mot de passe. En cas d'erreur, le message est le même que l'adresse existe ou non.
9. Après 5 échecs de suite, le compte est bloqué 15 minutes. La personne voit quand réessayer.
10. Une session dure 14 jours et se prolonge à chaque visite. « Se déconnecter » la ferme.
11. Les pages du back-office demandent une session ; sans session, on arrive sur la connexion, puis sur la page demandée.
12. Un compte appartient à une seule organisation, appelée « entreprise » à l'écran (décision du 2026-12-02, ADR 0015). Après connexion, la personne entre directement dans son entreprise ; il n'y a ni page de choix ni sélecteur. Le menu du compte rappelle le nom de l'entreprise et le rôle. Une personne désactivée voit « Votre accès est suspendu » ; un compte sans entreprise (super-administrateur) voit « Aucun accès ».

### Mot de passe oublié
13. On demande un lien avec son adresse. La réponse est la même que l'adresse existe ou non.
14. Le lien est valable 1 heure et ne sert qu'une fois. Changer de mot de passe ferme les autres sessions du compte et débloque le compte.

### Mon compte
15. Mon compte est le premier onglet de la page Réglages (entrée « Réglages » du menu du compte, pour tous ; maquette `parametres-applications.html`, validée le 2026-12-03, l'entrée s'appelle « Réglages » à la demande de l'utilisateur). Les onglets : Mon compte, Applications, Widgets, Players (`players.md`, règle 27), puis, après un trait, pour le propriétaire et les administrateurs, Membres, Zones, Entreprise, Journal (`organisations.md`). La personne modifie son nom, sa langue et son mot de passe ; son adresse e-mail n'est pas modifiable en V1 ; l'ancien mot de passe est demandé pour en choisir un nouveau.
16. La langue du compte s'applique dès la connexion et l'emporte sur celle du navigateur. À la première connexion, le choix fait dans le navigateur, s'il existe, devient celui du compte.

### Super-administrateur
17. Au démarrage, si les variables du serveur donnent une adresse et un mot de passe de super-administrateur et qu'aucun compte n'a cette adresse, le compte est créé. Il n'appartient à aucune organisation.
18. Le super-administrateur se connecte comme tout le monde ; la console qu'il utilise vient avec la brique administration.

### Connexion avec un fournisseur (proposé le 2026-12-13, à valider ; maquette à faire)
19. **Boutons automatiques** : la page de connexion montre un bouton « Se connecter avec <fournisseur> » (logo officiel, nom) pour chaque fournisseur branché dans la console avec « Connexion » activée (`administration.md`, règles 10 à 17), sous le formulaire e-mail et mot de passe, qui reste toujours là. Aucun fournisseur actif : aucun bouton ni séparateur. Ajouter ou retirer un fournisseur ne demande ni code de page ni redéploiement.
20. **Liste ouverte** : Microsoft, Google, Apple, GitHub, GitLab, LinkedIn, Facebook et Slack livrés préremplis (`administration.md`, règle 17), mais la liste n'est pas fermée : tout fournisseur OpenID Connect ou OAuth 2.0 s'ajoute depuis la console, sans code (`administration.md`, règle 17), et son bouton apparaît. La page, le compte et les tables ne changent pas : un compte garde la liste de ses identités liées (fournisseur + identifiant de la personne chez lui).
21. **Reconnaître la personne** : au retour, Linkivi cherche l'identité liée ; sinon, un compte avec la même adresse e-mail, **seulement si le fournisseur garantit que l'adresse est vérifiée** (sinon : refus avec « Connectez-vous avec votre mot de passe, puis liez votre compte dans Mon compte »). L'identité est alors liée au compte, qui est vérifié (règle 7).
22. **Adresse inconnue : un espace est créé** (décision du 2026-12-13) : au retour du fournisseur, une page courte demande seulement le **nom de l'entreprise** (le nom de la personne et son adresse viennent du fournisseur, modifiables) ; puis tout se crée comme à l'inscription (règles 4 et 5 : compte vérifié, entreprise, zone « Défaut », propriétaire, Free). Fermer cette page ne crée rien. Exception : une invitation en attente pour cette adresse ; elle s'accepte alors par le fournisseur comme par mot de passe, sans créer d'espace.
23. **Mon compte › Connexion** : liste des identités liées avec « Retirer », et « Lier » pour chaque fournisseur actif. On ne peut pas retirer la dernière façon de se connecter (pas de mot de passe et une seule identité). Ce bloc « Connexion » remplace le bloc « Mot de passe » de Mon compte : il contient aussi la ligne mot de passe (« Changer », ou « Choisir un mot de passe », qui envoie un lien par e-mail, s'il n'y en a pas) ; « Retirer » grisé est expliqué par une phrase (maquette `console-integrations.html`, validée le 2026-12-13).
24. **Sans mot de passe** : un compte créé par un fournisseur n'a pas de mot de passe ; « Mot de passe oublié » lui en crée un. Fournisseur désactivé ou débranché : ses boutons disparaissent, les identités restent liées, la personne passe par « Mot de passe oublié ».
25. **Règles de session inchangées** : même session de 14 jours (règle 10), même contrôle à chaque requête (compte ou entreprise suspendus). Les 5 échecs (règle 9) ne s'appliquent qu'au mot de passe. Le **super-administrateur** se connecte seulement par mot de passe.
26. **Connexion ≠ applications** : se connecter avec Microsoft ne donne à Linkivi aucun accès aux fichiers de la personne ; seule l'identité est demandée. Les applications liées à un compte demandent leur propre autorisation (`connexions.md`).

### Choix de la langue sans compte (livré avec le squelette)
- L'interface existe en anglais et en français (ADR 0003).
- Sans choix enregistré, la langue est celle du navigateur si elle est proposée, sinon l'anglais.
- Le sélecteur de l'en-tête (une liste déroulante, voir règle 3) enregistre le choix dans le navigateur pour un an, puis ramène à la page d'où l'on venait. Une adresse de retour qui sort du site, ou mal formée, ramène à l'accueil.

## Parcours
### P1 — Créer son espace
Ouvrir l'inscription → remplir « Horizon SA », son nom, son adresse, un mot de passe → message « Vérifiez votre boîte » → ouvrir le lien reçu → arriver connecté sur l'accueil de l'organisation, en propriétaire.

### P2 — Se connecter et se déconnecter
Se connecter → accueil de l'organisation → se déconnecter → retour à la connexion ; une page du back-office redemande la connexion.

### P3 — Mot de passe oublié
Depuis la connexion, demander un lien → ouvrir le lien reçu → choisir un nouveau mot de passe → se connecter avec ; l'ancien ne marche plus, le lien non plus.

### P4 — Changer sa langue et son mot de passe
Mon compte → passer en français → l'interface change et le reste à la connexion suivante → changer de mot de passe avec l'ancien.

## Cas limites et erreurs
- Lien de vérification ou de réinitialisation expiré ou déjà utilisé : page qui le dit et propose d'en recevoir un nouveau.
- Adresse saisie avec majuscules ou espaces autour : normalisée avant toute comparaison.
- Inscription deux fois de suite avec la même adresse non vérifiée : refusée par la règle 6 ; la page de connexion propose de renvoyer la vérification.
- Envoi d'e-mail en échec : l'inscription est enregistrée, la personne peut redemander le lien ; l'échec est journalisé.
- Compte bloqué qui demande un mot de passe oublié : le lien marche (règle 14).

## Droits
Toute personne peut créer un espace. Seul le titulaire du compte modifie son mot de passe.

## Dépendances
Exposé : identité de la personne connectée, sa langue. Dépend de : `organisations` (création de l'organisation et du propriétaire à l'inscription), `notifications` (envoi des e-mails, avec un faux fournisseur dans les tests), plus tard `facturation` (plan d'essai).

## Hors périmètre
- Dans la brique « Comptes et organisation » : essai et plans, e-mails de parcours, console du super-administrateur (connexion par fournisseur : règles 19 à 26, brique à part)
- Rien : tout fournisseur OpenID Connect ou OAuth 2.0 s'ajoute depuis la console (règle 20)
- Codes d'essai
- Offre Entreprise

## Vérifications réelles
- Connexion Microsoft et Google avec de vrais comptes
- Réception réelle des e-mails (délivrabilité, spam)
