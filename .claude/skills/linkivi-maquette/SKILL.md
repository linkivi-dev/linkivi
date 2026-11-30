---
name: linkivi-maquette
description: Faire valider un visuel avant de coder — maquette HTML autonome dans maquettes/, aux couleurs de la charte Corporate, montrée à l'utilisateur, décisions ouvertes listées, code seulement après « oui ». À utiliser pour toute nouvelle page, fenêtre, refonte d'écran ou nouvelle application du back-office ou de l'app mobile, même si l'utilisateur ne dit pas « maquette ».
---

# Maquette avant code

Règle de l'utilisateur : un nouvel écran ou une refonte se valide en visuel **avant** le code. Exceptions : petite retouche explicite, ou « sans maquette ».

## 1. Préparer
- Lire la spec du domaine (`docs/specs/<domaine>.md`) : la maquette montre ses parcours, rien de plus.
- Regarder les maquettes voisines (`ls -t maquettes | head`) et les composants du design system déjà codés : on réutilise, on n'invente pas un style par écran.
- S'il existe une maquette du POC sur le sujet (`C:\DEV\En-cours\Linkii\maquettes`), partir d'elle.

## 2. Faire
Confier le dessin à l'agent **`linkivi-design`** avec un brief précis (spec, existant, contraintes, fichier à créer).

Le fichier `maquettes/<domaine>-<sujet>.html` :
- autonome (CSS dans la page), charte `docs/charte.md`, **noms de classes et de composants qui seront codés** ;
- commentaire en tête : statut « proposée » ;
- données d'exemple génériques (« Horizon SA », « Accueil »), jamais sectorielles ;
- états côte à côte : vide, rempli, erreur, chargement ; Simple / Expert si différent ; paysage / portrait pour un rendu d'écran ; clair / sombre pour le mobile ; largeur téléphone ;
- en bas, **« Décisions à prendre »** numérotées.

## 3. Montrer
- Ouvrir dans le navigateur intégré (`preview_start { url: "file:///C:/DEV/En-cours/linkivi/maquettes/<fichier>.html" }`), capture, vérifier le rendu.
- Donner le lien du fichier et résumer choix et décisions ouvertes. **Ne pas coder.**

## 4. Après validation
- Statut « validée le AAAA-MM-JJ » et décisions notées dans le commentaire en tête.
- Reporter les décisions qui changent une règle dans la spec.
- Coder en respectant la maquette ; tout écart est signalé.
