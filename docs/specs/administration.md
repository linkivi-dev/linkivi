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
| Hiérarchie revendeur → organisation → écran dans une seule instance | abandonner | Hors V1 (décision du 2026-11-30). La V1 n'a que des organisations ; le niveau revendeur s'ajoutera au-dessus (voir questions). |
| Revendeur déduit du nom de domaine (sous-domaine) | abandonner | Hors V1 (décision du 2026-11-30). |
| Domaines propres (CNAME, certificat émis à la demande) | abandonner | Hors V1 (décision du 2026-11-30). |
| Marque par revendeur (nom, couleur, logo, adresse d'envoi, « Propulsé par ») | abandonner | Hors V1 (décision du 2026-11-30). Marque Linkivi seule. |
| Liste des organisations, suspendre / réactiver | garder |  |
| Entrer dans une organisation (bandeau, entrée et sortie journalisées) | abandonner | Hors V1 (décision du 2026-11-30). Voir questions : utile au support même sans revendeur. |
| Supervision des écrans de toute la plateforme | garder |  |
| Tableau de bord, carte du monde des écrans, géolocalisation IP | abandonner | Définitif pour l'instant. |
| Réglages de la plateforme dans la console (SMTP, clés, quotas) | simplifier | Variables d'environnement en V1. |
| Espace revendeur : clients, marque, équipe, abonnement, méthodes de connexion | abandonner | Hors V1 (décision du 2026-11-30). |
| Mise en ligne automatique d'un revendeur dans le proxy | abandonner | Définitif : lié à l'hébergement du POC. |
| Opportunités (offre Entreprise, pilotes) | abandonner | Définitif : relève d'un CRM. |
| Contrôle de session à chaque requête (compte et organisation suspendus) | garder | Y compris pour les connexions temps réel déjà ouvertes. |
| Compte super-administrateur de la plateforme, créé au premier démarrage | garder | Un seul compte, créé depuis la configuration du serveur ; aucun compte du POC repris. |

## Questions ouvertes
1. « Entrer dans une organisation » suit la marque blanche hors de la V1. Sans elle, le support se fait par le client seul. La garder quand même pour l'équipe Linkivi ?

## Règles
À rédiger une fois l'inventaire validé.

## Parcours
À rédiger une fois l'inventaire validé.

## Cas limites et erreurs
À rédiger une fois l'inventaire validé.

## Droits
Équipe Linkivi seulement (super-administrateur).

## Dépendances
Dépend de : tous les modules (lecture). Expose : rien en V1.

## Hors périmètre
- Marque blanche : revendeurs, domaines, marque, espace revendeur
- Domaines propres

## Vérifications réelles
Rien.
