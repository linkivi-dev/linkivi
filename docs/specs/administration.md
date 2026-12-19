# Console d'administration et revendeurs

- **Statut** : console Clients validée en maquette le 2026-12-12, codée (brique `brique/console-clients`) ; Intégrations validées le 2026-12-13 (maquette `console-integrations.html`, ADR 0035) : règles 10 à 16 codées (brique `brique/integrations-console`) ; règle 17 : connexion avec les 8 fournisseurs préremplis codée (brique `brique/integrations-connexion`), « Ajouter un fournisseur » codé (brique `brique/integrations-ajout`)
- **Plan minimum** : —
- **Mode** : console de la plateforme
- **Maquettes** : `admin-console-clients.html` (validée le 2026-12-12)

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
| Réglages de la plateforme dans la console (SMTP, clés, quotas) | simplifier | Les intégrations (Canva, Microsoft, Google…) se règlent dans la console (règles 10 à 17, proposé le 2026-12-13) ; le reste (SMTP, quotas) reste en variables d'environnement. |
| Espace revendeur : clients, marque, équipe, abonnement, méthodes de connexion | abandonner | Hors V1 (décision du 2026-11-30). |
| Mise en ligne automatique d'un revendeur dans le proxy | abandonner | Définitif : lié à l'hébergement du POC. |
| Opportunités (offre Entreprise, pilotes) | abandonner | Définitif : relève d'un CRM. |
| Contrôle de session à chaque requête (compte et organisation suspendus) | garder | Y compris pour les connexions temps réel déjà ouvertes. |
| Compte super-administrateur de la plateforme, créé au premier démarrage | garder | Un seul compte, créé depuis la configuration du serveur ; aucun compte du POC repris. |

## Règles
Reprises de la maquette validée le 2026-12-12.
1. **Clients** : une seule page. Une ligne par client : nom et e-mail du propriétaire, offre en pastille (Essai, Essentiel, Pro, On premise ; sous Essai, les jours restants ou la date de fin), écrans en ligne sur le total (« 2 hors ligne » en rouge s'il y en a), date de création, état. Tri par nom. Recherche par nom ou e-mail ; filtres par état et par offre.
2. **États** : Actif ; Invitation envoyée (le propriétaire ne s'est pas encore connecté) ; Suspendu · fin de l'essai (avec la date de suppression des données, `facturation.md` règle 4) ; Suspendu par l'équipe.
3. **Créer un client** : nom, e-mail du propriétaire, offre (Essai par défaut, fin à 7 jours modifiable ; pas de date pour une offre payante). « Créer et inviter » envoie au propriétaire un e-mail pour choisir son mot de passe ; le lien vaut 7 jours, « Renvoyer l'invitation » en donne un nouveau et annule l'ancien. Les jours d'essai comptent dès la création. Un e-mail qui a déjà un compte est refusé. L'inscription libre reste possible ; les deux donnent le même client.
4. **Prolonger l'essai** : pour un client en Essai seulement. Comptée depuis la fin prévue, ou depuis aujourd'hui si l'essai est terminé ; prolonger un essai terminé réactive le client.
5. **Changer d'offre** : effet immédiat, pour une offre offerte sans paiement (testeurs, partenaires). Pour un client qui paie par carte, la fiche montre « Payé par carte, via Stripe » et « Changer d'offre » n'est pas proposé : son offre change depuis son compte (`facturation.md`, règles 10 et 11). Passer à une offre payante réactive un client suspendu par fin de l'essai. Repasser un client payant en Essai lui donne une nouvelle fin à 7 jours.
6. **Suspendre** : fenêtre de confirmation avec un motif facultatif, vu de l'équipe seule. Mêmes effets que la fin de l'essai (écrans « Compte suspendu », propriétaire et administrateurs en lecture seule), mais les données sont gardées jusqu'à la réactivation. Réactiver se fait en un clic, sans fenêtre. Ni « Suspendre » ni « Changer d'offre » ne sont rouges : rien n'est supprimé.
7. **Accès** : la console est à `/console`, pour le super-administrateur seul (`Platform__SuperAdmin__*`, avec `__Language` facultatif). Après sa connexion, il y arrive directement ; toute autre personne est refusée, et une requête envoyée à la main est refusée par le serveur.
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
18. **Page « Offres »** de la console, pour le super-administrateur seul : le prix HT par écran et par mois d'Essentiel et de Pro (CHF, deux décimales, plus de 0), le nombre d'abonnements payés par carte de chaque offre, et les mois offerts pour le paiement par an (0 à 11 ; 0 masque le paiement par an). « Enregistrer » prend effet tout de suite pour les nouveaux abonnements ; les abonnements en cours gardent leur prix (`facturation.md`, règle 15).

### Intégrations (validé le 2026-12-13 ; règles 10 à 17 codées)
Les services externes (Canva, Microsoft, Google, puis d'autres) se branchent **une fois pour toute la plateforme**, dans la console, sans fichier sur le serveur ni redémarrage. La console ne garde que la **déclaration de Linkivi chez chaque fournisseur** (identifiant et secret de l'application Linkivi), **commune à tous les clients et à tous les utilisateurs** ; elle ne contient jamais le compte d'un client ni d'une personne. Les comptes des entreprises (leur Canva, leur Microsoft, pour afficher leurs documents) se connectent dans leurs Réglages (`connexions.md`) et les personnes se connectent avec leur propre compte (`comptes.md`), toujours à travers cette déclaration commune.

10. **Page « Intégrations »** de la console, pour le super-administrateur seul : une ligne par **fournisseur** connu de Linkivi (logo, nom, état). États : **Non branché** ; **Branché** ; **Identifiants refusés** (le dernier essai a été refusé par le fournisseur). Une ligne dit aussi à quoi sert le fournisseur : « Connexion », « Applications » (avec leur nom : PowerPoint, Excel…), ou les deux.
11. **Brancher un fournisseur** : fenêtre de réglages avec l'identifiant client et le secret, et l'**adresse de retour** calculée par Linkivi depuis son adresse publique, en lecture seule avec « Copier », à coller dans le portail du fournisseur. « Tester » vérifie auprès du fournisseur que l'identifiant et le secret sont acceptés, sans rien enregistrer. « Enregistrer » refait le test et refuse des identifiants refusés par le fournisseur ; accepté, il prend effet tout de suite, sans redémarrage. Les logos sont les tracés officiels de chaque marque (maquette `console-integrations.html`, validée le 2026-12-13).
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

## Parcours
À rédiger une fois l'inventaire validé.

## Cas limites et erreurs
À rédiger une fois l'inventaire validé.

## Droits
Équipe Linkivi seulement (super-administrateur).

## Dépendances
Dépend de : tous les modules (lecture). Expose : rien en V1.

## Hors périmètre
- Marque blanche : revendeurs, domaines, marque, espace revendeur
- Domaines propres

## Vérifications réelles
Rien.
