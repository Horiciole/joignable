# JOI-020 · Profil du titulaire, code et jeton QR (écran 2)

| | |
| --- | --- |
| Statut | À faire |
| Jalon | M3 — Profil et relations |
| Dépend de | [JOI-014](../JOI-014-inscription-titulaire/) |
| Références | Cahier des charges §4.1 (étape 5)<br>Spécifications techniques §4 (Profiles), §3 (route `/profil`)<br>Maquette : écran 2 |

## Contexte

Chaque titulaire a un code court tapable et un QR, ses deux points d’entrée publics.

## Objectif

Créer le profil à l’inscription et afficher l’écran « Mon profil ».

## Périmètre

- Table `Profiles` : nom, prénom, ville, `PublicToken` (128 bits, 22 caractères), `ShortCode` (8 caractères, affiché `JN-XXXX-XX`), options, `DeletedAt`.
- Index sur nom, prénom et ville normalisés (sans accents, minuscules).
- Page `/profil` : salutation, carte « Mon code » avec QR, liste des proches par priorité avec statut, bouton « Ajouter un proche », barre d’onglets.
- Partage du code (lien `/c/{code}` via le partage natif du téléphone, repli copier).
- Révocation et régénération du jeton QR et du code.
- Autorisation sur la ressource : un titulaire ne voit que son profil.

## Hors périmètre

- Autocollant imprimable : JOI-021.

## Critères d’acceptation

- [ ] Écran fidèle à la maquette à 360 et 390 px, sans débordement, axe-core sans violation.
