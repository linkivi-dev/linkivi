# Comptes, connexion, inscription, essai

- **Statut** : validée le 2026-11-30 ; connexion avec un fournisseur validée le 2026-12-13 (règles 19 à 26, maquette `console-integrations.html`, ADR 0035), codée (brique `brique/integrations-connexion`)
- **Plan minimum** : Essential
- **Mode** : Simple et Expert
- **Maquettes** : `maquettes/comptes-connexion.html` (validée le 2026-11-30) ; `maquettes/console-integrations.html`, sections 5 à 7 (validée le 2026-12-13)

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
| « Se connecter avec Microsoft » et « avec Google » | simplifier | Boutons automatiques pour chaque fournisseur branché dans la console (règles 19 à 26) ; jamais vérifié avec de vrais comptes dans le POC. |
| Connexion LinkedIn et GitHub | garder | Revu le 2026-12-13 : livrés préremplis dans la console, avec GitLab, Facebook, Slack et Apple (règle 20). |
| Changement de mot de passe, page Mon compte | garder |  |
| Création du premier compte plateforme avec mot de passe affiché une fois dans la console | simplifier | Un compte super-administrateur créé par la configuration du serveur ; aucun compte du POC repris. |
| Page de connexion « mur d'écrans vivant » | simplifier | Garder l'idée visuelle, en image fixe animée légère (règle 3 ter). Sans boutons Microsoft ni Google. |
| Assistant de démarrage « écran en service en moins de 2 minutes » (chronomètre, confettis) | simplifier | La promesse devient un critère mesuré du parcours : importer → connecter l'écran → publier. Un assistant court, pas trois versions. |
| Premiers pas guidés par l'IA (adresse du site ou phrase → écran prêt) | abandonner | Hors V1, voir `ia.md`. |
| Conservation puis suppression d'un espace d'essai non converti (30 jours, avertissements) | simplifier | Garder la règle ; les avertissements par e-mail se limitent à J-7 et J-1. |
| Parcours d'e-mails (bienvenue, J+1, J+3, J+10, rappel de fin d'essai…) | simplifier | V1 : bienvenue (règle 27), rappels de fin d'essai et de paiement à venir (`facturation.md`, règles 17 et 18), suppression des données (`facturation.md`, règle 4). |
| Formulaire « offre Entreprise » sans compte | abandonner | Hors V1 ; un lien de contact sur le site vitrine suffit. |

## Questions ouvertes
1. Connexion par clé d'accès (passkey) : proposition, après la V1.

## Règles
Livrées par la brique « Comptes et organisation » : 1 à 18. Connexion avec un fournisseur (19 à 26) : brique « Intégrations 2/3 ». E-mails de parcours (27 et 28) : brique « E-mails de bienvenue et de rappel ».

### Compte
1. Un compte est identifié par son adresse e-mail, unique sans tenir compte des majuscules.
2. Un mot de passe compte au moins 8 caractères et au plus 128. Il est haché par ASP.NET Core Identity, jamais stocké en clair.
3. Le compte enregistre le nom affiché de la personne et sa langue. La langue se choisit toujours dans une liste déroulante (en haut à droite des pages de connexion, dans le menu du compte une fois connecté, dans Mon compte ; jamais en bas de page), car d'autres langues viendront (espagnol, italien…) ; en V1 la liste propose anglais et français.

3 bis. Le compte enregistre aussi l'apparence choisie : « Comme mon appareil » (par défaut), « Clair » ou « Sombre ». Elle se choisit dans le menu du compte, s'applique tout de suite à toutes les pages et suit la personne sur un autre navigateur. Avant connexion, le dernier choix fait dans ce navigateur s'applique, sinon celui de l'appareil (décision du 2026-12-01).

