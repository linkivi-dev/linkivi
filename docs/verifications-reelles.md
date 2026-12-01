# Vérifications réelles

Ce que les tests automatiques et les faux fournisseurs ne peuvent pas prouver : vrais comptes externes, vrais appareils, vrais paiements. Claude ajoute une ligne ; **seul l'utilisateur coche**, après l'avoir fait.

| ☐ | Brique | À faire | Avec quoi | Résultat |
|---|---|---|---|---|
| ☐ | Comptes et organisation | Recevoir l'e-mail de vérification et celui du mot de passe oublié, ouvrir les liens, vérifier qu'ils n'arrivent pas en indésirables | Serveur SMTP Infomaniak ou Brevo, expéditeur en `lok-izy.fr` (`Email__Provider=Smtp`, `Email__From`, `Email__Smtp__*`) | |
| ☐ | Comptes et organisation | Créer le super-administrateur au premier démarrage du serveur et se connecter avec | Variables `Platform__SuperAdmin__Email` et `Platform__SuperAdmin__Password` sur SRVWEB01 | |
| ☐ | Comptes et organisation | Rester connecté après un redémarrage du serveur (clés de session en base) | Serveur de staging | |
| ☐ | Membres et zones | Recevoir un e-mail d'invitation, ouvrir le lien sur un autre appareil, créer le compte et arriver dans l'organisation ; vérifier qu'il n'arrive pas en indésirables | Serveur SMTP réel et deux vraies adresses | |
| ☐ | Membres et zones | Transférer la propriété et recevoir l'e-mail « Vous êtes maintenant propriétaire » sur la vraie adresse du nouveau propriétaire | Serveur SMTP réel | |
| ☐ | Médiathèque | Importer de vraies photos de téléphone (portrait, paysage, HEIC refusé), les voir droites dans la médiathèque ; vérifier que le dossier des médias est hors du dossier de l'application et compris dans la sauvegarde | Serveur de staging, variable `Media__Root` (par exemple `/srv/linkivi/media`) | |
| ☐ | Écrans et player web | Ouvrir `/player` sur un vrai écran (navigateur en plein écran), saisir le code, choisir une liste : les images défilent sans écran noir ; supprimer l'écran : le code revient | Serveur de staging et un PC ou un boîtier relié à un écran | |
| ☐ | Écrans et player web | Vérifier que le proxy du serveur ne met pas en mémoire tampon `/api/player/v1/events` : une publication arrive sur l'écran en quelques secondes | Proxy HTTPS de SRVWEB01 | |
| ☐ | Écrans et player web | Couper le réseau de l'écran plus de 90 secondes : la page Écrans le montre Hors ligne, puis En ligne au retour | Écran de test | |
| ☐ | Écrans en cartes et format portrait | Mettre un écran en Portrait sur une vraie télévision posée de côté : l'image est droite (sinon « Tourner à gauche » la redresse), la pastille « Hors ligne » et la note de chargement restent lisibles ; une image paysage passe sur son fond flou sans saccade | Une télévision sur support pivotant, un PC ou un Raspberry Pi | |
| ☐ | Hors ligne du player | Écran qui diffuse en https : débrancher le réseau, la pastille « Hors ligne » apparaît en une minute ; éteindre et rallumer l'appareil sans réseau, la diffusion reprend ; rebrancher, la pastille disparaît | Serveur de staging en https et un vrai écran | |
| ☐ | Refonte « Corporate 2 » | Parcourir les pages sur Windows (Edge, Chrome) et sur un téléphone Android : listes déroulantes, champ numérique − + (maintenir un bouton), import en déposant des fichiers ; passer l'appareil en mode sombre avec « Comme mon appareil » | Poste Windows et téléphone de l'utilisateur, serveur de staging ou local | |
| ☐ | Listes : colonne d'applications | Réordonner une liste en glissant la poignée sur un écran tactile (tablette, téléphone) et à la souris sous Windows ; glisser « Image » de la colonne entre deux contenus | Poste Windows et téléphone ou tablette de l'utilisateur | |
| ☐ | Vidéos | Sur le serveur : `apt install ffmpeg`, autoriser des envois de 2 Go dans le proxy HTTPS (`client_max_body_size`, délais), importer une vraie vidéo de téléphone (MOV debout) et une vidéo 4K : la conversion avance, la vidéo est droite, 1080p au plus, et se lit dans la fenêtre du média | Serveur de staging et vraies vidéos | |
| ☐ | Vidéos | Diffuser une liste avec une vidéo MP4 sur un vrai écran (Chrome en plein écran, puis Android TV) : lecture fluide sans son, pas d'écran noir entre la vidéo et l'image suivante ; couper le réseau, la vidéo continue depuis le cache | Serveur de staging et un vrai écran | |
| ☐ | Vidéos | Sur le poste Windows : installer ffmpeg (`winget install Gyan.FFmpeg`), lancer `scripts/verifier.ps1` et importer une vidéo en local | Poste de l'utilisateur | |
