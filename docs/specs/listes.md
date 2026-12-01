# Listes de lecture et publication

- **Statut** : validée le 2026-11-30 (tranche verticale)
- **Plan minimum** : Essential
- **Mode** : Simple et Expert
- **Maquettes** : `maquettes/listes-lecture.html` (validée le 2026-11-30)

## But
Composer ce qui passe sur les écrans, le vérifier, puis le publier explicitement : rien ne s'affiche tant qu'on n'a pas publié.

## Inventaire du POC
| Fonction du POC | Décision | Remarque |
|---|---|---|
| Brouillon et version publiée ; le player ne lit jamais le brouillon | garder |  |
| Contenus ordonnés, glisser-déplacer, durée en minutes et secondes, durée de la boucle | garder |  |
| Bouton « Publier » explicite, orange avec le nombre d'écrans quand il y a quelque chose à publier | garder |  |
| Publication par écran, par zone, par aire, programmée, depuis plusieurs pages | simplifier | Un seul modèle : publier une liste la publie sur tous ses écrans ; une seule fenêtre de publication. |
| Publication programmée | abandonner | Hors V1 ; les programmations couvrent le besoin. |
| Période de diffusion d'un contenu (du… au…) | garder |  |
| Transitions entre contenus (catalogue) | simplifier | Un fondu ; pas de catalogue en V1. |
| Page d'une liste en trois onglets : fil, aperçu, publication | garder |  |
| Aperçu (simulateur) avec le même rendu que le player | garder | Réutilise le player web ; sert aussi aux tests E2E. |
| Dossiers de listes | abandonner | Hors V1 (décision du 2026-11-30). |
| « Ajouter au fil » : seulement les applications installées, import d'un média depuis le fil | garder |  |
| Copie d'un contenu d'application, durée par défaut | garder |  |
| Liste au format portrait (carrousel portrait, aperçu au format) | garder |  |
| Relecture par l'IA avant publication | abandonner | Hors V1, voir `ia.md`. |
| Pastilles « à publier » dans le menu, rebond de ce qui est nouveau | simplifier | Un seul indicateur « N écrans à publier ». |
| Approbation avant publication | abandonner | Hors V1, voir `approbation.md`. |

## Règles
Deuxième PR de la tranche verticale (découpage dans `players.md`) : règles 1 à 12, avec l'application Image comme seule application. Les règles 13 à 15 viennent après la tranche.

### Liste et contenus
1. Une liste a un nom (obligatoire, 60 caractères au plus) et une suite ordonnée de contenus. Un contenu est une application insérée dans la liste avec ses réglages ; ce sont les applications qui contiennent les médias (décision du 2026-11-30). Un contenu appartient à sa liste : le modifier ne change pas les autres listes. Dans la tranche, la seule application est **Image** : une image de la médiathèque.
2. Chaque contenu a une durée, de 1 seconde à 60 minutes, saisie dans un seul champ : « 1:30 » (minutes et secondes) ou « 90 » (secondes) ; les boutons − et + changent la durée de 5 secondes. Un contenu ajouté prend la durée par défaut de l'organisation.
3. « Ajouter » propose les applications ; dans la tranche, Image ouvre la médiathèque dans une fenêtre et chaque image cochée devient un contenu Image ajouté à la fin de la liste, dans l'ordre de la médiathèque. Une même image peut être ajoutée plusieurs fois.
4. On monte, descend et retire un contenu. La page montre la durée totale de la boucle.
5. La page Listes montre chaque liste avec sa mosaïque (quatre premières images), son nombre de contenus, la durée de sa boucle et le nombre d'écrans qui la diffusent.

### Brouillon et publication
6. Toute modification d'une liste (nom compris) touche son brouillon. Les écrans ne lisent jamais le brouillon : ils diffusent la dernière version publiée.
7. « Publier » fige le brouillon en une nouvelle version publiée et l'envoie à tous les écrans qui diffusent la liste. Il n'y a pas d'autre façon de publier.
8. Tant que le brouillon diffère de la version publiée, la liste affiche « Modifications à publier » et le bouton Publier est mis en avant, avec le nombre d'écrans concernés.
9. Une liste vide ne peut pas être publiée : « Ajoutez au moins un contenu. » Une liste jamais publiée ne peut pas être choisie pour un écran.
10. Deux personnes qui modifient la même liste en même temps : la seconde modification est refusée avec « Cette liste a changé, rechargez la page. »