3 ter. Les pages avant connexion (connexion, création d'espace, mot de passe oublié, nouveau mot de passe, vérification, invitation) ont la même mise en page (décision du 2026-12-04, reprise de la page de connexion du POC) : à gauche un grand panneau sombre « En direct sur vos écrans · Informez tout le monde, en 30 secondes. » avec des écrans d'exemple inclinés (événement, météo, programme du jour, objectif du mois, salle libre) et un bandeau défilant d'écrans « en ligne » ; à droite, sur fond clair ou sombre selon l'apparence, le logo en grand, le formulaire, puis en bas « Ouvrir le player web » vers `/player` et « Télécharger l'app Android » vers `/android` (`players.md`, règle 27). Le panneau est décoratif (caché aux lecteurs d'écran), immobile si la personne a demandé moins d'animations, et disparaît sous 860 px de large. Les boutons Microsoft et Google et le séparateur « ou avec votre e-mail » du POC ne sont pas repris tels quels : les fournisseurs branchés apparaissent sous le formulaire (règle 19).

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
15. La page Réglages s'ouvre par « Réglages », en bas du menu latéral, au-dessus du compte et séparé de lui par un trait, pour tous (maquettes `parametres-applications.html`, validée le 2026-12-03, et `ecrans-mettre-a-jour-player.html`, validée le 2026-12-24, qui l'a sortie du menu du compte). Elle s'ouvre sur Mon compte, ou sur la mise à jour des players quand il y en a une. Les onglets : Mise à jour des players (`ecrans.md`, règles 62 à 68), Mon compte, Applications, Widgets, Players (`players.md`, règle 27), puis, après un trait, pour le propriétaire et les administrateurs, Membres, Zones, Entreprise, Journal (`organisations.md`). La personne modifie son nom, sa langue et son mot de passe ; son adresse e-mail n'est pas modifiable en V1 ; l'ancien mot de passe est demandé pour en choisir un nouveau.
16. La langue du compte s'applique dès la connexion et l'emporte sur celle du navigateur. À la première connexion, le choix fait dans le navigateur, s'il existe, devient celui du compte.

### Super-administrateur
17. Au démarrage, si les variables du serveur donnent une adresse et un mot de passe de super-administrateur et qu'aucun compte n'a cette adresse, le compte est créé. Il n'appartient à aucune organisation.
18. Le super-administrateur se connecte comme tout le monde ; la console qu'il utilise vient avec la brique administration.

### Connexion avec un fournisseur (validé le 2026-12-13 ; maquette `console-integrations.html`, sections 5 à 7)
19. **Boutons automatiques** : la page de connexion montre un bouton « Se connecter avec <fournisseur> » (logo officiel, nom) pour chaque fournisseur branché dans la console avec « Connexion » activée (`administration.md`, règles 10 à 17), sous le formulaire e-mail et mot de passe, qui reste toujours là. Aucun fournisseur actif : aucun bouton ni séparateur. Ajouter ou retirer un fournisseur ne demande ni code de page ni redéploiement.
20. **Liste ouverte** : Microsoft, Google, Apple, GitHub, GitLab, LinkedIn, Facebook et Slack livrés préremplis (`administration.md`, règle 17), mais la liste n'est pas fermée : tout fournisseur OpenID Connect ou OAuth 2.0 s'ajoute depuis la console, sans code (`administration.md`, règle 17), et son bouton apparaît. La page, le compte et les tables ne changent pas : un compte garde la liste de ses identités liées (fournisseur + identifiant de la personne chez lui).
21. **Reconnaître la personne** : au retour, Linkivi cherche l'identité liée ; sinon, un compte avec la même adresse e-mail, **seulement si le fournisseur garantit que l'adresse est vérifiée** (sinon : refus avec « Connectez-vous avec votre mot de passe, puis liez votre compte dans Mon compte »). L'identité est alors liée au compte, qui est vérifié (règle 7).
22. **Adresse inconnue : un espace est créé** (décision du 2026-12-13) : au retour du fournisseur, une page courte demande seulement le **nom de l'entreprise** (le nom de la personne et son adresse viennent du fournisseur, modifiables) ; puis tout se crée comme à l'inscription (règles 4 et 5 : compte vérifié, entreprise, zone « Défaut », propriétaire, Free). L'adresse reste modifiable ; une adresse changée, ou que le fournisseur ne garantit pas, reçoit un e-mail de vérification avant la première connexion (règle 7 ; décision 14 de la maquette). Fermer cette page ne crée rien. Exception : une invitation en attente pour cette adresse ; elle s'accepte alors par le fournisseur comme par mot de passe, sans créer d'espace.
23. **Mon compte › Connexion** : liste des identités liées avec « Retirer », et « Lier » pour chaque fournisseur actif. On ne peut pas retirer la dernière façon de se connecter (pas de mot de passe et une seule identité). Ce bloc « Connexion » remplace le bloc « Mot de passe » de Mon compte : il contient aussi la ligne mot de passe (« Changer », ou « Choisir un mot de passe », qui envoie un lien par e-mail, s'il n'y en a pas) ; « Retirer » grisé est expliqué par une phrase (maquette `console-integrations.html`, validée le 2026-12-13).
24. **Sans mot de passe** : un compte créé par un fournisseur n'a pas de mot de passe ; « Mot de passe oublié » lui en crée un. Fournisseur désactivé ou débranché : ses boutons disparaissent, les identités restent liées, la personne passe par « Mot de passe oublié ».
25. **Règles de session inchangées** : même session de 14 jours (règle 10), même contrôle à chaque requête (compte ou entreprise suspendus). Les 5 échecs (règle 9) ne s'appliquent qu'au mot de passe. Le **super-administrateur** se connecte seulement par mot de passe.
26. **Connexion ≠ applications** : se connecter avec Microsoft ne donne à Linkivi aucun accès aux fichiers de la personne ; seule l'identité est demandée. Les applications liées à un compte demandent leur propre autorisation (`connexions.md`).

