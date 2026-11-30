# ADR 0005 — Comptes, sessions et envoi d'e-mails

- **Statut** : acceptée
- **Date** : 2026-11-30
- **Décidé par** : Ludovic Prieur, le 2026-11-30

## Contexte
La brique « Comptes et organisation » (specs `comptes.md` et `organisations.md`, validées le 2026-11-30) demande : mots de passe hachés, blocage après échecs, liens de vérification et de réinitialisation à usage unique, sessions de 14 jours, un compte membre de plusieurs organisations, et l'envoi d'e-mails. L'inscription touche deux modules (comptes et organisations) et doit être tout ou rien.

## Décision
- **ASP.NET Core Identity** (`Microsoft.AspNetCore.Identity.EntityFrameworkCore`) dans le module `Linkivi.Accounts`, schéma `accounts`. Identity gère hachage, blocage (5 échecs, 15 minutes), jetons de vérification (24 h) et de réinitialisation (1 h). Changer de mot de passe change le « tampon de sécurité » : les anciens liens et les autres sessions deviennent invalides.
- **Session par cookie** chiffré, 14 jours glissants, `HttpOnly`, `SameSite=Lax`, `Secure` en HTTPS. L'organisation choisie est dans le cookie ; à chaque requête, l'appartenance est revérifiée auprès du module organisations.
- **Clés de chiffrement** (Data Protection) stockées dans PostgreSQL (schéma `accounts`), pour que les sessions survivent à un redémarrage.
- **Organisations** dans le module `Linkivi.Organizations`, schéma `organizations` : organisation, zone, appartenance (compte, rôle, périmètre). Le module comptes ne connaît que l'interface `Linkivi.Organizations.Contracts`.
- **Inscription tout ou rien** par compensation : le compte est créé, puis l'organisation ; si la seconde étape échoue, le compte est supprimé. Une transaction partagée entre deux schémas obligerait les modules à partager leur connexion.
- **E-mails** derrière `IEmailSender` (`Linkivi.Notifications.Contracts`). Deux fournisseurs : SMTP avec **MailKit** pour le serveur, et un **faux fournisseur** qui garde les e-mails en mémoire, utilisé par les tests, la démo et le développement local. Le fournisseur et le serveur SMTP se règlent par la configuration (`Email:Provider`, `Email:Smtp:*`), jamais dans le dépôt.
- **Super-administrateur** créé au démarrage depuis les variables `Platform__SuperAdmin__Email` et `Platform__SuperAdmin__Password` s'il n'existe pas.
- **Langue** : liste déroulante en formulaire `GET /culture?culture=..&returnUrl=..` ; connecté, le choix est aussi enregistré sur le compte.

## Options écartées
- Fournisseur d'identité externe (Keycloak, Entra ID, Auth0) — un service de plus à héberger ou à payer, sans besoin en V1 ; Microsoft et Google viendront comme connexions externes d'Identity.
- Authentification « maison » — hachage, jetons et blocage sont faciles à rater ; Identity est éprouvé.
- `System.Net.Mail.SmtpClient` — déconseillé par Microsoft pour les nouveaux développements ; MailKit est la référence recommandée.
- Jetons JWT dans le navigateur — inutiles pour un back-office rendu par le serveur, et plus difficiles à révoquer qu'un cookie.

## Conséquences
- Nouvelles dépendances : `Microsoft.AspNetCore.Identity.EntityFrameworkCore`, `Microsoft.AspNetCore.DataProtection.EntityFrameworkCore`, `MailKit`.
- Les tests lisent les e-mails dans le faux fournisseur pour suivre les liens (vérification, réinitialisation).
- Réception réelle des e-mails (SMTP du serveur, indésirables) : dans `docs/verifications-reelles.md`.
- Les players n'utilisent pas ces sessions : ils auront leur propre authentification (contrat OpenAPI, brique écrans).
