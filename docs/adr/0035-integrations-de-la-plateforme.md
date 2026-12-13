# ADR 0035 — Les intégrations de la plateforme et la connexion par fournisseur

- **Statut** : acceptée (2026-12-13)
- **Date** : 2026-12-13
- **Décidé par** : Ludovic Prieur (« la console suffit », « on lui crée un espace », liste ouverte de fournisseurs ; maquette `console-integrations.html` validée le 2026-12-13 avec les 21 recommandations) ; schéma proposé par Claude

## Contexte
Canva (ADR 0034) lit son identifiant et son secret dans la configuration du serveur. D'autres services suivront : Microsoft et Google pour la connexion et pour leurs applications (PowerPoint, Excel, Slides, Docs…), Apple, GitHub, GitLab, LinkedIn, Facebook, Slack pour la connexion, et tout annuaire d'entreprise. L'utilisateur veut tout régler depuis la console, sans fichier ni redémarrage, et ajouter un fournisseur sans code (`administration.md`, règles 10 à 17 ; `comptes.md`, règles 19 à 26 ; `connexions.md`, règles 6 à 10 ; `applications.md`, règle 98).

## Décision
- Un module **`Linkivi.Integrations`**, schéma **`integrations`**, table **`providers`**. Une ligne par fournisseur **branché ou ajouté**. Ces lignes sont des réglages **de la plateforme**, pas d'une organisation : la table n'a **pas de filtre par organisation**, et seuls le super-administrateur et le code serveur la lisent. C'est la même exception que les comptes (`AccountsDbContext`).
- **Fournisseurs livrés** : décrits dans le code (`ProviderCatalog`), avec leur clé stable (`microsoft`, `google`, `apple`, `github`, `gitlab`, `linkedin`, `facebook`, `slack`, `canva`), leur protocole, leurs adresses, leurs droits et leurs usages (connexion, applications). Seuls l'identifiant client, le secret et les interrupteurs sont en base. **Fournisseurs ajoutés** : clé `custom-<n>`, nom, logo (PNG ou SVG nettoyé, 100 Ko au plus), protocole OpenID Connect (adresse de découverte) ou OAuth 2.0 (adresses d'autorisation, de jeton et de profil, droits, noms des champs identifiant, e-mail, e-mail vérifié, nom), tout en base.
- **Fournisseurs ajoutés, en pratique** (précisé le 2026-12-13, brique 3) : table `added_providers` du schéma `integrations` (réglages, logo, dernier test, essai en cours en `jsonb`) ; l'identifiant et le secret restent dans `providers`, comme pour les livrés. Linkivi les appelle avec un client HTTP gardé : https seulement, adresse publique vérifiée à la saisie puis à chaque connexion (résolution du nom par Linkivi, ce qui arrête le « DNS rebinding »), ni redirection ni proxy, 1 Mo et 10 secondes au plus. Le logo est servi par `GET /integrations/logo/{clé}` (sans connexion, `Content-Security-Policy: default-src 'none'; sandbox`, `nosniff`). Une clé `custom-<n>` n'est jamais redonnée : le journal la garde après la suppression. Les ports ne sont pas filtrés (une adresse publique sur un port quelconque est acceptée).
- **Secrets** (secret client, clé `.p8` d'Apple) chiffrés par ASP.NET Data Protection (clés déjà en base), jamais relus vers une page ni écrits au journal.
- **Valeur effective** : la configuration du serveur `<Clé>:ClientId` / `<Clé>:ClientSecret` (par exemple `Canva__ClientId`) l'emporte quand elle est posée ; sinon la console. La page le montre « Réglé sur le serveur ».
- **Contrat** `Linkivi.Integrations.Contracts` :
  - `IIntegrations.GetAsync(key)` rend les identifiants effectifs, ou rien si le fournisseur n'est pas branché ;
  - `IIntegrations.IsOnAsync(key, use)` dit si un usage (`SignIn`, `Apps`) est branché et activé ;
  - `ISignInProviders` liste les boutons de la page de connexion, dans l'ordre fixe.

  Canva le lit au lieu de `CanvaOptions` (`Canva:Source` reste dans la configuration).
- **Tester des identifiants sans personne connectée** : Linkivi appelle l'adresse de jeton avec un code bidon. Si le fournisseur répond `invalid_grant` (ou une erreur équivalente), il a reconnu l'identifiant et le secret ; s'il répond `invalid_client` / `unauthorized_client`, il les refuse. « Enregistrer » refait ce test et refuse des identifiants refusés. Le message brut du fournisseur est montré. Pour un **fournisseur ajouté**, le test est une vraie connexion d'essai du super-administrateur, dans une fenêtre, qui montre l'identité lue.
- **Application verrouillée** : `IIntegrations.IsOnAsync(<fournisseur>, Apps)` est lu par le Store, Réglages › Applications et la colonne des listes. Une application installée dont le fournisseur n'est pas branché est montrée « Indisponible pour le moment ». Son installation et le compte connecté sont gardés.
- **Connexion par fournisseur** :
  - Les échanges sont écrits par Linkivi, sans un gestionnaire d'authentification ASP.NET par fournisseur. Ceux-ci s'enregistrent au démarrage et ne peuvent pas suivre les fournisseurs ajoutés depuis la console.
  - Le parcours suit le modèle de Canva : `GET /login/provider/{key}` part avec un état, un PKCE et un nonce gardés dans un cookie chiffré de 10 minutes ; `GET /login/provider/{key}/callback` échange le code par le canal direct serveur à serveur. Apple poste sa réponse depuis son site (`form_post`) : le navigateur n'envoie alors pas les cookies `Lax` (état, session). Le callback accepte aussi `POST` et renvoie une petite page qui reposte la réponse depuis Linkivi, avec les cookies (précisé le 2026-12-13).
  - L'identité vient du **jeton d'identité** (OpenID Connect) ou de l'adresse de profil (OAuth 2.0). Le jeton reçu directement de l'adresse de jeton en HTTPS n'a pas à voir sa signature vérifiée (OpenID Connect Core, § 3.1.3.7). Linkivi vérifie l'audience, le nonce, l'expiration et l'émetteur.
  - Les identités liées utilisent la table de connexions externes d'ASP.NET Identity déjà présente (`AspNetUserLogins`), avec pour clé (fournisseur, identifiant chez le fournisseur).
  - Le super-administrateur se connecte seulement par mot de passe.
  - Une adresse garantie par un fournisseur prouve l'adresse d'un compte jamais vérifié : son mot de passe et ses identités posés avant sont retirés, ses sessions fermées. De même, « Mot de passe oublié » sur un compte jamais vérifié retire les identités liées avant (précisé le 2026-12-13).
- **Apple** : le secret client est un jeton ES256 signé avec la clé `.p8` (identifiants d'équipe et de clé). Linkivi le crée à chaque échange, valable 5 minutes : il n'y a rien à renouveler.
- **GitHub** : l'adresse vient de `/user/emails` (principale et vérifiée).
- **Faux fournisseur** pour les tests et la démo : `Integrations:Source` vaut `Web` (défaut) ou `Fake`. En `Fake`, les échanges passent par une page locale « Se connecter en tant que … » sans réseau, et « Tester » accepte tout identifiant qui ne commence pas par `refuse`. `Fake` est refusé au démarrage en environnement `Production` : il laisse entrer dans n'importe quel compte.

## Options écartées
- Un gestionnaire `AddOpenIdConnect` par fournisseur : la liste est fixée au démarrage, contraire à « ajouter sans redéploiement ».
- Des fournisseurs enregistrés par organisation : la console ne garde que l'inscription commune de Linkivi (décision du 2026-12-13).
- Une bibliothèque tierce de serveur d'identité (Duende, OpenIddict) : Linkivi n'émet pas de jetons, il n'en consomme que.

## Conséquences
- Une migration, `CreateIntegrations` ; aucune pour `AspNetUserLogins`, qui existe déjà.
- `CanvaOptions.ClientId` et `ClientSecret` ne sont plus lus que par la valeur effective : un serveur où `Canva__ClientId` est posé continue de marcher sans rien changer.
- Chaque fournisseur réel doit être essayé avec un vrai compte, et les guides de marque d'Apple, Google et Microsoft vérifiés sur les boutons (`verifications-reelles.md`).
- Le fournisseur des applications PowerPoint, Excel, Slides et Docs sera ce même registre, avec l'usage `Apps` et des droits ajoutés au moment de l'autorisation (`connexions.md`, règle 8).
