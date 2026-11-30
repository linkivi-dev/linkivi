# ADR 0008 — Journal de l'organisation et transfert de propriété

- **Statut** : proposée
- **Date** : 2026-11-30
- **Décidé par** : l'utilisateur (une décision n'est « acceptée » qu'avec son accord)

## Contexte
La règle 23 demande un journal des actions sur les membres et les zones, conservé 12 mois. La règle 15 demande que le propriétaire retape son mot de passe pour transférer la propriété, et que le nouveau propriétaire reçoive un e-mail. Le mot de passe et les e-mails appartiennent au module Comptes, le transfert au module Organisations (ADR 0004).

## Décision
- **Journal** : table `organizations.journal_entries`, filtrée par organisation comme les autres. Une ligne contient la date, l'auteur, l'action, le membre concerné et un détail en `jsonb` : rôle et zones avant et après, adresse invitée, nom de la zone.
  - Les noms des zones sont copiés au moment de l'action, pour qu'une zone supprimée reste lisible.
  - Les noms des personnes sont lus à l'affichage, pour qu'un nom changé apparaisse à jour.
  - La ligne est enregistrée dans la même transaction que le changement qu'elle décrit.
- **Effacement** : un service de fond efface chaque jour les lignes de plus de 12 mois, toutes organisations confondues. L'affichage ne montre jamais une ligne plus ancienne, même avant l'effacement.
- **Unicité du propriétaire** : l'index unique partiel `ix_memberships_one_owner` (déjà présent) la garantit. Le transfert se fait en deux écritures dans une transaction : l'ancien propriétaire devient administrateur, puis le nouveau devient propriétaire.
- **Contrats ajoutés à `Linkivi.Accounts.Contracts`** :
  - `IPasswordConfirmation.CheckAsync(compte, mot de passe)` : correct, faux ou verrouillé. Les erreurs comptent pour le verrouillage, comme à la connexion.
  - `IOwnershipMailer.SendAsync(OwnershipMail)` : e-mail au nouveau propriétaire, dans sa langue.

## Options écartées
- Journal en texte déjà rédigé — il ne pourrait pas s'afficher dans la langue de chaque lecteur.
- Une table par type d'action — trop de tables pour un affichage unique.
- Effacer les vieilles lignes à chaque écriture — une organisation inactive garderait des lignes de plus de 12 mois.
- Lire la table des comptes depuis Organisations pour vérifier le mot de passe — interdit par l'ADR 0004.

## Conséquences
- Chaque nouvelle action à journaliser ajoute une valeur à `JournalAction` et un texte en anglais et en français. Les lignes déjà écrites restent lisibles.
- La publication et l'appairage (briques suivantes) pourront écrire dans le même journal ; un filtre par type d'action deviendra utile à ce moment.
