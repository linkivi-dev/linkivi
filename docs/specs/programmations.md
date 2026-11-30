# Programmations, calendriers, veille

- **Statut** : inventaire fait (à valider)
- **Plan minimum** : Essential
- **Mode** : Expert seulement
- **Maquettes** : à reprendre du POC : `programmations-calendriers.html`

## But
Dire quelle liste passe à quelle heure, et quand l'écran s'éteint, sans y penser chaque jour, même si l'écran perd le réseau.

## Inventaire du POC
| Fonction du POC | Décision | Remarque |
|---|---|---|
| Calendrier : nom, liste par défaut obligatoire | garder |  |
| Événement « Diffuser une liste » : dates et heures ou toujours, récurrence par jours | garder |  |
| Événement « Éteindre l'écran » | garder |  |
| Priorité : extinction > période datée > récurrence > plus récente > liste par défaut | garder | Règle unique, entièrement testable. |
| Un calendrier par écran, partageable entre écrans | garder |  |
| Créneaux envoyés à l'avance au player, appliqués hors ligne | garder | Exigence de la spec d'origine. |
| Vue semaine, clic dans la grille pour créer | garder |  |
| Planning par aire, zone ou écran (ancien modèle) | abandonner | Définitif : remplacé par les calendriers. |
| Mise en veille et luminosité par heure, réglages séparés | simplifier | Seule l'extinction passe par le calendrier ; la luminosité revient plus tard. |
| Réveil malgré un calendrier, reprise de la veille, réinitialisation à distance | abandonner | Hors V1 ; dépend du matériel. |
| Pastille « calendrier actif » sur la carte écran | garder |  |
| Supprimer une liste retire ses diffusions ; avertir si c'était la liste par défaut | garder |  |

## Questions ouvertes
1. Programmations en Essential ou dès Free ?

## Règles
À rédiger une fois l'inventaire validé.

## Parcours
À rédiger une fois l'inventaire validé.

## Cas limites et erreurs
À rédiger une fois l'inventaire validé.

## Droits
Administrateur : tous les calendriers. Utilisateur : calendriers des écrans de son périmètre.

## Dépendances
Dépend de : `listes`, `ecrans`. Expose : créneaux compilés au contrat des players.

## Hors périmètre
- Luminosité selon l'heure
- Réveil forcé

## Vérifications réelles
- Extinction réelle de l'affichage sur un vrai boîtier (varie selon le matériel)
- Planning appliqué après une coupure de courant sans réseau (heure de l'appareil)
