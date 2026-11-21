# JOI-006 · Choix du fournisseur SMS de repli

| | |
| --- | --- |
| Statut | À décider |
| Jalon | M0 — Cadrage |
| Dépend de | — |
| Références | Cahier des charges §5 (repli SMS), §12 (coûts)<br>Spécifications techniques §6 (repli SMS), §12 (question ouverte) |

## Contexte

Le SMS ne sert qu’en repli : proche sans WhatsApp, ou trois essais WhatsApp infructueux. C’est le seul poste de coût qui croît avec l’usage.

## Objectif

Choisir un opérateur ou un agrégateur SMS couvrant le Cameroun, avec si possible un palier gratuit ou des crédits d’essai, et une API simple.

## Périmètre

- Lister les candidats et comparer : couverture Orange et MTN Cameroun, prix par SMS, palier gratuit ou crédits offerts, délivrabilité, identifiant d’expéditeur alphanumérique (`Joignable`), API HTTP, facturation (paiement local, carte).
- Tester l’envoi vers un numéro Orange et un numéro MTN.
- Consigner la décision et ses raisons dans `decisions.md`.

## Hors périmètre

- Implémentation de l’envoi : JOI-018.

## Critères d’acceptation

- [ ] Un fournisseur est choisi, avec son coût par SMS et ses limites écrits ici.
- [ ] Un SMS de test est reçu sur un numéro Orange et un numéro MTN du Cameroun.
