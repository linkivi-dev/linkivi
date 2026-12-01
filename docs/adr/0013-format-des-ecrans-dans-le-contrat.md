# ADR 0013 — Format des écrans : deux champs dans le contrat v1, rotation faite par le player

- **Statut** : proposée
- **Date** : 2026-12-01
- **Décidé par** : à valider par l'utilisateur (les choix de la maquette `ecrans-cartes-format.html` ont été validés le 2026-12-01)

## Contexte
Un écran peut être posé en portrait (règles 15 et 16 de `ecrans.md`). La plupart des télévisions et des boîtiers continuent alors d'envoyer une image paysage (1920 × 1080) : quelqu'un doit tourner l'image. Le player doit l'apprendre par le contrat (ADR 0010), sans casser les players déjà installés.

## Décision
- **Contrat** : `PlayerState` gagne deux champs, toujours envoyés :
  - `orientation` : `landscape` ou `portrait` ;
  - `rotation` : le nombre de degrés, dans le sens des aiguilles d'une montre, dont le player tourne sa scène quand l'appareil envoie une image paysage (0 pour un écran paysage, 90 pour « Tourner à droite », 270 pour « Tourner à gauche »).
  Un ancien player les ignore et reste en paysage. Le contrat reste en v1.
- **Révision** : la révision d'un écran (`ScreenRevision`) inclut la rotation quand elle n'est pas nulle. Changer le format prévient donc l'appareil en direct, comme un changement de liste, et l'écran passe par « Mise à jour ». Un écran paysage garde exactement sa révision d'avant : la mise en service ne fait pas repasser tous les écrans par « Mise à jour ».
- **Rotation** : faite par le player, en CSS. La scène (contenus, écran neutre, pastille, note) prend la largeur de la hauteur de la fenêtre et inversement, puis tourne d'un quart de tour. La règle ne s'applique que si la fenêtre est plus large que haute (`@media (orientation: landscape)`) : un appareil déjà réglé en portrait n'est pas tourné une deuxième fois.
- **Base** : deux colonnes texte `orientation` et `rotation` sur `screens.screens` (valeurs `Landscape` / `Portrait`, `Clockwise` / `CounterClockwise`), `Landscape` et `Clockwise` pour les écrans existants.
- **Aperçus** : `PlaylistScreen` (contrat entre modules Écrans et Listes) gagne `IsPortrait`, pour que la fenêtre d'un contenu montre l'aperçu au format des écrans de la liste.

## Options écartées
- Laisser l'appareil tourner l'image (réglage Android ou Windows) — impossible dans un simple navigateur, et différent sur chaque boîtier ; le player le gère partout pareil.
- Un réglage « l'appareil tourne déjà l'image » — prévu pour un mode Expert que Linkivi n'a pas ; la règle CSS sur la forme de la fenêtre rend ce réglage inutile.
- Un seul champ `rotation` — `orientation` dit clairement l'intention aux futures coquilles (Android peut verrouiller l'orientation de son activité) sans qu'elles déduisent le portrait d'un angle.
- Un contrat v2 — casserait les players installés pour deux champs que l'ancien player peut ignorer.

## Conséquences
- Les tailles du player exprimées en `vh` se rapportent au petit côté de l'écran, en portrait comme en paysage : la pastille et la note gardent une taille lisible.
- Paysage à l'envers (180°) s'ajouterait sans changer le contrat : `rotation` vaudrait 180.
- Le flou derrière les images (règle 17 de `players.md`) est un filtre CSS : sa fluidité sur un Raspberry Pi est à vérifier sur un vrai appareil (`docs/verifications-reelles.md`).