### Écrans de la page (maquette validée)
- Le menu s'appelle « Listes » ; les textes disent « liste de lecture ».
- Dans la tranche, « Ajouter des images » ouvre directement la médiathèque : il n'y a qu'une application. La fenêtre de choix de l'application arrive avec Vidéo.
- La durée se change dans la fenêtre du contenu (réglages à gauche, aperçu à droite) ; l'ordre, avec les boutons monter et descendre de chaque ligne. Sous chaque durée, le moment où le contenu passe dans la boucle (« dès 0:20 »).
- « Publier » publie tout de suite, sans fenêtre de confirmation, et l'annonce : « Publiée sur 2 écrans. » Quand il n'y a rien à publier, le bouton est indisponible avec « Rien à publier. »
- Renommer et Supprimer sont dans le menu « Plus », à côté de Publier.
- Une liste jamais publiée porte « Jamais publiée » au lieu de « Modifications à publier ».

### Supprimer
11. Supprimer une liste demande une confirmation. Une liste diffusée par au moins un écran ne peut pas être supprimée : la fenêtre nomme les écrans.
12. Un Éditeur ne publie une liste que si tous les écrans qui la diffusent sont dans son périmètre ; sinon le bouton Publier dit pourquoi il est indisponible.

### Après la tranche
13. Les autres applications (Vidéo, diaporamas, page web, YouTube, RSS…), avec leur fenêtre standard ; voir `applications.md`.
14. Période de diffusion d'un contenu (du… au…) et glisser-déposer pour l'ordre.
15. Onglet Aperçu, qui réutilise le player web.

## Parcours
### P1 — Créer et publier une liste
Éditeur : Listes → Nouvelle liste « Bienvenue » → Ajouter → cocher « Façade » et « Hall » → durée de « Hall » à 0:20 → Publier → la liste n'affiche plus « Modifications à publier ».

### P2 — Modifier une liste publiée
Éditeur : « Bienvenue » → monter « Hall » en premier → « Modifications à publier » apparaît, les écrans diffusent encore l'ancien ordre → Publier → les écrans reçoivent le nouvel ordre.

### P3 — Supprimer une liste
Éditeur : supprimer une liste qu'aucun écran ne diffuse → elle disparaît. Supprimer « Bienvenue », diffusée par « Accueil 1 » → la fenêtre nomme « Accueil 1 » et ne propose pas de supprimer.

## Cas limites et erreurs
- Média supprimé : impossible tant qu'une liste l'utilise (règle 9 de `medias.md`), donc une liste publiée n'a jamais d'image manquante.
- Durée hors limites ou vide : refusée sous le champ, rien n'est enregistré.
- Liste avec un seul contenu : diffusée en continu, sans fondu.

## Écarts avec la maquette (tranche verticale)
- Les écrans arrivent avec la brique suivante : en attendant, aucune liste n'est diffusée, « Publier » annonce « Publiée. Aucun écran ne diffuse encore cette liste. » Les règles 11 et 12 et le parcours P3 avec un écran sont testés avec de faux écrans.
- La ligne « Les écrans diffusent encore la version publiée le… » sous Publier n'est pas affichée ; elle viendra avec les écrans.
- Avec deux ou trois images, la mosaïque d'une carte les répartit sur toute la surface au lieu de laisser des cases vides.

## Droits
Propriétaire, Administrateur, Éditeur : créent et modifient toutes les listes ; l'Éditeur publie seulement une liste dont tous les écrans sont dans son périmètre (règle 12). Lecteur : voit seulement.

## Dépendances
Dépend de : `medias`, `applications`, `ecrans`. Expose : la liste publiée d'un écran au contrat des players.

## Hors périmètre
- Publication programmée
- Dossiers de listes
- Catalogue de transitions

## Vérifications réelles
- Délai réel entre « Publier » et l'affichage sur un vrai boîtier
