# ADR 0020 — Programmation des listes et agenda des écrans

- **Statut** : acceptée
- **Date** : 2026-12-03
- **Décidé par** : Ludovic Prieur (« oui pour tes recommandations. Tu peux coder », maquette `ecrans-programmation-listes.html`, 10 décisions)

## Contexte
Une liste doit pouvoir remplacer la liste diffusée de certains écrans, certains jours, à certaines heures, pendant une période (`ecrans.md`, règles 31 à 40). L'écran doit changer de liste à la minute, même sans réseau, et une programmation attend « Publier » comme tout changement d'écran.

## Décision
- **Une table `screens.schedules`** dans le module Écrans : liste, cible (tous les écrans, des zones, des écrans) et ses identifiants (`uuid[]`), jours (masque de 7 bits, lundi = 1), début et fin en minutes depuis minuit (0 et 1440 pour toute la journée ; une fin avant le début passe minuit), période (dates facultatives), rang (0 = la plus prioritaire), en pause, date de création. Filtre global par organisation.
- **L'agenda d'un écran** = la liste ordonnée de ses créneaux (liste, jours, heures, période), calculée à partir des programmations actives qui le visent. À la publication, il est copié sur l'écran dans une colonne `published_agenda` (JSON) à côté de la liste publiée : comparer l'agenda calculé à l'agenda publié dit si l'écran attend « Publier ». Une programmation finie (période passée) ne compte plus dans la comparaison : rien n'attend « Publier » le lendemain de sa fin.
- **La révision de l'écran** inclut l'agenda publié et la révision de chaque liste programmée ; sans agenda, elle reste celle d'avant (aucun écran ne se recharge au déploiement).
- **Contrat `player-v1` étendu, compatible** : `PlayerState` reçoit `timeZone` (IANA) et `slots` (jours, début, fin, période, images de la liste). Le player choisit la première tranche qui s'applique à l'heure du fuseau de l'entreprise, sinon les images de la liste diffusée, et revérifie toutes les 20 secondes. Un player qui ignore ces champs garde la liste diffusée. Le fichier d'un média programmé est servi comme celui de la liste diffusée.
- **Priorité** : rang le plus bas gagne ; pas de mélange de listes.

## Options écartées
- Des programmations avec brouillon et version publiée (comme les listes) : deux copies de chaque programmation et une publication de plus. L'agenda publié sur l'écran suffit et suit le modèle « on publie les écrans ».
- Le serveur qui change la liste publiée de l'écran à l'heure dite : l'écran hors ligne ne changerait pas.
- Le fuseau de l'appareil : un appareil mal réglé passerait à la mauvaise heure ; le fuseau de l'entreprise est déjà celui de la publication programmée (ADR 0017).

## Conséquences
- La page Écrans et le chiffre « À publier » lisent aussi les programmations (une requête de plus).
- Une liste programmée compte comme diffusée (pastilles, suppression refusée).
- Jours fériés, veille et luminosité viendront s'ajouter à la même table ou à côté.
