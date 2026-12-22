# Comptes connectés, drives, sources de données

- **Statut** : compte Canva validé le 2026-12-12 (maquette `applications-canva.html`) ; modèle commun des comptes connectés validé le 2026-12-13 (règles 6 à 10 ; déclaration commune dans Console › Intégrations codée) ; le reste : inventaire fait (à valider)
- **Plan minimum** : Essential
- **Mode** : compte Canva en Simple et Expert ; le reste en Expert seulement
- **Maquettes** : `maquettes/applications-canva.html` (compte Canva, validée le 2026-12-12) ; à reprendre du POC : `assistant-drive-selection.html`, `modeles-sources-de-donnees.html`

## But
Brancher Linkivi sur les services du client (stockage en ligne, calendriers, bases de données) pour que les écrans suivent tout seuls.

## Inventaire du POC
| Fonction du POC | Décision | Remarque |
|---|---|---|
| Compte connecté par fournisseur (Microsoft, Google, Dropbox…), partagé par les applications de ce fournisseur | garder | Hors V1, mais le modèle (un compte par fournisseur et par organisation) est à garder. |
| OAuth avec PKCE, jetons chiffrés, reconnexion signalée | garder | Hors V1. |
| Google Drive, OneDrive, Dropbox, Nextcloud, SFTP : dossier synchronisé vers la médiathèque | simplifier | Hors V1 ; au retour, un seul modèle « source de fichiers synchronisée ». Jamais essayé sur de vrais serveurs. |
| Canva : dossiers synchronisés, assistant d'ajout | simplifier | Après la V1 ; un design choisi dans une liste, sans dossier synchronisé (`applications.md`, règles 85 à 97). Jamais essayé avec un vrai compte. |
| Immich | simplifier | Après la V1 : un serveur Immich par entreprise, des albums dans les listes (règles 11 à 15 ; `applications.md`, règles 103 à 119). |
| Sources de données (SQL Server, PostgreSQL, MySQL, API, fichiers), jeux de données, historique | abandonner | Hors V1 (plan Pro). |
| Relais installé chez le client (sortant seulement, lecture seule) | abandonner | Hors V1 ; vient avec les sources de données et Home Assistant. |
| Faux fournisseur pour chaque service externe | garder | Règle du projet. |

## Questions ouvertes
1. Après la V1, quel connecteur d'abord : Canva, Microsoft 365 ou Google ? (Canva a sa maquette validée.)

## Règles
### Compte Canva (maquette `applications-canva.html`, validée le 2026-12-12)
1. **Un compte Canva par entreprise**, partagé par tous ses membres : tous les éditeurs voient ses designs. Linkivi lit seulement (designs, leur contenu, le profil) ; il ne modifie et ne publie jamais rien dans Canva. Les jetons sont chiffrés.
2. **Connecter, reconnecter, déconnecter** : propriétaire et administrateurs, dans Réglages › Applications (ligne Canva : avatar, adresse, « Voir le compte », « Déconnecter »). Éditeurs : voient le compte, sans bouton.
3. **Déconnecter** : bouton non rouge, confirmation courte ; rien n'est effacé, les contenus passent avec les pages déjà exportées, plus de mise à jour ni d'ajout. Avec un autre compte, les designs de l'ancien ne se mettent plus à jour (« Design introuvable dans ce compte »).
4. **Compte perdu** (accès retiré dans Canva, expiré) : « À reconnecter » dans Réglages, dans les « À faire » de l'Accueil du propriétaire et des administrateurs, sur les lignes des listes et dans les fenêtres ; les écrans continuent. Pas d'e-mail en V1.
5. Un faux fournisseur Canva sert aux tests et aux données de démo.


### Modèle commun des comptes connectés (proposé le 2026-12-13, à valider)
Canva est le premier ; PowerPoint, Excel, OneDrive (compte Microsoft), Google Slides, Docs, Sheets, Drive (compte Google) suivent le même modèle.

6. **Un compte par fournisseur et par entreprise**, partagé par **toutes les applications de ce fournisseur** : connecter le compte Microsoft une fois sert à PowerPoint, Excel et OneDrive. Réglages › Applications montre le compte sous le groupe de ses applications (comme Canva, règle 2), avec la liste des applications qui s'en servent.
7. **Droits demandés au fil des applications** : chaque application déclare les droits dont elle a besoin. Connecter demande ceux des applications installées ; installer une nouvelle application du même fournisseur qui demande plus de droits ouvre « Autoriser l'accès à vos <présentations> » (même fenêtre que la connexion, règle 87 d'`applications.md`) ; refuser laisse l'application installée mais « À autoriser ».
8. **Désinstaller** une application ne déconnecte le compte que si plus aucune application de ce fournisseur n'est installée (Canva : règle 95 d'`applications.md`).
9. **Ajouter une application liée à un compte** = une fiche d'application (nom, rubrique, fournisseur, droits, aperçu du Store) et son contenu ; la connexion, le stockage chiffré des jetons, « À reconnecter », le verrou et la console sont communs et ne se recodent pas.
10. **Compte d'entreprise ≠ connexion des personnes** : le compte connecté appartient à l'entreprise (connecté par le propriétaire ou un administrateur), même si cette personne se connecte à Linkivi avec le même fournisseur (`comptes.md`, règle 26). Chez Microsoft, l'administrateur du client peut devoir autoriser Linkivi pour son organisation : la fenêtre le dit (« Votre administrateur Microsoft doit autoriser Linkivi »).

