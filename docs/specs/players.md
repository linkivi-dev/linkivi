# Players (web, Android, Windows, Raspberry Pi)

- **Statut** : validée le 2026-11-30 (tranche verticale, player web)
- **Plan minimum** : Essential
- **Mode** : sans écran dans le back-office (sauf menu de l'écran)
- **Maquettes** : à reprendre du POC : `player-menu-ecran.html`

## But
Le logiciel qui tourne sur l'appareil : il affiche le code d'appairage, puis diffuse sans jamais montrer d'écran noir, même sans réseau.

## Inventaire du POC
| Fonction du POC | Décision | Remarque |
|---|---|---|
| Player web unique servi par le serveur ; les autres players sont des coquilles autour | garder | Un seul code de rendu. |
| JavaScript « ancien » écrit à la main pour les vieilles WebView | simplifier | TypeScript, types générés depuis le contrat OpenAPI, compilé vers ES2017 (ADR 0001). |
| Contrat : demande de code, sondage de l'appairage, liste publiée, version, accusé de réception | garder | Décrit en OpenAPI versionné. |
| Notification temps réel « version N » + sondage de secours (60 s) + reconnexion progressive | garder |  |
| Bascule entre deux contenus sans écran noir (double tampon) | garder |  |
| Cache des médias et de la dernière liste, démarrage sans réseau (service worker) | garder | Le redémarrage hors ligne n'a jamais été vérifié dans le POC : test E2E obligatoire. |
| Indicateur hors ligne (bordure rouge + pastille) | simplifier | Discret par défaut, réglable. |
| Rechargement nocturne à heure réglable | garder |  |
| Rechargement quand le code du player change | garder |  |
| Rotation et mise à l'échelle selon le format | garder |  |
| Heure aberrante détectée, quota de cache et purge, compatibilité avec un ancien player | garder | Précautions de la spec jamais faites dans le POC. |
| Écran de démarrage avec logo, « Pas de connexion Internet » avant l'appairage | garder |  |
| Menu de l'écran à 3 niveaux protégé par code (réseau, lecture, diagnostic, appareil) | simplifier | V1 : carte d'état (nom, connexion, version) et « Ré-appairer » protégé par code. |
| Coquille Android (WebView plein écran, démarrage auto, immersif, relance après plantage) | garder | Deuxième player après le web ; **Android TV** est le matériel visé en premier (décision du 2026-11-30). |
| Android : capture, veille réelle, batterie, caméra locale | abandonner | Hors V1. |
| Player Windows (instances multiples, installeur, verrouillage borne) | simplifier | Après Android TV et Raspberry Pi (décision du 2026-11-30) : une coquille autour du player web. |
| Player Raspberry Pi (Chromium kiosque, Wi-Fi, rotation, outil de déploiement) | simplifier | Après Android TV (décision du 2026-11-30) : Chromium en kiosque sur le player web. |
| Historique de diffusion noté par le player, envoyé par lots | garder | Données collectées dès la V1, voir `statistiques.md`. |
| Type et version du player remontés | garder |  |

## Décisions
1. Ordre des players (décision du 2026-11-30) : **web** d'abord (tranche verticale), puis, après les applications de base, **Android TV**, **Raspberry Pi** et **Windows**. Tous réutilisent le même player web.
2. WebView minimale : **Android TV 9 avec une WebView Chromium à jour (version 80 ou plus)**. La cible de compilation ES2017 (ADR 0001) laisse de la marge ; un boîtier plus ancien n'est pas pris en charge en V1.

## Règles
Tranche verticale « Afficher une image sur un écran », en quatre PR, dans cet ordre (décision du 2026-11-30) :
1. **Médiathèque** : règles de `medias.md`.
2. **Listes de lecture** : règles de `listes.md`.
3. **Écrans et player web** : règles 1 à 13 de `ecrans.md`, 1 à 9 et 11 à 13 ici.
4. **Hors ligne** : règle 10 ici.

Ensuite : déploiement en staging, les applications de base (`applications.md`), puis la coquille Android TV.

### Un seul player, plusieurs coquilles
1. Il n'y a qu'un player : une page web servie par Linkivi à l'adresse `/player`. Les players Android TV, Raspberry Pi et Windows sont des coquilles qui ouvrent cette page en plein écran.
2. Le player fonctionne seul dans un navigateur, sans coquille. Une coquille peut lui donner son type et sa version ; elle n'ajoute jamais de règle d'affichage.
3. Le player et le serveur se parlent par un contrat versionné (OpenAPI). Un player d'une version précédente du contrat continue de fonctionner.
4. Le player est compilé pour les navigateurs de 2020 (ES2017) : il fonctionne dans une WebView Chromium 80.

### Code et jeton
5. Au premier lancement, le player affiche en grand le code d'appairage, l'adresse du back-office et une consigne courte : « Saisissez ce code dans Linkivi, Écrans, Connecter un écran. » Il demande son code en donnant son type (« browser » pour le player web) et la taille de son image en pixels, que le back-office montre avant la connexion et dont il tire le format (`ecrans.md`, règle 3 bis).
5 bis. À côté du code, un QR code sur fond blanc, « Ou scannez avec votre téléphone » : il ouvre `<adresse du serveur qui sert le player>/screens?connect=true&code=<code>`, c'est-à-dire « Connecter un écran » avec le code déjà saisi et vérifié (coche « Écran trouvé »), après la connexion si le téléphone n'est pas connecté. Aucune app à installer. Un code qui n'a pas 6 chiffres est ignoré. Le QR code disparaît quand le serveur ne répond pas (il ne mènerait nulle part). Sur un écran en portrait, le QR code passe sous le code. Même écran pour le player web et l'app Android TV (2026-12-09).
6. Une fois appairé, le player garde son jeton sur l'appareil. Si le serveur refuse le jeton (écran supprimé), il l'oublie et affiche un nouveau code.

### Diffusion
7. Le player diffuse les images et les vidéos de la liste dans l'ordre, chacune pendant sa durée, en boucle. Chaque contenu est montré selon ses réglages (`applications.md`, règles 4 à 8) : en entier ou en remplissant l'écran, sur son fond, avec ou sans zoom lent ; une vidéo est jouée de son début d'extrait à sa fin, à nouveau jusqu'à la fin de sa durée, avec son si elle en a et que l'appareil le permet (sinon sans). Un contenu hors de sa période ce jour-là, selon la date de l'appareil, est sauté ; si plus aucun ne l'est, l'écran neutre reste et le player regarde à nouveau chaque minute. Une vidéo est gardée dans le cache comme les images (règle 10, ADR 0012).
8. On ne voit jamais d'écran noir entre deux images : l'image suivante est chargée avant d'être montrée, et passe par un fondu.
9. Quand ce que l'écran doit diffuser change, le serveur prévient le player en direct ; le player vérifie aussi toutes les 60 secondes, au cas où l'avis se perdrait. Il confirme au serveur la version qu'il diffuse.
10. Sans réseau, le player continue avec la dernière version reçue et ses images en cache, y compris après un redémarrage de l'appareil. Dès qu'une version arrive, le player télécharge tous ses fichiers (la liste diffusée d'abord, puis les parties de scène et les listes programmées), sans attendre de les montrer : une coupure juste après « Publier » ne laisse pas d'images manquantes. Chaque fichier est écrit sur l'appareil au fur et à mesure qu'il arrive, sans jamais être entier en mémoire : une grosse vidéo ne sature pas la mémoire d'un petit appareil (un Raspberry Pi figé redémarrait juste après « Publier »). Après 60 secondes sans réponse du serveur, une petite pastille « Hors ligne » apparaît en bas à droite ; elle disparaît au retour du réseau.

### Signe de vie
11. Le player donne signe de vie toutes les 30 secondes, avec son type (web, Android TV…) et sa version.
11 bis. **Nouveau player sans toucher l'écran** (demande de l'utilisateur du 2026-12-11) : la page `/player` et chaque état disent quelle version compilée du player web le serveur sert (empreinte de `player.js`, hors révision). Un player web qui en tourne une autre recharge sa page **une fois** pour cette version, aussitôt l'état reçu, au « Publier » comme à la relecture d'une minute ; il montre ce qu'il gardait pendant le rechargement. Vaut pour le navigateur, l'app Android TV et le Raspberry Pi, qui ouvrent tous la page `/player`. Un player d'avant cette règle doit être rechargé une dernière fois à la main.
11 bis. Le pointeur de la souris est caché dès l'ouverture du player, même sans souris branchée (un Raspberry Pi l'affichait au milieu de l'écran) ; il réapparaît quand on bouge la souris et disparaît 3 secondes après le dernier mouvement. Sur Raspberry Pi, le pointeur dessiné par `cage` est en plus remplacé par un pointeur transparent fourni par le paquet : il reste invisible même quand la souris bouge.
12. Une image ou une vidéo qui ne se charge pas est sautée, puis **réessayée une minute plus tard** : un serveur qui redémarre (mise à jour) ou une coupure réseau ne la retire pas de la boucle pour de bon (2026-12-14 : après un déploiement, les contenus qui avaient échoué pendant le redémarrage restaient sautés jusqu'à la version suivante, l'écran restait sur un seul contenu ou sur l'écran neutre). Si aucune image ne se charge, le player affiche l'écran neutre (règle 11 de `ecrans.md`) et réessaie chaque minute. Un contenu qui ne s'affiche pas en 3 minutes (téléchargement compris) est sauté de même ; une vidéo qui n'est pas prête 5 secondes après son chargement est lancée sans son pour la réveiller, puis sautée au bout de 30 secondes (2026-12-14 : sur un Raspberry Pi, la 2e vidéo Canva « Animé » d'une liste ne se préparait jamais et la 1re repassait en boucle). Une vidéo qui n'est plus affichée est vidée pour rendre le décodeur vidéo de l'appareil, et si la vidéo suivante n'est pas prête au bout de 5 secondes, celle à l'écran est vidée aussi (un Raspberry Pi ne décode pas toujours deux vidéos à la fois) ; une vidéo prête qui ne démarre pas en 10 secondes est sautée (2026-12-14 : sur un Raspberry Pi, les vidéos Canva n'apparaissaient jamais après une image, ou l'écran restait figé sur l'une d'elles). Un contenu prêt après que la boucle est passée au suivant (fichier arrivé trop tard) n'est jamais affiché par-dessus celui-ci (2026-12-14 : « Test Flyer » revenait à l'écran une seconde après le passage au contenu suivant).
13. Le player n'affiche aucun texte en dur. Avant l'appairage (écran du code), il est en français ou en anglais selon la langue du navigateur. Une fois appairé, il suit la **langue des écrans de l'organisation** (`organisations.md`, règle 4 ter), quelle que soit la langue de l'appareil : dates et heures des widgets, jours de la météo, dates des flux et petites notes (« Hors ligne », « Chargement… »). Chaque état la donne, hors révision : un changement s'applique au plus tard à la relecture d'une minute, sans « Publier ». Le player la garde sur l'appareil pour repartir dans la bonne langue sans réseau, et revient à celle du navigateur quand l'écran est retiré. Vaut pour le navigateur, l'app Android TV et le Raspberry Pi. La page du player interdit la traduction automatique du navigateur : un Chromium dans une autre langue (Raspberry Pi) ne propose pas de traduire l'écran (barre « French / English » vue le 2026-12-11).
14. Une petite note en bas au centre dit ce que fait le player quand on attend : « Chargement… » avant le premier contenu, « Téléchargement… 42 % » quand un fichier met plus d'un instant à arriver (une vidéo surtout), et « Lecture de la copie gardée sur l'appareil » pendant 4 secondes quand il repart de ce qu'il a gardé (demande du 2026-12-01).

### Format de l'écran (demande du 2026-12-01, maquette `maquettes/ecrans-cartes-format.html`)
15. Le player reçoit le format de son écran avec ce qu'il diffuse : paysage ou portrait, et pour un portrait le quart de tour à donner à l'image (à droite ou à gauche, règle 16 de `ecrans.md`). Un player qui ne connaît pas ces informations affiche tout en paysage. Un changement de format arrive comme un changement de liste (règle 9).
16. Écran portrait sur un appareil qui envoie une image paysage (une télévision posée de côté) : le player compose sa scène en portrait et la tourne d'un quart de tour dans le sens choisi. Tout ce qu'il affiche suit : contenus, écran neutre, pastille « Hors ligne », note de chargement. Si l'appareil envoie déjà une image portrait (rotation réglée dans l'appareil), le player ne tourne rien. L'écran du code reste tel quel : avant l'appairage, Linkivi ne connaît pas le format.
16 bis. Écran retourné (`ecrans.md`, règle 16 bis) : le player retourne toute sa scène de gauche à droite, de haut en bas, ou les deux, dans le cadre de l'image, avant le quart de tour d'un écran portrait. Tout suit : contenus, widgets, écran neutre, pastille « Hors ligne », note de chargement. L'écran du code reste à l'endroit. L'état du contrat `player-v1` porte `mirrorX` et `mirrorY` (absents quand l'image n'est pas retournée) ; un player qui ne les connaît pas montre l'image telle quelle.
17. Par défaut, une image qui n'a pas le format de l'écran est montrée en entier, sur une copie floue d'elle-même qui remplit le reste, et une vidéo sur du noir. Le contenu peut choisir un autre fond ou remplir l'écran (`applications.md`, règle 5). Un player qui ne connaît pas ces réglages montre tout en entier, sans son, chaque jour.

19. Le player reçoit les widgets publiés de son écran et le fuseau de l'entreprise. Il pose les widgets en coin par-dessus ce qu'il diffuse et réduit la scène pour laisser la place d'un bandeau ; contenus, écran neutre et programmations suivent. L'heure vient de l'appareil, au fuseau de l'entreprise ; le texte défilant défile sans fin, à vitesse constante quelle que soit sa longueur ; dans un bandeau, l'heure ou le message suit l'alignement reçu (à gauche sans alignement). Sans réseau, il garde les widgets de la dernière version reçue (règle 10). En veille, il n'affiche rien. Un player qui ne connaît pas les widgets les ignore (`applications.md`, règles 20 à 27 ; `ecrans.md`, règles 50 et 51). Le widget Météo demande ses prévisions toutes les 30 minutes sans « Publier », les garde pour le hors ligne, prend l'heure en cours et se masque sans prévision pour elle (`applications.md`, règles 66 à 69 ; ADR 0030).

### Coquille Android TV (maquette `maquettes/players-android-tv.html`, validée le 2026-12-05 ; ADR 0023)
20. L'app Android TV « Linkivi » (`com.linkivi.player`, Android 9 ou plus, WebView Chromium 80 ou plus) ouvre `<adresse de Linkivi>/player` en plein écran dans une WebView. Elle se présente au player comme `androidtv`, avec sa version ; elle n'ajoute aucune règle d'affichage. Avec une WebView plus ancienne, elle affiche « Mettez à jour Android System WebView » au lieu du player.
21. Elle démarre seule à l'allumage de l'appareil, après la mise à jour de l'app et après un plantage ; si Android tue l'affichage, la vue est recréée et le player rechargé. Au premier lancement, elle demande l'autorisation « afficher par-dessus les autres applications », sans laquelle Android 10 et plus ne la laisse pas démarrer seule.
22. Kiosque : plein écran permanent, l'écran ne s'éteint jamais de lui-même, la touche Retour n'a pas d'effet. Sur un appareil géré (MDM), l'app se verrouille au premier plan ; elle ne le demande jamais.
23. Les images et les vidéos sont gardées sur le disque de l'app, pas dans le cache de la WebView : le player donne à l'app tous les fichiers de la version reçue (liste et programmations), l'app les télécharge un par un, reprend un téléchargement coupé, réessaie toutes les 30 secondes et efface les fichiers qui ne servent plus. Le player lit un fichier gardé depuis le disque ; un fichier pas encore gardé passe en tête de file et la note « Téléchargement… 42 % » suit l'app (règle 14). Un fichier qui n'arrive pas (plus aucun octet pendant 90 secondes, ou refus du serveur) est sauté, comme une image qui ne se charge pas (règle 12). L'app sert une vidéo gardée par morceaux, sans que la WebView les décale : la WebView d'Android saute elle-même le début de chaque morceau demandé, ce qui rendait les vidéos noires sur l'app (2026-12-07).
24. Si le player n'a jamais été chargé sur l'appareil et que le serveur ne répond pas, l'app affiche « Pas de connexion à Linkivi » sur fond Nuit, avec un nouvel essai toutes les 10 secondes, « Réessayer » et « Réglages réseau » (ceux d'Android), le nom du réseau et la version de l'app. Une fois le player chargé, c'est lui qui gère l'absence de réseau (règle 10).
25. Réglages cachés : cinq appuis sur OK en moins de 3 secondes, ou un appui long sur Menu ; sur un écran tactile (téléphone, tablette), cinq touches sur l'écran en moins de 3 secondes (2026-12-07). Une fois l'écran connecté, ils demandent le code des réglages des écrans de l'entreprise (`organisations.md`, règle 4 bis), saisi sur un pavé navigable aux flèches ; l'app garde le dernier code reçu pour fonctionner hors ligne ; trois codes faux bloquent le pavé une minute. Avant la connexion, ils s'ouvrent sans code.
26. Les réglages cachés tiennent sur une page en plein écran, rubriques à gauche et un bouton « Fermer » sous elles ; Retour (télécommande) ou le geste retour d'un téléphone ferment aussi (2026-12-07) :
    - **État** : nom de l'écran, connexion (en ligne ou hors ligne, et le réseau), version diffusée, fichiers gardés sur l'appareil (nombre d'images et de vidéos, place prise et place libre), appareil (modèle, version d'Android, taille de l'image), versions de l'app et du player ;
    - **Actions** : « Recharger le player » (sans effacer les fichiers gardés), « Réglages réseau d'Android », « Quitter vers Android », « Déconnecter cet écran » en rouge, avec confirmation (efface le jeton et les fichiers gardés, affiche un nouveau code) ;
    - **Autorisations** : « Démarrer à l'allumage », accordée ou non ; une ligne non accordée ouvre la page d'Android qui l'accorde ;
    - **Serveur** : l'adresse de Linkivi, fixée à la compilation ; la changer déconnecte l'écran.
27 bis. Mise à jour de l'app hors Google Play : une minute après son démarrage puis une fois par jour, et à chaque ouverture des réglages cachés, l'app demande à Linkivi la version de l'APK déposé (`/android/version`, réponse `{ "version": "1.0.190", "size": … }`, « introuvable » sans APK ou sans numéro). Si elle est plus récente que la sienne (comparée nombre par nombre), les réglages cachés montrent dans Actions « Mise à jour de l'app · Version 1.0.190 disponible · Installer ». « Installer » fait d'abord autoriser Linkivi à installer des applications (réglage d'Android, une seule fois), télécharge l'APK avec « Téléchargement… 42 % », puis le donne à Android, qui demande toujours la confirmation de la personne : aucune installation silencieuse. Après l'installation, l'app redémarre seule (règle 21). En cas d'échec, « La mise à jour a échoué (raison) · Réessayer ». Installée par Google Play, l'app ne propose jamais sa propre mise à jour (2026-12-09).
27. L'app est distribuée en APK signé, téléchargeable depuis Linkivi à l'adresse `/android` ; le lien est en bas des pages de connexion (« Télécharger l'app Android ») et dans Réglages › Players, onglet ouvert à tous (renommé le 2026-12-07 : Windows et Linux y viendront ; carte « Android » avec le logo Android) (numéro de version de l'APK, taille, date de dépôt, adresse à taper sur un boîtier, quatre étapes d'installation ; « pas encore déposée » si le serveur n'a pas d'APK). Demande de l'utilisateur du 2026-12-06, sans maquette, emplacements à revoir. Chaque APK construit par la CI porte son numéro (1.0.<numéro de la construction>), écrit dans l'app et dans le fichier téléchargé (« Linkivi-1.0.181.apk ») (2026-12-07). Tant que la clé de signature n'existe pas, l'APK déposé est signé en debug (« Version d'essai ») ; Google Play viendra après un essai d'une semaine sur un vrai boîtier.

### Écrans synchronisés (demande du 2026-12-07, sans maquette ; ADR 0026)
28. Dans une zone aux « Écrans synchronisés » (`organisations.md`, règle 21 bis), chaque écran compte sa boucle depuis le même instant, sur l'horloge du serveur (reçue avec l'état, demi-trajet compris) : deux écrans de la zone qui diffusent la même liste montent le même contenu au même moment, à une fraction de seconde près, même allumés à des heures différentes. Un écran qui arrive (allumage, nouvelle version, changement de programmation) entre dans la boucle là où elle en est : une image s'affiche pour le reste de sa durée, une vidéo reprend au bon moment de son extrait. Le moment est calculé quand la vidéo est prête, pas quand elle commence à arriver : un écran au réseau lent la rejoint là où en sont les autres. Pendant un contenu, l'écran prépare déjà le fichier du suivant, et un fichier qui ne démarre pas ne bloque pas la boucle : le contenu suivant vient à son heure (2026-12-07).
29. Chaque contenu garde sa part de la boucle, égale à sa durée : un contenu hors de sa période est retiré de la boucle sur tous les écrans à la fois ; un fichier qui ne se lit pas, ou un flux sans article, garde sa part (l'image précédente reste) pour que les autres écrans ne se décalent pas. Un Flux RSS dure sa durée de contenu, quel que soit le nombre d'articles reçus.
30. Un diaporama « Au hasard » est mélangé de la même façon sur tous les écrans, et autrement à chaque tour. Hors ligne, l'écran garde le dernier écart d'horloge connu, ou celui de l'appareil après un redémarrage sans réseau.

### Player Raspberry Pi (maquette `maquettes/players-raspberry-pi.html`, validée le 2026-12-09 avec les 14 recommandations ; ADR 0028)
31. Le player Raspberry Pi est Chromium en plein écran sur `<adresse de Linkivi>/player?shell=raspberry&version=<version du paquet>` : le player lit son type et sa version dans l'adresse et les envoie avec la demande de code et le signe de vie (`raspberry`, affiché « Raspberry Pi »). Il n'ajoute aucune règle d'affichage. Matériel : Raspberry Pi 4 ou 5 (400, 500 et modules de calcul 4 et 5 compris), 2 Go de mémoire au moins, Raspberry Pi OS 64 bits (Debian 12 ou plus récent), avec ou sans bureau.
32. **Installation en une commande** : `curl -fsSL <adresse de Linkivi>/raspberrypi/install | sudo bash`, copiée depuis Réglages › Players. Le script vérifie tout avant de rien modifier et refuse en une phrase claire : système 32 bits (« réinstallez la version 64 bits »), Pi 3 et plus anciens ou moins de 2 Go (« Linkivi demande un Raspberry Pi 4 ou 5 avec 2 Go au moins »), Debian plus ancien que 12, lancé sans `sudo`. Il télécharge le paquet servi par le même serveur, l'installe avec ses dépendances (Chromium, `cage`), retient l'adresse du serveur qui l'a servi et l'utilisateur qui l'a lancé, règle le Pi (règles 33 à 36) puis redémarre dans 10 secondes sur le code. Relancer la commande sur un Pi déjà installé le met à jour sans rien perdre.
33. **Même affichage avec ou sans bureau** : le Pi démarre en mode texte et le service `linkivi-kiosk` ouvre Chromium dans `cage` (un affichage qui ne montre qu'une fenêtre, en plein écran, sans barre ni bureau) sur l'écran, avec l'utilisateur retenu. Un bureau installé n'est pas supprimé : `sudo linkivi-player desktop` le rend (ouverture de session automatique du bureau, Linkivi arrêté) et `sudo linkivi-player kiosk` revient à Linkivi.
34. Réglages du Pi : sortie HDMI imposée en 1920 × 1080 à 60 Hz (le téléviseur 4K agrandit), écran jamais mis en veille, logo et textes du démarrage de Linux masqués, pas de chien de garde matériel (essayé : un Pi un moment surchargé redémarrait en boucle et perdait le Wi-Fi), journal du système gardé sur la carte SD, limité à 30 Mo, pour retrouver après coup la cause d'un redémarrage. Les fichiers d'origine modifiés sont gardés à côté (`.avant-linkivi`). Le player tourne sa scène lui-même pour un écran en portrait (règle 16) : Linux ne tourne rien.
35. **Relance** : Chromium arrêté ou planté est relancé après 2 secondes, après 30 secondes s'il s'est arrêté trois fois en moins d'une minute ; l'avertissement « Chromium ne s'est pas arrêté correctement » n'apparaît jamais. Pas de surveillance d'une page figée.
36. **Réseau** : au démarrage, Chromium attend le réseau 60 secondes au plus et relance le Wi-Fi à 15 et à 45 secondes, puis démarre dans tous les cas. Ensuite, tant que le réseau manque plus de 30 secondes, le Wi-Fi est relancé chaque minute. À l'installation, un Wi-Fi dont le mot de passe n'était gardé que pour l'utilisateur du bureau est enregistré pour le système (sans cela il ne se reconnecte plus une fois le bureau arrêté ; constaté sur le POC) ; si le mot de passe n'est pas lisible, le script donne la commande à taper. L'économie d'énergie de la puce Wi-Fi est coupée (elle fait décrocher le Wi-Fi des Pi).
37. **Hors ligne** : les médias restent dans le cache de Chromium (règle 10), dans un profil propre à Linkivi sur la carte SD ; le player demande à Chromium de ne pas les effacer (stockage persistant). À prouver sur un vrai Pi, réseau coupé et Pi redémarré ; si cela échoue, le paquet gardera les fichiers lui-même comme l'app Android (règle 23).
38. **Pas de connexion** : si le serveur ne répond pas au démarrage et que le player n'a jamais été chargé sur ce Pi, Chromium ouvre la page « Pas de connexion à Linkivi » du paquet, sur fond Nuit, sans bouton : nouvel essai toutes les 10 secondes, puis le player dès que le serveur répond ; en bas, le réseau (Wi-Fi ou câble), l'adresse IP, le serveur et la version. Une fois le player chargé une fois, c'est lui qui gère l'absence de réseau (règle 10).
39. **Commande `linkivi-player`** (en SSH ou au clavier, à la place des réglages cachés d'Android) : `status` (serveur et s'il répond, versions du paquet et de Chromium, place prise par les fichiers gardés et place libre, réseau et adresse IP, dernière mise à jour), `reload` (relance Chromium sans rien effacer), `forget` (efface le jeton et les fichiers gardés : l'écran affiche un nouveau code), `server <adresse>` (change de serveur, puis `forget`), `desktop`, `kiosk`, `version`. Les commandes qui changent le Pi demandent `sudo`.
40. **Distribution** : la CI construit le paquet `linkivi-player_1.0.<numéro de la construction>_all.deb` (scripts seulement, aucun programme compilé), vérifie ses scripts et l'installe dans un Debian 13 vierge. Il est déposé à la main sur le serveur, dans le dossier du réglage `RaspberryPi:Folder` ; le plus récent est servi à `/raspberrypi`, son numéro et sa taille à `/raspberrypi/version` (« introuvable » sans paquet), le script d'installation à `/raspberrypi/install`, avec l'adresse du serveur qui le sert. Réglages › Players montre une carte « Raspberry Pi » sous la carte Android : version, matériel demandé, la commande avec « Copier » et quatre étapes ; « pas encore déposé » sans paquet (la commande n'est alors pas montrée).
41. **Mise à jour du player chaque nuit** : à une minute tirée au hasard entre 3 h et 4 h (heure du Pi), le Pi demande au serveur la version déposée (`/raspberrypi/version`). Si elle est plus récente que la sienne, il télécharge le paquet et l'installe : Chromium redémarre (une dizaine de secondes d'écran noir), le Pi ne redémarre pas. Serveur injoignable ou pas de paquet : rien ne change, nouvel essai la nuit suivante. Le résultat est noté et montré par `linkivi-player status` (« Mise à jour ») ; `sudo linkivi-player update` fait la même chose tout de suite. Jamais de retour à une version plus ancienne.
42. **Correctifs de sécurité de Raspberry Pi OS** : installés chaque jour, seulement ceux marqués sécurité par Debian ; jamais de changement de version de Debian ni de redémarrage forcé (un correctif du noyau attend le prochain redémarrage du Pi).

## Écarts (tranche verticale, PR « Écrans et player web »)
- Règle 10 : le hors ligne demande une adresse en https (ou `localhost`), comme tout service worker. Sur une adresse http du réseau local, le player fonctionne mais repart seulement avec le réseau.
- Règle 10 : le délai de la pastille est réglable par le serveur (`Player:OfflineAfterSeconds`, 60 par défaut), pas encore par le client.
- Règle 17 : une vidéo au mauvais format garde des bandes noires. Flouter une copie de la vidéo demanderait de la décoder deux fois, trop lourd pour un boîtier d'entrée de gamme.

### Démarrage (demande du 2026-12-02, maquette `maquettes/attente-filtres-logo.html`, décision 6)
18. À chaque démarrage, le player montre un écran de démarrage sur fond Nuit : les lettres du logo montent une à une, le point orange du dernier i tombe sur lui avec un rebond, puis une barre et « Démarrage… » jusqu'au code ou au premier contenu. Il dure au moins 1,5 seconde, pour que l'animation se voie, et 10 secondes au plus. Le même écran servira aux coquilles Android, Windows et Raspberry Pi.

## Parcours
### P1 — Lancer le player dans un navigateur
Ouvrir `<adresse de Linkivi>/player` sur l'ordinateur relié à l'écran, passer en plein écran (F11) → le code s'affiche → le saisir dans le back-office (P1 de `ecrans.md`).

### P2 — Diffuser sans réseau
Écran qui diffuse une liste → couper le réseau → la diffusion continue, la pastille « Hors ligne » apparaît → recharger la page → la diffusion reprend depuis le cache → rétablir le réseau → la pastille disparaît.

## Cas limites et erreurs
- Deux onglets du player sur le même navigateur : ils partagent le même jeton et affichent le même écran.
- Heure de l'appareil fausse : sans effet dans la tranche (aucune règle ne dépend encore de l'heure de l'appareil).
- Mémoire de cache pleine : le player garde les images de la version qu'il diffuse et efface les autres. Une image qui ne tient plus dans le cache est téléchargée à chaque démarrage.
- Serveur arrêté derrière son proxy, qui répond 502 : le player compte cela comme une absence de réseau et repart de sa copie gardée (demande du 2026-12-05, utile surtout à la coquille Android TV).
- Écran supprimé puis appareil ré-appairé : la version et les images gardées de l'ancien écran sont effacées.
- Une image change rarement : une image déjà en cache n'est pas téléchargée de nouveau (le fichier d'un média ne change pas après l'import ; une future fonction « remplacer le fichier » devra changer l'adresse de l'image).

## Droits
Aucun droit côté player : il ne voit que les données de son écran, par son jeton.

## Dépendances
Dépend du contrat exposé par `ecrans`, `listes`, `applications`, `programmations`.

## Hors périmètre
- Player Windows (il suit)
- Raspberry Pi : veille (demande du 2026-12-09), image prête à flasher, santé de l'appareil (température, sous-tension), modèle du Pi dans la fenêtre d'un écran
- Android TV : veille réelle (endormir l'appareil, le téléviseur suit par HDMI-CEC s'il l'accepte), reportée jusqu'au choix du matériel (décision de l'utilisateur, 2026-12-09)
- Android TV : Google Play, Fire TV, verrouillage « propriétaire de l'appareil », luminosité, capture du direct
- Commandes à distance et capture

## Vérifications réelles
- Player Raspberry Pi sur un vrai Pi, avec et sans bureau : installation, démarrage seul, vidéos gardées réseau coupé et après redémarrage, Wi-Fi qui revient, vidéo 1080p fluide, téléviseur 4K
- Coquille Android TV sur un vrai boîtier : démarrage à l'allumage, vidéos gardées puis lues réseau coupé et après une coupure de courant, réglages cachés à la télécommande
- Diffusion et redémarrage hors ligne sur un vrai boîtier
- Démarrage automatique à l'allumage (varie selon le boîtier)
- Lecture vidéo fluide sur un boîtier d'entrée de gamme
- Fondu fluide d'une image sur son fond flou (règle 17) sur un Raspberry Pi et un boîtier d'entrée de gamme
- Scène tournée (règle 16) sur une vraie télévision posée de côté, dans les deux sens
