---
name: linkivi-inventaire-domaine
description: Tirer la spec d'un domaine de Linkivi à partir du POC Linkii — relever toutes ses fonctions (DEV-POC.md, docs, maquettes, code, mémoire), proposer pour chacune garder / simplifier / abandonner, et rédiger docs/specs/<domaine>.md au format du modèle. À utiliser quand l'utilisateur demande l'inventaire, la spec ou « ce que faisait le POC » pour un domaine (écrans, médias, listes…), ou avant de construire une brique dont la spec n'existe pas.
---

# Inventaire d'un domaine du POC

Le POC est dans `C:\DEV\En-cours\Linkii`. On le **lit**, on n'y écrit jamais.

## 1. Relever
Chercher le domaine partout, avec Grep et en lisant les passages trouvés :
- `DEV-POC.md` (journal de ~5 800 lignes en §NNN) : chercher les mots du domaine et du glossaire (`docs/glossaire.md`). Les § les plus récents l'emportent sur les anciens.
- `docs/*.md` du POC : guides par fonction.
- `maquettes/*.html` du POC : écrans validés.
- `Linkii.Poc/*.cs`, `Linkii.Poc/Components/**/*.razor` : les règles réellement codées (validations, limites, droits, plans).
- Mémoire de Claude du POC (`C:\Users\lprieur\.claude\projects\C--DEV-En-cours-Linkii\memory\*.md`) : décisions de l'utilisateur et ce qui n'a **jamais été vérifié**.

Pour un gros domaine, confier la recherche à des sous-agents `Explore` (un par source) et ne garder que leurs conclusions.

## 2. Classer
Pour chaque fonction trouvée, une ligne dans le tableau « Inventaire du POC » :
- **garder** : utile, compris, à reconstruire tel quel ;
- **simplifier** : utile mais trop compliqué, dire comment ;
- **abandonner** : jamais utilisé, remplacé, ou hors cible de la V1 ;
- Indiquer « jamais vérifié dans le POC » quand la mémoire le dit.

Ne pas trancher seul ce qui est un choix produit : proposer, avec la raison en une ligne.

## 3. Rédiger
Créer `docs/specs/<domaine>.md` à partir de `docs/specs/_modele.md` :
- règles numérotées, une par ligne, testables, **sans numéro de §** ni historique ;
- parcours utilisateur (ils deviendront les tests E2E) ;
- droits, plan minimum, mode Simple / Expert ;
- ce qui demande un vrai compte ou un vrai appareil.

Mettre le statut du domaine à « inventaire fait » dans `docs/specs/README.md`.

## 4. Faire valider
Résumer à l'utilisateur : nombre de fonctions, ce qui est proposé à l'abandon ou à la simplification, les questions ouvertes (liste numérotée). Le statut passe à « validée » **seulement** après son accord explicite.
