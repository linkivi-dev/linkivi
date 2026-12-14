# ADR 0037 — Mettre à jour un design Canva et savoir s'il a changé

- **Statut** : proposée (2026-12-13)
- **Date** : 2026-12-13
- **Décidé par** : Ludovic Prieur (maquette `applications-canva.html` validée le 2026-12-12 : mise à jour à la demande seulement, « Modifié dans Canva » sur la ligne, pages gardées avec le contenu) ; schéma proposé par Claude

## Contexte
La 3e PR de Canva (`applications.md`, règles 90 à 95) ouvre la fenêtre d'un contenu Canva : pages choisies, « Mettre à jour depuis Canva », « Changer de design… », « Modifié dans Canva » et « Supprimé dans Canva » sur la ligne. Il faut refaire les pages sans couper les écrans, retrouver les pages qui ne servent plus et savoir, à l'ouverture d'une liste, si un design a changé ou disparu, sans interroger Canva à chaque affichage.

## Décision
- **Date du design** : Canva donne `updated_at` pour chaque design. L'export garde cette date (`canva.exports.design_updated_at`) et le contenu aussi (`DesignUpdatedAt` dans ses réglages) une fois ses pages arrivées.
- **Ce que Canva dit d'un design** : table `canva.design_checks` (entreprise, design, date de modification, supprimé ou non, lu le). `ICanvaDesigns.CheckAsync` lit les designs d'une liste ; un design lu il y a plus de 10 min est redemandé à Canva, 20 au plus à la fois. Quand Canva ne répond pas, la dernière lecture sert et la tentative est notée : Canva n'est redemandé que 10 min plus tard. La ligne dit « Modifié dans Canva » quand la date lue est plus récente que celle de l'export, « Supprimé dans Canva » quand Canva ne connaît plus le design.
- **Mise à jour** : « Mettre à jour depuis Canva » enregistre d'abord les réglages de la fenêtre, puis lance un nouvel export dont l'identifiant va dans `UpdateId` ; les pages d'avant restent dans le contenu jusqu'à la fin de l'export. À la fin, les nouvelles pages les remplacent et la liste passe « À publier » ; un export qui échoue ne change rien et la fenêtre le dit. « Changer de design… » fait de même avec un autre design : le contenu prend tout de suite le nouveau design (titre, format) et revient à « Toutes les pages » en gardant le nom, la durée, la transition, la période, le cadrage et le son ; ses pages d'avant passent jusqu'à la fin de l'export.
- **Pages choisies** : le contenu garde les numéros des pages choisies (ordre de Canva). Une page choisie qui n'existe plus après une mise à jour quitte le choix ; s'il n'en reste aucune, le contenu revient à « Toutes les pages ».
- **Pages qui ne servent plus** : nouveau contrat `IAttachedMedia.ForgetUnusedAsync` (module Médias). À la fin de chaque export Canva, à « Retirer de la liste » et à « Changer de design… », les médias rattachés qu'aucun module n'utilise plus (brouillons et versions publiées des listes, via `IMediaUsage`, plus les exports Canva en cours) sont supprimés, sauf ceux importés depuis moins de 30 min (un export note ses pages une fois toutes importées). Les pages encore publiées restent donc sur les écrans jusqu'au « Publier » suivant.

## Mise à jour automatique (2026-12-14)
Décidé par Ludovic Prieur (maquette `applications-canva-suivre.html` validée le 2026-12-14 avec ses 10 recommandations) : `applications.md`, règle 101.
- **Réglage** : table `canva.preferences` (entreprise, `auto_update`) ; pas de ligne = activée, donc activée à l’installation et pour les entreprises qui avaient déjà Canva ; « Installer » la remet à oui. `ICanvaAccount.AutoUpdateAsync` / `SetAutoUpdateAsync` (propriétaire et administrateurs).
- **Tâche de fond** : `CanvaAutoUpdater` (module Canva) tourne toutes les minutes (`Canva:FollowMinutes`, 0 l’arrête : les tests la lancent eux-mêmes). Pour chaque compte lisible dont l’entreprise n’a pas coupé la mise à jour, elle entre comme la personne qui a connecté le compte (ADR 0017), vérifie l’offre et l’application, puis appelle `ICanvaFollower` (nouveau contrat), que le module des listes implémente (`CanvaFollow`).
- **Ce qui est refait** : `CanvaFollow` lit les contenus Canva, demande `CheckAsync` (10 min de fraîcheur, 20 designs au plus par tour), groupe les contenus dont le design a changé par design et par « Image fixe » / « Animé », lance un export par groupe et met son identifiant dans `UpdateId` et `AutoExportId` ; `CanvaJoin` fait le reste comme pour « Mettre à jour depuis Canva » (liste « À publier »). Quand les pages montrées viennent de `AutoExportId`, la ligne et la fenêtre disent « Mis à jour automatiquement le … ».

## Options écartées
- Demander à Canva à chaque ouverture d'une liste : une liste de 20 designs ferait 20 appels à chaque clic ; la limite de Canva serait vite atteinte.
- Vérifier les designs chaque nuit en arrière-plan : trop lent pour l’affichage ; la mise à jour automatique regarde toutes les minutes.
- Republier les écrans seuls après une mise à jour automatique : refusé par l’utilisateur (2026-12-14) ; la liste passe « À publier ».
- Un réglage par contenu (« Suivre Canva ») : refusé par l’utilisateur, un seul interrupteur pour toute l’entreprise.
- Supprimer les anciennes pages dès la fin de la mise à jour : les écrans montrent encore la version publiée, qui les utilise.

## Conséquences
- Une migration : `AddCanvaDesignChecks` (module Canva) ; aucune donnée existante ne change.
- « Modifié dans Canva » peut arriver jusqu'à 10 min après la modification.
- Les pages remplacées puis dépubliées restent sur le disque jusqu'au prochain export, retrait ou changement de design de l'entreprise.
- `canva.design_checks` garde une ligne par design lu, même quand il ne sert plus : quelques lignes par design, à purger si la table grossit.