### Serveur Immich (maquette `applications-immich.html`, validée le 2026-12-20)
11. **Un serveur Immich par entreprise**, partagé par tous ses membres : adresse du serveur et clé d'API d'un compte Immich. Immich n'a pas de connexion pour les applications des autres : pas de page « Autoriser », rien dans la console. Linkivi lit seulement ; la clé n'a besoin que des droits de lecture.
12. **Adresse** : https obligatoire, joignable depuis Internet ; une adresse du réseau local, un nom sans domaine, `localhost`, `.local` ou `.internal` sont refusés, à la saisie et à chaque appel une fois le nom résolu (pas de lecture du réseau interne de Linkivi). Pas de redirection suivie, pas de certificat fait maison. Immich 3 ou plus récent.
13. **Clé** gardée chiffrée, jamais remontrée (seuls ses 4 derniers caractères sont visibles), jamais envoyée aux écrans. « Tester » et « Connecter » vérifient la version, la clé, ses droits et lisent le nom du compte et le nombre d'albums.
14. **Connecter, changer la clé, déconnecter** : propriétaire et administrateurs, dans Réglages › Applications. Changer la clé ou l'adresse remplace le serveur ; déconnecter n'efface rien d'autre. Désinstaller Immich déconnecte aussi le serveur.
15. **Serveur perdu** : une clé refusée par Immich (supprimée, expirée) rend le serveur « À reconnecter » (Réglages, « À faire » de l'Accueil, lignes et fenêtres des contenus) ; les écrans continuent. Un serveur seulement injoignable n'est pas « à reconnecter » : seules la lecture et la mise à jour échouent, avec « Réessayer ».

### Compte Google (maquette `applications-google.html`, validée le 2026-12-22 ; ADR 0043)
16. **Un compte Google par entreprise**, partagé par Google Slides, Sheets, Docs et Drive. Un compte de l'entreprise est conseillé plutôt qu'un compte personnel. Linkivi lit **seulement les fichiers choisis** dans la fenêtre de Google, jamais les autres, et n'en modifie, partage ni supprime aucun.
17. **Connecter** : propriétaire et administrateurs, par la page de Google. Accès refusé, case d'accès aux fichiers non cochée, compte bloqué par l'administrateur Google de l'entreprise ou Google qui ne répond pas : la fenêtre le dit, propose de recommencer, et rien n'est enregistré. L'accès est gardé chiffré et jamais envoyé aux écrans ; la fenêtre de Google reçoit, dans le navigateur d'un éditeur, un accès d'une heure au plus aux seuls fichiers choisis.
18. **Déconnecter** retire l'accès chez Google ; les contenus placés continuent de passer sans se mettre à jour (les tableaux avec leurs dernières valeurs, les présentations, les documents et les fichiers de Google Drive avec leur dernière version). Désinstaller la dernière application Google déconnecte aussi le compte. Avec un autre compte, il faut parfois choisir de nouveau les fichiers.
19. **Compte perdu** (accès retiré chez Google, mot de passe changé) : « À reconnecter » dans Réglages, dans « À faire » de l'Accueil pour le propriétaire et les administrateurs, et dans les fenêtres. Les écrans continuent.

## Parcours
### P1 — Connecter le compte Canva
Propriétaire : Réglages › Applications → Ajouter une application → Documents → Canva → Installer → « Connecter votre compte Canva » → Se connecter à Canva → Canva : Autoriser → retour dans Réglages : « Le compte Canva « Horizon SA · Communication » est connecté. », le compte sous la ligne Canva → Déconnecter → confirmer → « Aucun compte Canva connecté ».

## Cas limites et erreurs
- Canva refuse l'accès ou ne répond pas pendant la connexion : la fenêtre le dit (« Accès refusé », « Canva ne répond pas ») et propose de réessayer ; rien n'est enregistré.
- Retour de Canva sans l'état donné à ce navigateur pour cette entreprise (lien forgé, plus de 10 minutes, autre entreprise) : traité comme « Canva ne répond pas » ; rien n'est enregistré.
- Serveur sans application Canva déclarée : « Canva n'est pas encore branché sur ce serveur », sans bouton pour réessayer ; Canva reste installée.
- Fournisseur non branché dans la console (`administration.md`, règle 10) : les applications de ce fournisseur sont verrouillées (`applications.md`, règle 98) ; ses comptes déjà connectés sont gardés et reviennent quand on rebranche.
- Un éditeur ou un lecteur qui ouvre l'adresse de connexion revient sur Réglages › Applications sans rien changer.
- Désinstaller Canva déconnecte aussi le compte.
- Reconnecter (un autre compte ou le même) remplace le compte et révoque l'accès précédent chez Canva.
- Deux réponses de Canva au même moment pour la même entreprise (double clic sur « Autoriser ») : la seconde est traitée comme « Canva ne répond pas ».
- L'adresse de connexion ne sert que si Canva est installée et activée ; sinon retour à Réglages › Applications.

## Droits
Propriétaire et administrateurs.

## Dépendances
Dépend de : `organisations`. Expose : comptes et fichiers synchronisés à `medias` et `applications`.

## Hors périmètre
- Tous les connecteurs en V1
- Canva : mise à jour automatique, un compte par personne, dossiers synchronisés

## Vérifications réelles
- Chaque connecteur avec un vrai compte, avant sa mise en vente
- Canva : intégration validée par Canva avant la mise en vente
- Google : un vrai compte Google, gratuit et professionnel (`verifications-reelles.md`)
- Immich : un vrai serveur Immich 3 et un Immich 4, publiés en https, avec une clé aux seuls droits de lecture
