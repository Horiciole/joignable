# JOI-032 · Recherche d’un profil par nom

| | |
| --- | --- |
| Statut | À faire |
| Jalon | M4 — Demande d’accès |
| Dépend de | [JOI-030](../JOI-030-verification-identite/), [JOI-020](../JOI-020-profil-titulaire/) |
| Références | Cahier des charges §4.3 (étape 1), §10 (anti-scraping) |

## Contexte

Sans QR ni code, un demandeur vérifié peut chercher un profil par nom exact et un critère de levée d’ambiguïté.

## Objectif

Trouver un profil sans permettre de parcourir l’annuaire.

## Périmètre

- Réservée aux demandeurs vérifiés.
- Nom, prénom exacts et ville obligatoires, comparés sous forme normalisée.
- Jamais de liste longue : au plus quelques résultats, sans numéro ni photo ; au-delà, demander un critère de plus.
- Chaque recherche compte dans les quotas et la détection d’abus.

## Critères d’acceptation

- [ ] Une recherche partielle (prénom seul, nom incomplet) ne renvoie rien.
