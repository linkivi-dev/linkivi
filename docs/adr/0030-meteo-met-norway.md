# ADR 0030 — Prévisions météo et recherche de lieux

- **Statut** : acceptée (2026-12-11, avec la maquette)
- **Date** : 2026-12-11
- **Décidé par** : Ludovic Prieur (maquette `applications-meteo.html` validée le 2026-12-11 : « ok pour tes recommandations ») ; choix techniques ci-dessous proposés par Claude

## Contexte
L'application Météo (`applications.md`, règles 61 à 70) montre les prévisions d'un lieu sur les écrans, dans un widget, et bientôt en page entière. Linkivi est vendu : la source doit permettre l'usage commercial. Il faut aussi trouver un lieu par son nom. Le POC était passé d'Open-Meteo à WeatherAPI.com (clé payante) pour la même raison de licence.

## Décision
- **Prévisions : MET Norway** (`api.met.no`, `locationforecast/2.0/compact`) : gratuit, usage commercial permis, licence CC BY 4.0 (crédit « Données MET Norway »), sans clé. Ses conditions sont suivies : un User-Agent qui nomme Linkivi et une adresse de contact (`Weather:UserAgent`), coordonnées à 4 décimales au plus, `If-Modified-Since` et `Expires` respectés, pas plus de 20 requêtes par seconde.
- **Lieux : Nominatim** (OpenStreetMap), seulement au clic sur « Rechercher » (jamais pendant la frappe), une requête par seconde au plus pour tout le serveur, 5 lieux de type ville ou village gardés, réponses gardées un jour. Crédit « © OpenStreetMap ».
- **Un module `Linkivi.Weather`** et son interface publique `Linkivi.Weather.Contracts` (`IWeather`) : chercher des lieux, donner les prévisions d'un point. Les Écrans (widget, player) passent par lui ; le navigateur et les écrans n'appellent jamais MET Norway ni Nominatim.
- **Cache en mémoire, commun à toutes les entreprises** (la météo d'un point est publique) : un point = coordonnées arrondies à 2 décimales (~1 km), 5 000 points au plus ; relu quand MET Norway le permet (`Expires`, borné entre 10 min et 2 h, 30 min sans en-tête), à la demande, sans tâche de fond. En panne : les dernières prévisions restent servies, nouvel essai après 10 min.
- **Huit ciels** tirés des symboles de MET Norway (dégagé, voilé, nuageux, brouillard, pluie, pluie et neige, neige, orage) et la nuit ; les jours (min., max., ciel de 13 h) sont calculés à l'heure de l'entreprise.
- **Contrat `player-v1`, compatible** : un widget `weather` porte `weather` (adresse de ses prévisions), `show`, `minMax`, `wind`, `unit` et `label` ; `GET /api/player/v1/weather/{point}` rend les heures (UTC) et les jours, pour un point qu'un widget publié de l'écran affiche seulement. Le player garde la dernière réponse et redemande toutes les 30 minutes. Un player qui ne connaît pas `weather` l'ignore.
- **Icônes du ciel** écrites une fois en TypeScript (`src/Linkivi.Player/src/weather/sky.ts`) : le player les dessine, et le back-office reçoit le même code compilé (`wwwroot/weather/weather.js`) pour son aperçu.
- **Faux fournisseur** (`Weather:Source` = `Fake`) pour les tests et le travail sans réseau : des lieux fixes (Lausanne, Genève, trois Saint-Martin, Zurich) et des prévisions calculées.

## Options écartées
- Open-Meteo gratuit : usage non commercial seulement ; son offre payante demande une clé (plan B si MET Norway ne convenait plus).
- WeatherAPI.com (POC) : clé et abonnement pour un usage commercial.
- Recherche pendant la frappe : interdite par les conditions de Nominatim.
- Prévisions lues par l'écran lui-même : chaque écran interrogerait MET Norway, sans cache commun ni User-Agent maîtrisé.

## Conséquences
- Le serveur doit pouvoir sortir en HTTPS vers `api.met.no` et `nominatim.openstreetmap.org`.
- Un redémarrage vide le cache : le premier écran qui demande relit le point.
- Au-delà de l'usage raisonnable de Nominatim (beaucoup de clients), il faudra un service de géocodage payant ou hébergé.
