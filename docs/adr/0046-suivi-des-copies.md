# ADR 0046 — Un suivi commun des copies vers la médiathèque

- **Statut** : proposée (2026-12-22)
- **Date** : 2026-12-22
- **Décidé par** : à accepter par Ludovic Prieur avec la PR ; suit la maquette `medias-copie-en-cours.html`, validée le 2026-12-22

## Contexte
Canva, Google et Immich copient chacun à leur façon vers la médiathèque : les deux premiers en arrière-plan, sans rien dire de la fin ; Immich pendant la requête, page bloquée. La personne doit suivre une copie sur toutes les pages, l'annuler et savoir pourquoi elle échoue (`medias.md`, règle 26).

## Décision
- **Chaque module garde ses copies** dans ses tables et les expose par `ILibraryCopySource` (`Linkivi.Media.Contracts`) : dernière copie d'un fichier, copies suivies, annuler, fermer.
- **Le module Médias les réunit** (`ILibraryCopies`), ajoute la conversion des vidéos et les textes. Les pages ne parlent qu'à lui ; une nouvelle source n'a que `ILibraryCopySource` à écrire.
- **Immich** copie en arrière-plan, dans une table et une file à part (`immich.library_copies`) : un album en cours de copie pour une liste ne retarde pas une photo.
- **Avancement et annulation en mémoire** (`LibraryCopyRuns`) : un serveur, un processus. Annuler arrête la copie, puis efface sa ligne et les médias arrivés.
- **Le navigateur demande** l'avancement toutes les 2 secondes, seulement s'il montre une copie en cours. À un changement d'étape, il relit la page et ne remplace que les endroits marqués.

## Options écartées
- Une table commune des copies : la reprise de Google et celle de Canva dépendent de leurs propres lignes.
- SignalR ou événements envoyés par le serveur : une connexion ouverte par page pour un travail rare, alors que les autres avancements de Linkivi sont déjà lus à intervalle.
- L'avancement en base : une écriture par pour cent, pour une valeur utile quelques secondes.

## Conséquences
- Trois migrations : `AddCanvaExportClosed`, `AddGoogleCopyClosed` (les copies d'avant sont marquées fermées) et `AddImmichLibraryCopies`.
- Chaque page du back-office lit les copies suivies de l'entreprise (une petite requête par source).
- Avec plusieurs serveurs, l'avancement et l'annulation d'une copie en cours seraient à partager.
