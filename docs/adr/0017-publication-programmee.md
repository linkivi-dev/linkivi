# ADR 0017 — Publication programmée par un service de fond

- **Statut** : acceptée
- **Date** : 2026-12-03
- **Décidé par** : Ludovic Prieur (« oui et tu peux coder » sur `maquettes/ecrans-publication-programmee.html`, 2026-12-03)

## Contexte
« Publier » (ADR 0014) se fait pendant une requête d'une personne connectée : ses droits et son organisation viennent de sa session. Une publication programmée part au moment voulu, sans personne connectée, et doit garder les mêmes règles (zones d'un Éditeur, liste partagée, tout ou rien).

## Décision
- **Table `screens.scheduled_publications`** : moment, auteur, état (prévue, faite, échouée, close, annulée), raison d'un échec. Chaque écran programmé la référence (`screens.screens.scheduled_publication_id`). Le contenu n'est pas copié : ce qui part est l'état au moment voulu.
- **Service de fond `ScheduledPublisher`** dans le module Écrans : toutes les 30 secondes, il cherche les programmations prévues dont le moment est passé, toutes organisations confondues (seule lecture sans filtre d'organisation de ce service), et publie chacune dans un scope à part.
- **Agir au nom de l'auteur** : nouveau contrat `IActingPerson` dans `Linkivi.Accounts.Contracts`. `EnterAsync(compte)` remplit la personne et l'organisation du scope comme le ferait la session (compte, appartenance active). La publication passe ensuite par le même code que « Publier » : mêmes droits, même journal, mêmes signaux aux appareils. Compte supprimé ou désactivé : échec.
- **Rattrapage** : la recherche porte sur « moment passé et encore prévue », un arrêt du serveur est donc rattrapé à son redémarrage.
- **Un seul serveur** : la programmation passe à « faite » ou « échouée » dans la même sauvegarde que les écrans (contrôle de version d'EF Core). Plusieurs serveurs demanderont un verrou (`FOR UPDATE SKIP LOCKED`), noté pour plus tard.

## Options écartées
- Envoyer la version aux appareils à l'avance avec une heure d'activation : demande un changement du contrat player ; un écran hors ligne la reçoit à son retour, ce qui suffit en V1.
- Copier les écrans et les listes au moment de programmer : deux versions d'une liste à garder, contraire au modèle d'une seule version publiée (ADR 0014).
- Une tâche planifiée du système (cron) : une dépendance de plus sur le serveur, sans les tests du projet.

## Conséquences
- Le player et son contrat ne changent pas.
- `IActingPerson` est réservé aux services de fond ; il n'est jamais appelé pendant une requête.
