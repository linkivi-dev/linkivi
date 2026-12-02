# Spécifications

Une spec par domaine, au format de `_modele.md`. Elle décrit **ce que le produit fait**, pas comment c'est codé. Elle est la source de vérité : le code et les tests la suivent.

Les specs sont tirées du POC (`DEV-POC.md`, docs, maquettes, mémoire), mais réécrites : une règle par ligne, sans historique ni numéros de §. Pour chaque fonction du POC, on décide : **garder**, **simplifier** ou **abandonner**.

## Domaines

| Domaine | Fichier | Statut |
|---|---|---|
| Comptes, connexion, inscription, essai | `comptes.md` | validée |
| Organisations, membres, rôles, zones | `organisations.md` | validée |
| Écrans, appairage, murs, état en ligne | `ecrans.md` | validée (tranche verticale) |
| Players (web, Android, Windows, Raspberry Pi) | `players.md` | validée (tranche verticale) |
| Médias, médiathèque, dossiers, partage | `medias.md` | validée (tranche verticale) |
| Listes de lecture et publication | `listes.md` | validée (tranche verticale) |
| Interface commune : écran d'attente, recherche et filtres | `interface.md` | validée le 2026-12-02 |
| Accueil du back-office | `accueil.md` | validée le 2026-12-02 |
| Programmations, calendriers, veille | `programmations.md` | inventaire fait |
| Compositions et éditeur | `compositions.md` | inventaire fait |
| Applications, widgets, bandeaux, Store | `applications.md` | inventaire fait |
| Comptes connectés, drives, sources de données | `connexions.md` | inventaire fait |
| Bornes interactives | `bornes.md` | inventaire fait |
| Alerte d'urgence | `urgence.md` | inventaire fait |
| Approbation des publications | `approbation.md` | inventaire fait |
| Notifications et alertes | `notifications.md` | inventaire fait |
| Statistiques et historique | `statistiques.md` | inventaire fait |
| API publique et webhooks | `api.md` | inventaire fait |
| Plans, facturation, paiement | `facturation.md` | inventaire fait |
| Console d'administration et revendeurs | `administration.md` | inventaire fait |
| Publicité rémunérée | `publicite.md` | inventaire fait |
| Assistant IA | `ia.md` | inventaire fait |
| App mobile | `mobile.md` | inventaire fait |
| Home Assistant | `home-assistant.md` | inventaire fait |
| Réservation de salle | `reservation-salle.md` | inventaire fait |
| Site vitrine | `site-vitrine.md` | inventaire fait |

Statuts : à inventorier → inventaire fait → rédigée → **validée** (par l'utilisateur) → construite.

## Périmètre proposé pour la V1

Tiré des inventaires ci-dessus (décisions « garder » et « simplifier » hors mentions « hors V1 »). À valider avec les specs.

1. Appairer un écran (code à 6 chiffres) et le voir En ligne, Mise à jour ou Hors ligne.
2. Médiathèque : images et vidéos (H.264), à plat (sans dossiers ni partage).
3. Listes de lecture : contenus ordonnés, durées, période de diffusion, brouillon et publication.
4. Applications de base : image, vidéo, diaporamas, horloge, date, météo, texte, YouTube, page web, RSS, QR code, compte à rebours, citation.
5. Mise en page : pleine page, un bandeau, un coin.
6. Programmations : calendrier par écran, extinction comprise, appliqué hors ligne (pas de veille ni de luminosité).
7. Organisation : rôles Propriétaire, Administrateur, Éditeur, Lecteur ; zones ; périmètre par zone.
8. Player web et coquille Android TV, hors ligne, rechargement nocturne.
9. Organisations isolées les unes des autres, tests d'isolation ; pas de marque blanche.
10. Comptes : inscription, essai, mot de passe oublié ; plans Essential et Pro, abonnement par Stripe.
11. Console : super-administrateur, organisations, suspension, supervision, alerte hors ligne par e-mail.
12. Historique de diffusion collecté (pour les statistiques et la publicité à venir).

Premiers candidats après la V1 : marque blanche, dossiers et partage, agenda ICS, écran découpé, alerte d'urgence, Canva, Microsoft et Google, PDF, compositions minimales, commandes à distance, espace revendeur.
