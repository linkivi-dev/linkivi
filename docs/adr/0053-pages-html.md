# ADR 0053 — Pages HTML : isoler le code du client

- **Statut** : proposée (2026-12-25) ; la maquette et ses décisions sont validées, les choix techniques ci-dessous découlent du code
- **Date** : 2026-12-25
- **Décidé par** : Ludovic Prieur (fonction, offre, droits), Claude (technique)

## Contexte
L'application Page HTML (`applications.md`, règles 139 à 150) fait tourner du code écrit par le client, ou par quelqu'un qu'il ne connaît pas, dans le back-office et sur les écrans. Ce code ne doit atteindre ni la session de la personne, ni le jeton de l'écran, ni les commandes de l'app Android, et une page qui se bloque ne doit pas éteindre l'écran. La page doit passer sans Internet.

## Décision
- **Une page = un paquet qui ne change jamais** : à chaque enregistrement, un fichier JSON (code, fichiers, image fixe) est écrit dans le stockage des médias. Un écran garde ainsi la page publiée tant qu'on ne republie pas ; un paquet remplacé est effacé quand plus aucune liste publiée ne le montre.
- **Le serveur ne sert jamais la page comme une page** : il donne du JSON (`nosniff`) ou un `.zip` à enregistrer. Le type d'un fichier vient de son nom, dans une liste fermée, jamais du navigateur.
- **Cadre isolé** : `<iframe sandbox="allow-scripts" srcdoc>` sans `allow-same-origin`, dans l'éditeur, l'aperçu et le player. La page a une origine vide : ni cookies, ni stockage, ni accès à Linkivi.
- **Un seul assembleur** (`src/Linkivi.Player/src/page/document.ts`) pour le back-office et le player : les fichiers nommés dans le code y deviennent des adresses `data:`. Un seul fichier à garder hors ligne, et le même rendu partout.
- **Signe de vie** : un petit script, ajouté en tête, parle toutes les 500 ms. Cinq secondes de silence, comptées par le parent avec sa propre horloge, et la page est retirée. Un player lui-même en retard n'accuse pas la page.
- **Android** : la WebView n'a qu'un moteur pour tout l'affichage, donc une boucle sans fin le fige. L'app interroge l'affichage toutes les 3 secondes et le redémarre après 7 questions sans réponse, soit 20 secondes environ (Android 10 et plus) ; compter les questions et non le temps évite d'accuser une page après une veille de l'appareil ; le player sait alors quelle page tournait.
- **Miniatures sans code** : à l'enregistrement, l'éditeur garde ce que la page montrait. Les vignettes dessinent cette image fixe dans un cadre où aucun script ne tourne : vingt cartes ne font pas tourner vingt pages.
- **Modèles** : un fichier par modèle dans `wwwroot/page-models`, lu seulement quand on le choisit ou qu'on le pointe. Chaque texte y est dans les deux langues, `{{français|anglais}}`, et non dans les fichiers de ressources (exception à l'ADR 0003) : ce sont les textes d'une page d'exemple, lus avec leur code. Leurs images sont faites à l'avance par `scripts/images-modeles.mjs` : la fenêtre s'ouvre sans faire tourner 33 pages.

## Options écartées
- Servir les pages depuis un autre domaine : la protection la plus forte et de vraies adresses pour les fichiers, mais un domaine et un certificat de plus à gérer, et plus rien hors ligne sans un second cache. À reprendre si les adresses fabriquées en route manquent aux clients.
- Nettoyer le code (retirer les scripts) : enlèverait l'intérêt de l'application, et un nettoyeur se contourne.
- Un éditeur tout fait (Monaco, CodeMirror) : 1 à 5 Mo pour colorer trois onglets.
- Capturer la page en image sur le serveur : un navigateur de plus sur le VPS, à qui l'on ferait exécuter le code des clients.

## Conséquences
- Un fichier appelé par un nom fabriqué en route n'est pas trouvé ; `localStorage` et les cookies ne marchent pas dans une page.
- Une page peut appeler Internet, donc envoyer ce qu'elle contient : elle ne reçoit rien de Linkivi qu'elle n'ait déjà.
- L'app Android offre ses commandes à tous les cadres : le script de tête les cache à la page, mais pas à un cadre que la page ouvrirait elle-même. Un code malveillant importé par le client pourrait donc redémarrer ou déconnecter **son** écran, ou en prendre l'image ; il n'obtient pas le jeton de l'écran. Accepté pour cette livraison ; à fermer du côté d'Android (messages limités à l'adresse de Linkivi) avant d'y ajouter une commande plus sensible.
- Android 9 et moins ne sait pas redémarrer un affichage figé : le client doit y corriger la page et relancer l'appareil.
- Le contrat `player-v1` s'étend sans rien casser. L'affichage vient du serveur et se met à jour seul ; seule la surveillance d'Android demande la nouvelle version de l'app.
