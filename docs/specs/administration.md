# Console d'administration et revendeurs

- **Statut** : inventaire fait (à valider)
- **Plan minimum** : —
- **Mode** : console de la plateforme
- **Maquettes** : à reprendre du POC : `admin-refonte-facturation-pub-reglages.html`, `admin-carte-ecrans.html`

## But
Permettre à l'équipe Linkivi (et plus tard aux revendeurs) de gérer les organisations, superviser les écrans et dépanner sans aller sur place.

## Inventaire du POC
| Fonction du POC | Décision | Remarque |
|---|---|---|
| Hiérarchie revendeur → organisation → écran dans une seule instance | garder | Dans le modèle de données dès le départ, même avec un seul revendeur. |
| Revendeur déduit du nom de domaine (sous-domaine) | garder |  |
| Domaines propres (CNAME, certificat émis à la demande) | abandonner | Hors V1, avec le premier revendeur. |
| Marque par revendeur (nom, couleur, logo, adresse d'envoi, « Propulsé par ») | simplifier | V1 : marque Linkivi lue depuis le revendeur unique. |
| Liste des organisations, suspendre / réactiver | garder |  |
| Entrer dans une organisation (bandeau, entrée et sortie journalisées) | garder | Indispensable au support. |
| Supervision des écrans de toute la plateforme | garder |  |
| Tableau de bord, carte du monde des écrans, géolocalisation IP | abandonner | Définitif pour l'instant. |
| Réglages de la plateforme dans la console (SMTP, clés, quotas) | simplifier | Variables d'environnement en V1. |
| Espace revendeur : clients, marque, équipe, abonnement, méthodes de connexion | abandonner | Hors V1. |
| Mise en ligne automatique d'un revendeur dans le proxy | abandonner | Définitif : lié à l'hébergement du POC. |
| Opportunités (offre Entreprise, pilotes) | abandonner | Définitif : relève d'un CRM. |
| Contrôle de session à chaque requête (compte, organisation, revendeur suspendus) | garder | Y compris pour les connexions temps réel déjà ouvertes. |

## Questions ouvertes
1. Un premier revendeur est-il prévu ? Si oui, l'espace revendeur remonte dans la V1.

## Règles
À rédiger une fois l'inventaire validé.

## Parcours
À rédiger une fois l'inventaire validé.

## Cas limites et erreurs
À rédiger une fois l'inventaire validé.

## Droits
Équipe Linkivi seulement (et revendeurs pour leurs organisations, plus tard).

## Dépendances
Dépend de : tous les modules (lecture). Expose : revendeur courant (marque, domaine).

## Hors périmètre
- Espace revendeur
- Domaines propres

## Vérifications réelles
Rien.
