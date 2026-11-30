# Listes de diffusion et publication

- **Statut** : inventaire fait (à valider)
- **Plan minimum** : Essential
- **Mode** : Simple et Expert
- **Maquettes** : à reprendre du POC : `liste-lecture-onglets.html`, `liste-diffusion-carte-apercu.html`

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
À rédiger une fois l'inventaire validé.

## Parcours
À rédiger une fois l'inventaire validé.

## Cas limites et erreurs
À rédiger une fois l'inventaire validé.

## Droits
Propriétaire, Administrateur, Éditeur : créent et modifient toutes les listes ; l'Éditeur publie seulement sur les écrans de ses zones. Lecteur : voit seulement.

## Dépendances
Dépend de : `medias`, `applications`, `ecrans`. Expose : la liste publiée d'un écran au contrat des players.

## Hors périmètre
- Publication programmée
- Dossiers de listes
- Catalogue de transitions

## Vérifications réelles
- Délai réel entre « Publier » et l'affichage sur un vrai boîtier