**Lecture de l'identité par fournisseur** (documentation officielle relue le 2026-12-13) : Microsoft, Google, Apple, GitLab et Slack par le jeton d'identité (émetteur, audience, nonce et expiration vérifiés) ; LinkedIn par son adresse « userinfo » ; GitHub par `/user` puis `/user/emails` (adresse principale et vérifiée) ; Facebook par `/me`. PKCE est envoyé à Microsoft, Google, GitHub et GitLab, le nonce à Microsoft, Google, Apple, GitLab et Slack.

**Écarts de la brique « Intégrations 2/3 »** :
- **Microsoft** ne garantit pas l'adresse : elle ne compte comme vérifiée que si l'application déclarée chez Microsoft envoie le champ facultatif `xms_edov`. Sinon, une personne qui a déjà un compte doit lier Microsoft dans Mon compte, et une nouvelle reçoit un e-mail de vérification. **Facebook** ne garantit jamais l'adresse : même traitement.
- La ligne « Mot de passe » de Mon compte dit « Défini » ou « Aucun », pas la date du dernier changement, qui n'est pas enregistrée. Une identité liée montre l'adresse donnée par le fournisseur, pas la date de liaison.
- « Changer » ouvre le formulaire (mot de passe actuel, nouveau) sous la ligne par un lien (`/account?password=change`), sans script.
- Une identité liée à un fournisseur coupé reste affichée en grisé avec « Plus proposé pour l'instant ». Elle ne compte pas comme une façon de se connecter et peut toujours être retirée.
- Le compte qui accepte une invitation par un fournisseur prend le nom donné par le fournisseur, ou son adresse s'il n'en donne pas.
- Le super-administrateur n'a que la ligne « Mot de passe » dans Mon compte.
- Une invitation attend l'adresse mais le fournisseur ne la garantit pas (Microsoft sans `xms_edov`, Facebook) : « Une invitation attend cette adresse : ouvrez le lien reçu par e-mail », pas d'espace créé.
- Un compte jamais vérifié (créé par quelqu'un d'autre avec l'adresse ?) : quand un fournisseur garantit l'adresse, le mot de passe et les identités posés avant sont retirés ; « Mot de passe oublié » sur un compte jamais vérifié retire aussi les identités liées avant. Une seule identité par fournisseur : une seconde est refusée (« déjà lié à un autre compte … »).
- Une adresse mal saisie sur « Nom de votre entreprise » laisse un compte jamais vérifiable ; la connexion par ce fournisseur répond « adresse pas encore vérifiée » sans lien à renvoyer. « Mot de passe oublié » n'aide pas (l'adresse est fausse) : le support supprime le compte.

