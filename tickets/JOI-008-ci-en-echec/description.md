# JOI-008 — Intégration continue en échec

**Statut :** En cours

## Contexte

La CI de `main` échoue à l’analyse de secrets (licence `gitleaks-action` manquante) et à la vérification du modèle EF.

## Objectif

Obtenir une CI verte.

## Critères d’acceptation

- [ ] tous les travaux de la CI passent sur la demande de fusion.
