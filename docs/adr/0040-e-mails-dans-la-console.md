# ADR 0040 — Le serveur d'e-mails se règle dans la console

- **Statut** : proposée (2026-12-21)
- **Date** : 2026-12-21
- **Décidé par** : Ludovic Prieur (« oui code le », 2026-12-21, à la proposition d'une page « E-mails » avec un e-mail de test) ; schéma proposé par Claude

## Contexte
Jusqu'ici le serveur SMTP se posait dans `/etc/linkivi.env` (`Email__Provider`, `Email__Smtp__*`) et il fallait redémarrer Linkivi pour le changer. L'installation sur le nouveau serveur a montré qu'un réglage oublié (`Email__Provider=Fake`) coupe tous les e-mails sans que rien ne le montre. Les intégrations se règlent déjà dans la console (ADR 0035) ; les e-mails suivent la même idée.

## Décision
- Le module **`Linkivi.Notifications`** gagne une base, schéma **`notifications`**, table **`email_settings`** : une seule ligne (id 1) avec serveur, port, nom d'utilisateur, **mot de passe chiffré** par ASP.NET Data Protection (protecteur `Linkivi.Notifications.Smtp`), expéditeur, date et auteur de l'enregistrement. Aucune organisation : c'est un réglage de la plateforme.
- **Ordre de lecture** (`EmailSettingsSource`) : `Email:Smtp:Host` dans la configuration du serveur l'emporte (secours), sinon la ligne de la console, gardée en mémoire une minute et relue tout de suite après « Enregistrer » sur le même serveur.
- **`Email:Provider`** vaut `Smtp` par défaut (il n'est plus obligatoire) ; `Fake` reste pour les tests, la démo et le développement, et la console le signale.
- **Transport** (`IEmailTransport`) : MailKit en vrai (port 465 : TLS dès la connexion ; autre port : STARTTLS obligatoire ; 15 s), faux transport en mode `Fake` (hôte en `.invalid` injoignable, mot de passe `refused` refusé, sinon l'e-mail va dans la boîte de test). « Enregistrer » se connecte et s'identifie sans envoyer ; « Envoyer un e-mail de test » envoie vraiment, sans rien enregistrer. Les échecs sont rangés en quatre causes, jamais la réponse brute du serveur.
- La page est dans le module (`/console/emails`), réservée au super-administrateur, comme les autres pages de la console.

## Options écartées
- Garder le SMTP en variables d'environnement seulement : redémarrage à chaque changement, aucun moyen de tester depuis l'interface.
- Mettre le SMTP dans le module Intégrations : ce n'est pas un fournisseur branché par usage, et l'envoi est déjà dans Notifications.
- Exiger un e-mail de test réussi avant d'enregistrer : un e-mail par enregistrement ; la connexion avec identification suffit à vérifier les réglages.

## Conséquences
- Une migration `CreateEmailSettings` ; rien ne change pour un serveur qui garde ses `Email__Smtp__*`, sinon qu'il les voit « Réglé sur le serveur » dans la console.
- Une installation neuve n'a plus besoin d'aucune ligne `Email__*` : les e-mails partent dès que la console est réglée. Sans réglage, un e-mail demandé est perdu et noté au journal du serveur.
- Perdre les clés de Data Protection oblige à retaper le mot de passe (la page le demande).