### E-mails de parcours (demande du 2026-12-21)
27. **Bienvenue** : le propriétaire d'une nouvelle entreprise reçoit **une seule fois** un e-mail de bienvenue dès qu'il peut se connecter : après la vérification de son adresse (inscription), à la création de l'espace par un fournisseur qui garantit l'adresse, ou quand le propriétaire invité d'un nouveau client (console) a rejoint l'entreprise. Il contient : l'espace créé avec le nom de l'entreprise ; l'offre (« Votre essai gratuit dure jusqu'au <date>, avec toutes les fonctions. » ou « Votre offre : Essentiel. ») ; le lien « Ouvrir Linkivi » ; trois premiers pas avec leur lien (importer une image ou une vidéo dans Médias, créer une liste, connecter un écran ; pour l'écran, l'adresse du player web et Réglages › Players pour Android TV et Raspberry Pi) ; l'adresse d'aide (`Platform:ContactEmail`, sinon celle du super-administrateur, comme « Contacter Linkivi »). Une personne invitée dans une entreprise existante ne le reçoit pas : l'invitation lui suffit. Une entreprise suspendue avant d'être accueillie ne le reçoit pas.
28. **Forme des e-mails de parcours** (bienvenue, fin de l'essai, paiement à venir, suppression) : texte simple, dans la langue du compte du propriétaire, dates dans le fuseau de l'entreprise ; les liens partent de l'adresse publique du serveur (`Platform:PublicUrl`). Ils ne comptent pas dans la limite d'e-mails par adresse (seul le serveur les envoie). Chacun est noté dans la base **avant** l'envoi : il part une fois, même si le serveur redémarre ou si deux serveurs tournent ; un envoi en échec est journalisé et n'est pas refait.

Écarts du code (e-mails de parcours) :
- Le serveur regarde toutes les 5 minutes : la bienvenue arrive au plus tard 5 minutes après la vérification de l'adresse.
- Les entreprises qui existaient avant cette brique sont notées comme déjà accueillies : elles ne reçoivent pas de bienvenue.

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

### P5 — Se connecter avec un fournisseur, première fois
Page de connexion → « Se connecter avec GitHub » → le fournisseur → « Nom de votre entreprise » (nom et adresse déjà remplis) → « Créer mon espace » → accueil de la nouvelle entreprise, en propriétaire. Une seconde connexion avec GitHub arrive directement sur l'accueil.

### P6 — Lier puis retirer un fournisseur
Réglages › Mon compte › Connexion → « Lier » sur GitHub → le fournisseur → retour sur Mon compte avec « Compte GitHub lié » → « Retirer » → « Compte GitHub retiré ».

## Cas limites et erreurs
- Retour du fournisseur sans état valide (cookie expiré après 10 minutes, autre navigateur, état falsifié), jeton refusé ou fournisseur coupé entre-temps : « La connexion avec … n'a pas abouti. Réessayez. » ; rien n'est créé ni lié.
- « Annuler » chez le fournisseur : retour sur la page de connexion, sans message.
- Identité déjà liée à un autre compte, au moment de « Lier » : « Ce compte … est déjà lié à un autre compte Linkivi. »
- Fournisseur sans adresse e-mail : refus avec la marche à suivre ; adresse déjà utilisée sur « Nom de votre entreprise » : « Cette adresse a déjà un compte ».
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
- Connexion avec chacun des 8 fournisseurs livrés, avec de vrais comptes (`verifications-reelles.md`)
- Réception réelle des e-mails (délivrabilité, spam)
