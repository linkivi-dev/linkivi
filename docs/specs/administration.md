# Console d'administration et revendeurs

- **Statut** : règles 39 à 42 (accueil) codées le 2026-12-24 ; règles 28 à 33 (état du serveur) codées le 2026-12-23 ; règles 21 à 23 (e-mails, langue, suppression d'un client) codées le 2026-12-21 (branche `claude/project-thread-9msm4x`) ; console Clients validée en maquette le 2026-12-12, codée (brique `brique/console-clients`) ; Intégrations validées le 2026-12-13 (maquette `console-integrations.html`, ADR 0035) : règles 10 à 16 codées (brique `brique/integrations-console`) ; règle 17 : connexion avec les 8 fournisseurs préremplis codée (brique `brique/integrations-connexion`), « Ajouter un fournisseur » codé (brique `brique/integrations-ajout`)
- **Plan minimum** : —
- **Mode** : console de la plateforme
- **Maquettes** : `admin-console-clients.html` (validée le 2026-12-12) ; `console-etat-serveur.html` (validée le 2026-12-23) ; `console-accueil.html` (validée le 2026-12-24) ; règles 21 à 23 codées sans maquette à la demande de l'utilisateur (2026-12-21)

## But
Permettre à l'équipe Linkivi (et plus tard aux revendeurs) de gérer les clients : les créer, voir leur offre et leurs écrans, prolonger l'essai, changer d'offre, suspendre et réactiver.

## Inventaire du POC
| Fonction du POC | Décision | Remarque |
|---|---|---|
| Hiérarchie revendeur → organisation → écran dans une seule instance | abandonner | Hors V1 (décision du 2026-11-30). La V1 n'a que des organisations ; le niveau revendeur s'ajoutera au-dessus (voir questions). |
| Revendeur déduit du nom de domaine (sous-domaine) | abandonner | Hors V1 (décision du 2026-11-30). |
| Domaines propres (CNAME, certificat émis à la demande) | abandonner | Hors V1 (décision du 2026-11-30). |
| Marque par revendeur (nom, couleur, logo, adresse d'envoi, « Propulsé par ») | abandonner | Hors V1 (décision du 2026-11-30). Marque Linkivi seule. |
| Liste des organisations, suspendre / réactiver | garder | Page « Clients » (2026-12-12), seule page de la console. S'y ajoutent : créer un client, prolonger l'essai, changer d'offre. |
| Entrer dans une organisation (bandeau, entrée et sortie journalisées) | abandonner | Hors V1 (décision du 2026-11-30), y compris pour le support de l'équipe Linkivi. |
| Supervision des écrans de toute la plateforme | simplifier | Pas de page Écrans (2026-12-12) : la fiche d'un client montre ses écrans, la liste compte ceux hors ligne. |
| Tableau de bord, carte du monde des écrans, géolocalisation IP | abandonner | Définitif pour l'instant. |
| Réglages de la plateforme dans la console (SMTP, clés, quotas) | simplifier | Les intégrations (Canva, Microsoft, Google…) se règlent dans la console (règles 10 à 17, proposé le 2026-12-13), le serveur d'e-mails aussi depuis le 2026-12-21 (règle 21) ; les quotas restent en variables d'environnement. |
| Espace revendeur : clients, marque, équipe, abonnement, méthodes de connexion | abandonner | Hors V1 (décision du 2026-11-30). |
| Mise en ligne automatique d'un revendeur dans le proxy | abandonner | Définitif : lié à l'hébergement du POC. |
| Opportunités (offre Entreprise, pilotes) | abandonner | Définitif : relève d'un CRM. |
| Contrôle de session à chaque requête (compte et organisation suspendus) | garder | Y compris pour les connexions temps réel déjà ouvertes. |
| Compte super-administrateur de la plateforme, créé au premier démarrage | garder | Un seul compte, créé depuis la configuration du serveur ; aucun compte du POC repris. |

## Règles
Reprises de la maquette validée le 2026-12-12.
1. **Clients** : une seule page, `/console/clients`. Une ligne par client : nom et e-mail du propriétaire, offre en pastille (Essai, Essentiel, Pro, On premise ; sous Essai, les jours restants ou la date de fin), écrans en ligne sur le total (« 2 hors ligne » en rouge s'il y en a), date de création, état. Tri par nom. Recherche par nom ou e-mail ; filtres par état et par offre.
2. **États** : Actif ; Invitation envoyée (le propriétaire ne s'est pas encore connecté) ; Suspendu · fin de l'essai (avec la date de suppression des données, `facturation.md` règle 4) ; Suspendu par l'équipe.
3. **Créer un client** : nom, e-mail du propriétaire, offre (Essai par défaut, fin à 7 jours modifiable ; pas de date pour une offre payante). « Créer et inviter » envoie au propriétaire un e-mail pour choisir son mot de passe ; le lien vaut 7 jours, « Renvoyer l'invitation » en donne un nouveau et annule l'ancien. Les jours d'essai comptent dès la création. Un e-mail qui a déjà un compte est refusé. L'inscription libre reste possible ; les deux donnent le même client.
4. **Prolonger l'essai** : pour un client en Essai seulement. Comptée depuis la fin prévue, ou depuis aujourd'hui si l'essai est terminé ; prolonger un essai terminé réactive le client.
5. **Changer d'offre** : effet immédiat, pour une offre offerte sans paiement (testeurs, partenaires). Pour un client qui paie par carte, la fiche montre « Payé par carte, via Stripe » et « Changer d'offre » n'est pas proposé : son offre change depuis son compte (`facturation.md`, règles 10 et 11). Passer à une offre payante réactive un client suspendu par fin de l'essai. Repasser un client payant en Essai lui donne une nouvelle fin à 7 jours.
5 bis. **Stockage offert** (2026-12-22) : « Stockage » sur la fiche d'un client donne de la place en plus, en Go, sans paiement (0 le retire). Effet immédiat, en plus de ce que l'offre comprend et de ce que le client achète. La fiche dit la place comprise, offerte et achetée. Pas pour On premise, qui n'a pas de limite d'offre.
6. **Suspendre** : fenêtre de confirmation avec un motif facultatif, vu de l'équipe seule. Mêmes effets que la fin de l'essai (écrans « Compte suspendu », propriétaire et administrateurs en lecture seule), mais les données sont gardées jusqu'à la réactivation. Réactiver se fait en un clic, sans fenêtre. Ni « Suspendre » ni « Changer d'offre » ne sont rouges : rien n'est supprimé.
7. **Accès** : la console est à `/console`, pour le super-administrateur seul (`Platform__SuperAdmin__*`, avec `__Language` facultatif). Après sa connexion, il y arrive directement, sur l'accueil (règle 39) ; toute autre personne est refusée, et une requête envoyée à la main est refusée par le serveur.
8. **Écrans hors ligne** : un écran compte hors ligne après 6 minutes sans contact, pour ne jamais compter un écran en veille (qui se signale toutes les 5 minutes).
9. **Client créé par l'équipe** : fuseau Europe/Zurich et langue des écrans par défaut, que le propriétaire change dans Réglages › Entreprise. Sa fin de l'essai est la fin du jour choisi, à l'heure de ce fuseau.

Écarts du code :
- Pas d'état « chargement » ni « erreur » : les pages sont rendues par le serveur en une fois.
- « Cette adresse a déjà un compte Linkivi » ne nomme pas l'entreprise de ce compte.
- La fenêtre « Changer d'offre » garde le bouton « Changer d'offre » quelle que soit l'offre choisie (pas « Passer à Essentiel »).
- La date de suppression des données est sur la fiche, pas dans la liste.
- Si le compte de l'équipe est aussi membre d'une entreprise, il arrive dans cette entreprise après sa connexion ; la console reste ouverte à `/console`.
- Pendant une suspension par l'équipe, ni l'offre ni la fin de l'essai ne changent. Réactiver un client en essai dont la fin est passée entre-temps le remet en « fin de l'essai » dans les 5 minutes ; « Prolonger l'essai » ou « Changer d'offre » lui rend alors l'accès.
- « Renvoyer l'invitation » est refusé si l'adresse a créé son propre compte entre-temps.


### Offres (validé le 2026-12-19, maquette `reglages-offre-achat.html`, cadre 12)
18. **Page « Offres »** de la console, pour le super-administrateur seul : le prix HT par écran et par mois d'Essentiel et de Pro (CHF, deux décimales, plus de 0), le nombre d'abonnements payés par carte de chaque offre, et les mois offerts pour le paiement par an (0 à 11 ; 0 masque le paiement par an). « Enregistrer » prend effet tout de suite pour les nouveaux abonnements ; les abonnements en cours gardent leur prix (`facturation.md`, règle 15). La page règle aussi, depuis le 2026-12-22, les **limites** d'Essai, d'Essentiel et de Pro (poids d'une vidéo en Mo ou Go, durée en minutes, stockage en Go ; 2 Go et 2 heures au plus par vidéo) et le **stockage en plus** (taille d'un ajout en Go et prix HT par mois). Une limite changée vaut tout de suite pour tous les clients ; un nouveau prix de stockage vaut pour les nouveaux ajouts (`facturation.md`, règles 19 et 20).

### Intégrations (validé le 2026-12-13 ; règles 10 à 17 codées)
Les services externes (Canva, Microsoft, Google, puis d'autres) se branchent **une fois pour toute la plateforme**, dans la console, sans fichier sur le serveur ni redémarrage. La console ne garde que la **déclaration de Linkivi chez chaque fournisseur** (identifiant et secret de l'application Linkivi), **commune à tous les clients et à tous les utilisateurs** ; elle ne contient jamais le compte d'un client ni d'une personne. Les comptes des entreprises (leur Canva, leur Microsoft, pour afficher leurs documents) se connectent dans leurs Réglages (`connexions.md`) et les personnes se connectent avec leur propre compte (`comptes.md`), toujours à travers cette déclaration commune.

10. **Page « Intégrations »** de la console, pour le super-administrateur seul : une ligne par **fournisseur** connu de Linkivi (logo, nom, état). États : **Non branché** ; **Branché** ; **Identifiants refusés** (le dernier essai a été refusé par le fournisseur). Une ligne dit aussi à quoi sert le fournisseur : « Connexion », « Applications » (avec leur nom : PowerPoint, Excel…), ou les deux.
11. **Brancher un fournisseur** : fenêtre de réglages avec l'identifiant client et le secret, et l'**adresse de retour** calculée par Linkivi depuis son adresse publique, en lecture seule avec « Copier », à coller dans le portail du fournisseur. « Tester » vérifie auprès du fournisseur que l'identifiant et le secret sont acceptés, sans rien enregistrer. « Enregistrer » refait le test et refuse des identifiants refusés par le fournisseur ; accepté, il prend effet tout de suite, sans redémarrage. Les logos sont les tracés officiels de chaque marque (maquette `console-integrations.html`, validée le 2026-12-13). **Google** montre deux adresses de retour (connexion des personnes, applications) et les trois API à activer chez Google (Google Drive, Google Slides, Google Picker).
12. **Le secret ne se relit jamais** : une fois enregistré, la fenêtre montre « Enregistré le … » et « Remplacer ». Il est chiffré en base ; il n'apparaît dans aucune page, aucun journal, aucun export.
13. **Interrupteurs par usage** : pour un fournisseur qui le permet, « Connexion avec <fournisseur> » (bouton sur la page de connexion, `comptes.md`) et « Applications <fournisseur> » (Store, `connexions.md`) s'activent séparément, avec la même déclaration.
14. **Débrancher** : confirmation qui dit l'effet (applications verrouillées pour N entreprises, bouton de connexion retiré) ; rien n'est effacé chez les clients : comptes connectés, contenus et identités liées sont gardés et reviennent dès qu'on rebranche.
15. **Journal** : brancher, remplacer le secret, activer, désactiver, débrancher sont notés (qui, quand), jamais la valeur du secret.
16. **La console suffit** (décision du 2026-12-13) : Linkivi fonctionne avec les seules valeurs de la console ; rien n'est à poser sur le serveur. **En secours** seulement (restauration, console inaccessible), une valeur posée dans la configuration du serveur (par exemple `Canva__ClientId`, `Canva__ClientSecret`) l'emporte sur la console, qui l'affiche alors « Réglé sur le serveur » sans permettre de la changer. Le choix vrai / faux fournisseur (`Canva:Source`, tests et démo) reste dans la configuration du serveur.

**Écarts de la première brique (règles 10 à 16)** : l'adresse de retour des fournisseurs de connexion est `/login/provider/<fournisseur>/callback` (ADR 0035), celle de Canva reste `/canva/callback` ; pas de compteur « N personnes » ; l'aide de chaque fournisseur est courte et générique ; un secret testé mais pas encore enregistré est gardé chiffré 30 minutes et son champ réapparaît vide ; la confirmation de débranchement parle d'« applications » au singulier pour Canva et Microsoft.

17. **Ajouter un fournisseur de connexion, facilement et sans limite de liste** (décision du 2026-12-13) : « Ajouter un fournisseur » dans la console, **sans code ni redéploiement**, avec un nom, un logo (fichier envoyé) et l'un de ces modèles :
    - **OpenID Connect** (Microsoft, Google, Apple, Okta, Keycloak, Auth0, un annuaire d'entreprise…) : l'adresse de découverte suffit ; Linkivi en tire les adresses et lit l'identité (identifiant, e-mail vérifié, nom) de façon standard ;
    - **OAuth 2.0** (GitHub, GitLab, LinkedIn, Discord…) : adresses d'autorisation, de jeton et d'information sur la personne, droits demandés, et le nom des champs où lire l'identifiant, l'e-mail, « e-mail vérifié » et le nom.

    Livrés **préremplis** (seuls l'identifiant et le secret restent à saisir ; décision du 2026-12-13) : **Microsoft** (comptes professionnels et personnels), **Google**, **Apple** (identifiant de service, d'équipe, de clé et fichier de clé privée au lieu d'un secret ; l'adresse peut être un relais masqué d'Apple), **GitHub** (adresse vérifiée principale lue à part), **GitLab**, **LinkedIn**, **Facebook**, **Slack**. Écarté : X (Twitter), qui ne donne pas l'adresse e-mail. D'autres modèles préremplis s'ajoutent au fil des demandes. Sur la page de connexion, ordre stable : Microsoft, Google, Apple, puis les autres préremplis par ordre alphabétique, puis les fournisseurs ajoutés. « Tester » fait une vraie connexion d'essai avec le compte du super-administrateur et montre l'identité lue, et « Ajouter » ne s'active qu'une fois l'identifiant et l'e-mail lus. Un fournisseur ajouté se retire par « Supprimer le fournisseur » (confirmation) : son bouton disparaît et les identités liées à ce fournisseur sont effacées ; les comptes restent. Les fournisseurs des **applications** (Canva, Microsoft, Google : droits sur les documents) restent décrits dans le code, avec leur application.

**Écarts de la deuxième brique (règle 17, connexion avec les préremplis)** : seuls les 8 fournisseurs préremplis sont codés ; « Ajouter un fournisseur », son test par une vraie connexion et « Supprimer le fournisseur » viennent avec la brique 3. Facebook passe à la version v27.0 de son API (adresses d'autorisation, de jeton et de profil). Les adresses et champs lus chez chaque fournisseur sont dans `comptes.md` (« Lecture de l'identité par fournisseur »).

**Précisions et écarts de la troisième brique (règle 17, ajouter un fournisseur)** :
- **Sécurité** : les adresses saisies (découverte, autorisation, jeton, profil) et celles tirées de la découverte doivent être en https, sans identifiant dans l'adresse, vers un nom ou une adresse publics (ni `localhost`, ni réseau privé, ni adresse de lien local) ; au moment de l'appel, Linkivi résout le nom et refuse une adresse privée, sans suivre de redirection ni passer par un proxy (réponse de 1 Mo au plus, 10 secondes). Le logo SVG est nettoyé (dessin seul : ni script, ni événement, ni lien externe, ni DTD) et servi comme image avec une politique qui interdit tout script.
- **Brouillon** : le premier « Tester » enregistre un brouillon (clé `custom-<n>` déjà fixée, pour que l'adresse de retour à déclarer ne change plus) ; il n'est jamais proposé sur la page de connexion ; « Annuler » l'efface, sinon il est oublié après un jour.
- **Retester un fournisseur en service** : les réglages essayés sont gardés à part ; tout le monde continue avec les réglages enregistrés jusqu'à « Enregistrer » (qui demande un test réussi avec ces réglages) ; « Annuler » oublie l'essai. Le changement d'identifiant client et de secret est noté au journal, comme pour les préremplis.
- Deux membres de l'équipe qui testent un nouveau fournisseur au même instant : le second lit « fermez et rouvrez la fenêtre ».
- Écarts à la maquette : logo de **100 Ko** au plus (la maquette dit 512 Ko) ; « Tester » ouvre le fournisseur **dans le même onglet** et revient à la fenêtre (pas un nouvel onglet) ; un test échoué montre un message générique, pas le message brut du fournisseur ; la fenêtre d'un fournisseur ajouté n'a pas de bloc « Journal » (le journal est en base) ; l'adresse de retour est `/login/provider/custom-<n>/callback` (ADR 0035), pas `/connexion/retour/<nom>`.

### Stripe et blocs de la page Intégrations (validé le 2026-12-19, maquette `console-integrations-stripe.html`)
19. **Stripe se règle dans la console**, comme Canva : Stripe est un fournisseur livré avec Linkivi, dans le bloc « Paiement ». Seule la **clé secrète** (`sk_test_…` ou `sk_live_…`, ou une clé restreinte `rk_…`) se colle ; une clé publiable (`pk_…`) est refusée avec un message qui le dit. « Tester » demande le compte à Stripe et montre son nom, son identifiant et le mode (test : faux paiements seulement ; production : vrais paiements), sans rien enregistrer. « Enregistrer » crée chez Stripe le **webhook** vers `/billing/stripe` (paiements et abonnements) et le **portail client** (carte, factures, résiliation à l'échéance, sans changement d'offre) ; le secret de signature du webhook est gardé chiffré, comme la clé, et ne se relit jamais. Le seul réglage qui reste à faire chez Stripe : garder la carte comme seul moyen de paiement. La fenêtre montre ensuite le compte, le mode, la date de création du webhook, la dernière notification reçue, le portail et le nombre d'abonnements en cours ; la ligne de la liste porte « Mode test » tant que la clé est de test. Un « Tester » sur une clé enregistrée vérifie aussi que le webhook existe toujours ; s'il a été supprimé chez Stripe, « Enregistrer » le recrée.
    - **Changer de compte ou de mode** (test ↔ production) est refusé tant qu'un abonnement payé par carte court (« N entreprises paient par carte », lien vers les clients) : ces abonnements n'existent que dans le compte et le mode où ils ont été pris. Sans abonnement en cours, le changement est accepté : l'ancien webhook est supprimé, un nouveau est créé, et les produits Essentiel et Pro et le taux de TVA sont recréés dans le nouveau compte au premier achat (`facturation.md`, règle 16).
    - **Débrancher Stripe** est refusé pour la même raison ; sinon, le webhook est supprimé chez Stripe, la clé et le secret de signature sont effacés de Linkivi, et « Choisir une offre » revient à « Contacter Linkivi ».
    - **En secours** (règle 16), `Stripe__SecretKey` et `Stripe__WebhookSecret` posées sur le serveur l'emportent sur la console, qui l'affiche « Réglé sur le serveur » ; le webhook se déclare alors à la main.
    - Brancher, remplacer la clé, créer le webhook et débrancher sont notés au journal (règle 15).
20. **Blocs de la page Intégrations** : les fournisseurs sont rangés par usage, chaque bloc avec une icône, son nombre de fournisseurs branchés (« 1 sur 3 branché ») et ce qui se passe quand aucun ne l'est : **Paiement** (Stripe), **Applications** (Canva, Google, Microsoft), **Connexion des personnes** (les préremplis, puis « Ajoutés par l'équipe », avec le bouton principal « Ajouter un fournisseur » dans l'en-tête du bloc). Google et Microsoft apparaissent dans deux blocs, avec la même fenêtre.

### E-mails, langue, suppression d'un client (demande du 2026-12-21, sans maquette ; ADR 0040)
21. **Page « E-mails »** de la console, pour le super-administrateur seul : le serveur SMTP qui envoie invitations, mots de passe oubliés et rappels. Champs : serveur, port (587 par défaut ; 465 = connexion chiffrée dès le début, sinon chiffrement obligatoire après la connexion), nom d'utilisateur, mot de passe, expéditeur (« Linkivi <no-reply@…> »).
    - **Envoyer un e-mail de test** : envoie un e-mail à l'adresse choisie (celle du super-administrateur par défaut) avec les valeurs saisies, sans rien enregistrer. Un échec dit la cause en clair : serveur injoignable, identifiants refusés, e-mail refusé (expéditeur non autorisé), réponse inattendue ; jamais la réponse brute du serveur.
    - **Enregistrer** se connecte d'abord au serveur (connexion et identification, sans envoyer) et refuse des réglages que le serveur n'accepte pas ; accepté, il prend effet tout de suite, sans redémarrage (au plus une minute sur un autre serveur Linkivi).
    - **Le mot de passe ne se relit jamais** : chiffré en base, le champ reste vide avec « Enregistré : laissez vide pour le garder ». La page dit « Enregistré le … par … ».
    - **En secours** (comme la règle 16), `Email__Smtp__Host` posé sur le serveur l'emporte, avec `Email__Smtp__*` et `Email__From` : la page l'affiche « Réglé sur le serveur », les champs sont grisés et seul l'e-mail de test reste possible.
    - `Email__Provider` vaut `Smtp` par défaut ; `Fake` (tests, démo, développement) garde les e-mails sans les envoyer : la page le signale en orange et l'e-mail de test dit « gardé sur le serveur, pas envoyé ».
    - Sans aucun réglage, la page le dit (« Aucun e-mail ne part encore ») ; les e-mails demandés entre-temps sont perdus (journal du serveur). Quand le serveur d'envoi est injoignable, un e-mail repart après 1, 5, 15 puis 60 minutes, sauf si Linkivi redémarre entre-temps.
22. **Langue de la console** : une liste « Langue » en bas du menu de la console (English, Français). Le choix vaut tout de suite et est gardé sur le compte du super-administrateur, comme dans Mon compte.
23. **Supprimer le client** : bouton rouge sur la fiche d'un client. La fenêtre dit ce qui est effacé (comptes des membres, écrans, médias, listes, compositions, scènes, réglages), que c'est définitif, et demande de taper le nom du client ; le bouton rouge « Supprimer le client » efface tout de suite, comme la suppression 30 jours après la fin de l'essai (`facturation.md`, règle 4). Retour à la liste avec « Client « … » supprimé. ». Refusé pour un client qui paie par carte (le bouton n'apparaît pas et la fiche dit que l'abonnement doit d'abord prendre fin) et pour le client dont le compte du super-administrateur est membre.

**Écarts (règles 21 à 23)** : pas de journal des changements des e-mails, seulement la date et l'auteur du dernier enregistrement ; pas de bouton « Remplacer » pour le mot de passe (un nouveau mot de passe tapé remplace l'ancien) ; les écrans d'un client supprimé ne reviennent pas tout seuls au code de connexion s'ils étaient hors ligne : ils le montrent à leur prochain contact.

### Stockage des médias (validé le 2026-12-21, maquette `console-stockage-medias.html` ; ADR 0041)
24. **Bloc « Stockage des médias »**, en tête de Console › Intégrations, pour le super-administrateur seul : deux lignes toujours visibles, **Disque du serveur** (état « Utilisé » avec la taille et le nombre de fichiers, ou « Fichiers de travail seulement ») et **Stockage objet** (« Non branché », « Utilisé », « Déplacement N % »). Les clients ne voient aucune différence.
    - **Brancher** ouvre la fenêtre : fournisseur **Infomaniak Public Cloud** (adresse `https://s3.pub1.infomaniak.cloud/` et région `us-east-1` remplies) ou **Autre compatible S3** (adresse en https et région à saisir), nom du conteneur, clé d'accès, clé secrète. À droite, « Ce qui va changer ».
    - **Tester**, sans rien enregistrer : le conteneur existe et est **privé** (un conteneur public est refusé), un fichier d'essai est écrit, lu, lu par un lien signé puis effacé ; la fenêtre dit si les versions sont activées (conseillé, réglé dans le Manager). Un échec dit la cause : champ manquant, adresse non https, stockage injoignable, clés refusées (avec le code du fournisseur), conteneur introuvable, conteneur public, fichier d'essai en échec.
    - **Enregistrer** n'est actif qu'après un test réussi ; il refait le test, garde les clés (clé secrète chiffrée, jamais réaffichée, « Remplacer la clé ») et règle chez le fournisseur l'accès des navigateurs aux liens signés (CORS : lecture seule, toute origine). Effet immédiat, sans redémarrage.
    - Un seul conteneur pour tous les clients, rangé par entreprise comme sur le disque (`entreprise/média.ext`).
    - **En secours** (comme la règle 16), `Storage__S3__Address`, `Storage__S3__Region`, `Storage__S3__Bucket`, `Storage__S3__AccessKey` et `Storage__S3__SecretKey` posées sur le serveur l'emportent : la fenêtre l'affiche « Réglé sur le serveur », sans champ.
25. **Où vont et d'où se lisent les fichiers** une fois le stockage branché : les nouveaux médias, miniatures et bandes vidéo vont dans le stockage objet ; ffmpeg convertit toujours sur le serveur, puis le fichier est envoyé. Un fichier encore sur le disque y est lu ; sinon le back-office et les écrans le **téléchargent directement dans le stockage** par un lien signé valable **1 heure**. Un écran demande d'abord le lien ; si le lien échoue (expiré, refusé), il télécharge par le serveur comme avant. Les anciens players et l'app Android TV (qui télécharge elle-même) passent encore par le serveur.
26. **Débrancher** n'est possible que si le stockage ne contient aucun média et qu'aucun déplacement n'est en cours (« Impossible tant que le stockage objet contient des médias. »). Pas de retour vers le disque dans la console.
27. **Déplacer les médias existants** : « Déplacer vers le stockage objet » envoie en arrière-plan, un par un, les fichiers restés sur le disque. Un fichier n'est effacé du disque qu'une fois sa copie vérifiée (même taille) ; les écrans continuent de jouer. Barre de progression (fichiers et taille), « Mettre en pause » puis « Reprendre le déplacement » ; un serveur redémarré reprend seul. Un fichier qui échoue est réessayé une minute plus tard. Lancer et mettre en pause sont notés au journal, avec le branchement, la clé remplacée, l'accès des navigateurs réglé et le débranchement.

**Écarts (règles 24 à 27)** : la ligne « Stockage objet » ne donne pas la taille occupée dans le stockage (seulement celle restée sur le disque) ; le logo d'Infomaniak n'est pas affiché (icône nuage générique) ; la fenêtre se recharge toutes les 5 secondes pendant un déplacement.

### État du serveur (validé le 2026-12-23, maquettes `console-etat-serveur.html` pour les alertes et les petites fenêtres, `console-etat-serveur-simple.html` pour la page et les mises à jour ; ADR 0047 et 0050)
28. **Page « État du serveur »** de la console, pour le super-administrateur seul. En haut, « Tout va bien », ou une ligne par problème, le plus grave d'abord, avec le bouton ou la commande qui le règle. Dessous, **six cartes** : une mesure, une précision, et un voyant qui est le plus grave de ceux qu'elle contient (point vert, « À surveiller » en orange, « Problème » en rouge, rien si ce n'est pas mesuré). Un clic ouvre le détail dans une fenêtre. Le menu de la console porte le nombre de problèmes rouges sur toutes ses pages.
    - **Serveur** : disque et ce qui le remplit, mémoire et processeur, programmes (Linkivi et sa version, PostgreSQL, Caddy), certificats, Debian. **Sauvegardes** : celle de la nuit, la copie sur le PC. **Vidéos** : conversions (règle 30), fichiers temporaires (règle 31). **Écrans** et **Services extérieurs** (règle 34). **Erreurs** : leur nombre, sans voyant (règle 35).
    - « Services extérieurs » ne compte que ceux dont Linkivi se sert ; les autres tiennent en une phrase au bas de la fenêtre.
    - Les heures sont celles du navigateur de la personne, sans les secondes ; celles d'une alerte par e-mail restent celles du serveur.
    - Linkivi vérifie tout chaque minute (mises à jour de Debian toutes les 6 heures, certificats une fois par jour). « Vérifier à nouveau » relit tout. La page ouverte se relit toutes les 30 secondes.
    - Linkivi **n'a aucun droit d'administration** : un service arrêté montre la commande à copier. Seules les trois actions de la règle 36 passent par le VPS, qui les vérifie. Une mesure illisible est « Non mesuré », ni bonne ni mauvaise, et n'envoie pas d'alerte.
29. **Seuils**, fixes :
    - disque : orange à 80 %, rouge à 90 %, avec une prévision (« Plein dans environ 5 mois ») tirée d'une mesure par jour sur 30 jours, dès une semaine de mesures en hausse ;
    - sauvegarde de la nuit : rouge après 26 heures sans réussite, si la tâche est désactivée ou jamais installée ; orange si son script est l'ancien, qui ne dit rien ;
    - copie sur le PC, notée à la main (« Noter une copie ») : orange après 8 jours, ou si aucune n'est notée ;
    - certificats : orange à moins de 14 jours de la fin, rouge à moins de 5, ou si l'adresse principale n'en présente plus ;
    - mémoire : orange à 90 % ; processeur : orange quand le travail en attente dépasse deux fois sa capacité pendant 15 minutes ;
    - mises à jour de Debian : orange si l'une concerne la sécurité ou si un redémarrage est nécessaire ;
    - Caddy arrêté : rouge.
30. **Conversions de vidéos** de tous les clients : en cours, en attente, bloquées, et en échec depuis moins de 7 jours. Chaque ligne montre le client, la durée et le poids, **jamais le nom de la vidéo**.
    - Une conversion qui n'avance plus depuis **15 minutes** est « Bloquée » (rouge). Après **30 minutes**, Linkivi la met de côté seul (échec) et passe à la suivante.
    - « Annuler » arrête une vidéo en cours ou en attente : elle passe en échec chez le client. « Relancer » remet une vidéo bloquée ou en échec au bout de la file.
    - La vidéo d'origine d'une conversion en échec est gardée **7 jours** ; elle part tout de suite si le client supprime la vidéo, ou s'il est lui-même effacé.
31. **Fichiers temporaires** : un fichier du dossier de travail qui ne sert à aucune vidéo en cours, en attente ou à relancer est « oublié ». Ceux de plus de 24 heures partent seuls chaque nuit à 3 h ; « Nettoyer » supprime tout de suite ceux qui n'ont pas bougé depuis une heure (un import en cours n'est pas touché).
32. **Alertes par e-mail** : disque, sauvegarde, conversion bloquée, adresses HTTPS (Caddy, certificats) et application (règle 34), chacune avec son interrupteur. Un seul e-mail par problème, un autre s'il passe de l'orange au rouge, un rappel par jour tant qu'il reste rouge, puis « Réglé » avec sa durée, 5 minutes après la dernière fois où il a été vu. Destinataire : le super-administrateur par défaut ; plusieurs adresses possibles. « Envoyer une alerte de test » n'enregistre rien. Les autres voyants restent sur la page seulement. Langue : celle du super-administrateur.
33. **Surveillance extérieure** : `/health` répond si Linkivi et sa base marchent ; `/health/server` répond « OK », ou « Problem » (code 503) quand un voyant est rouge ou que Linkivi ne vérifie plus rien depuis 10 minutes. Sans connexion et sans aucun détail. Un service extérieur les appelle (`serveur.md`) : lui seul prévient quand le serveur entier est tombé.
34. **Application**, ce dont les clients se servent :
    - **écrans** : en ligne sur le total. Rouge quand beaucoup perdent le contact presque en même temps : en 10 minutes, au moins 5 écrans, chez au moins 2 clients, et 40 % de ceux qui étaient en ligne. Le problème dure jusqu'à leur retour. Un écran seul n'alerte pas ici, et la ligne est « Non mesuré » les 10 premières minutes après un démarrage de Linkivi ;
    - **e-mails** : envoyés et en échec sur 24 heures, avec la cause du dernier échec. Orange dès un échec, rouge si les 3 derniers ont échoué (depuis le dernier réglage du serveur d'envoi). Un envoi réussi au deuxième essai n'est pas un échec, et les alertes elles-mêmes ne comptent pas. Linkivi garde 30 jours la date et la cause, **jamais l'adresse ni le sujet** ;
    - **paiements Stripe** : lu toutes les heures, seulement s'il est branché. Orange si Stripe n'a pas pu livrer une notification depuis 3 jours, toutes les adresses du compte Stripe comprises ;
    - **stockage objet, Canva, Google, météo** : Linkivi suit ses vrais appels, sans en faire d'autres. Orange après 3 échecs de suite (pas de réponse, panne du service, trop d'appels) ; un refus comme « introuvable » n'est pas une panne. « Non mesuré » tant qu'aucun appel n'a eu lieu depuis le démarrage.
35. **Dernières erreurs** : celles du journal de Linkivi, regroupées sur 7 jours, avec leur nombre et la dernière fois ; gardées 30 jours. « Détail » montre la version, l'endroit et le texte technique ; « Copier pour Claude » copie le tout. Les adresses, textes cités, identifiants, mots de passe et clés y sont remplacés par « *** ». Une erreur n'a pas de voyant et n'envoie pas d'alerte.

36. **Mises à jour**, sous les cartes : une ligne et un bouton pour chacune des trois actions, les seules que le serveur accepte.
    - **Déployer le serveur** : la fenêtre donne la version en place, celle qui est prête (la dernière de la branche principale) et la liste des PR à installer. Si les tests de cette version tournent encore ou ont échoué, elle le dit en orange, sans bloquer. C'est la version affichée qui est installée, même si une autre PR est fusionnée entre-temps. Le serveur refuse une version hors de la branche principale, ou plus ancienne que celle en place.
    - **Déployer les players** : pour Android TV et Raspberry Pi, la version en téléchargement et celle d'après, tirée de la dernière version dont **tous** les tests sont passés. Un player déjà en place et plus récent n'est jamais remplacé par un plus ancien ; s'il n'y a rien de plus récent, le bouton est éteint.
    - **Redémarrer Linkivi**.
    - Le bouton est éteint quand tout est à jour, quand les versions n'ont pas pu être lues, ou pendant une autre action. Les versions sont relues toutes les 5 minutes au plus, ou avec « Vérifier à nouveau ».
37. **Mot de passe de déploiement** : le même pour les trois actions, différent de celui du compte, choisi sur le VPS (12 caractères au moins) et vérifié par le VPS. Linkivi le transmet sans le garder ni l'écrire dans son journal. Après 5 erreurs, rien n'est accepté pendant 15 minutes, même avec le bon mot de passe. Tant que l'installation n'est pas faite sur le VPS, les boutons sont éteints et la page donne la commande.
38. **Avancement** : une fenêtre montre les étapes et se met à jour seule, même pendant le redémarrage de Linkivi ; la fermer n'arrête rien. Une seule action à la fois.
    - Une **sauvegarde** précède chaque déploiement du serveur ; si elle échoue, rien n'est déployé.
    - Si la nouvelle version ne répond pas après 2 minutes, le VPS **remet la précédente**. Si la nouvelle avait déjà changé la base, il ne remet rien : l'ancienne pourrait ne plus la comprendre.
    - Un échec donne le journal, nettoyé comme une erreur (règle 35), et « Copier le journal pour Claude ». Il reste en orange en haut de la page pendant une journée, ou jusqu'à une action réussie, et part par e-mail avec les alertes « Application », dès que Linkivi répond.

**Écarts (règles 34 et 35)** : le titre d'une erreur est le texte anglais du journal, avec ses champs vides (« {Screen} ») au lieu des valeurs ; les 20 plus récentes sont montrées.

**Écarts (règles 28 à 33)** : le bouton de la fenêtre « Annuler » une conversion est rouge ; l'alerte dit la mise de côté à venir, pas la liste des vidéos en attente ; pas de lien vers le guide quand la sauvegarde manque, la commande d'installation suffit.

### Accueil (validé le 2026-12-24, maquette `console-accueil.html`)
39. **Page « Accueil »**, à `/console`, pour le super-administrateur seul : elle dit qui a besoin de l'équipe aujourd'hui et où en est Linkivi. De haut en bas : « À faire », quatre chiffres, les derniers clients ; « Nouveau client » en haut à droite. La page se relit toutes les 30 secondes, comme « État du serveur ». Les jours sont ceux du navigateur de la personne. La liste des clients est la deuxième entrée du menu. Pas de graphique : Linkivi ne garde pas l'historique de ces chiffres.
40. **À faire**, dans cet ordre ; une ligne part seule quand le problème est réglé, et au-delà de six, « Voir les N autres » déplie la suite :
    - **Serveur** : chaque voyant rouge de « État du serveur » (« Voir ») ;
    - **Paiement** : carte refusée, avec le jour de la suspension (`facturation.md`, règle 13 ; « Voir ») ;
    - **Essai** : fin dans 2 jours ou moins, sans offre choisie, avec le nombre d'écrans connectés (« Prolonger » ouvre la fenêtre de la règle 4) ;
    - **Invitation** : sans réponse depuis 3 jours (« Renvoyer » l'envoie tout de suite) ; elle remplace la ligne « Essai » du même client ;
    - **Résiliation** : l'abonnement prend fin dans 30 jours ou moins (« Voir ») ;
    - **Suppression** : les données d'un client suspendu seront effacées dans 7 jours ou moins (« Voir »).
    Les lignes « Serveur » et « Paiement » sont les urgentes. Sans rien à faire, une phrase le dit, avec l'état du serveur, ou dit qu'il n'a pas pu être vérifié. Les écrans hors ligne d'un client n'y sont pas : beaucoup de clients éteignent leurs écrans le soir.
41. **Quatre chiffres**, sans les clients suspendus ; chacun ouvre la page qui le détaille :
    - **Clients** actifs, et les nouveaux en 30 jours ;
    - **Essais** en cours, et ceux qui se terminent d'ici 2 jours, sinon la prochaine fin ;
    - **Revenu** par mois, hors TVA, en francs entiers : ce que rapportent les abonnements payés par carte, stockage en plus compris. Un paiement par an compte pour un douzième. Un abonnement qui attend son premier paiement et une offre donnée par l'équipe comptent zéro ; un abonnement dont la carte est refusée compte jusqu'à sa fin. C'est une estimation : les montants encaissés sont chez Stripe. « Stripe n'est pas branché » ou « Mode test » le cas échéant ;
    - **Écrans** en ligne sur le total (règle 8), et les hors ligne avec leur nombre de clients, qui ouvrent la liste filtrée.
42. **Derniers clients** : les cinq derniers créés, avec leur offre, leurs écrans (« Aucun écran » montre qui n'a pas réussi à démarrer) et le jour de leur création.

**Écarts (règles 39 à 42)** : une ligne « Serveur » reprend la phrase de « État du serveur », sans seconde ligne ; le revenu d'un paiement par an est calculé avec le nombre de mois offerts d'aujourd'hui, pas celui du jour de l'achat ; le filtre « Avec écrans hors ligne » de la liste ne montre plus les clients suspendus.

## Parcours
À rédiger une fois l'inventaire validé.

## Cas limites et erreurs
À rédiger une fois l'inventaire validé.

## Droits
Équipe Linkivi seulement (super-administrateur).

## Dépendances
Dépend de : tous les modules (lecture). Expose : `/health/server` (règle 33).

## Hors périmètre
- Marque blanche : revendeurs, domaines, marque, espace revendeur
- Domaines propres

## Vérifications réelles
Rien.
