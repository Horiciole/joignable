# Décisions techniques

## Textes en Markdown dans le dépôt, version dans l’en-tête

`src/Joignable.Web/Legal/{cgu,confidentialite,consentement-proche}.md`, avec un en-tête :

```text
---
version: 1
publie: 2026-11-27
statut: brouillon
---
```

Le juriste relit un fichier lisible, chaque changement passe par une revue et l’historique Git garde toutes les versions. `statut: brouillon` affiche un bandeau « à valider par un juriste » ; on l’enlève à la validation.

## L’empreinte porte sur le fichier entier, et une version publiée ne change plus

SHA-256 du fichier (en-tête compris, fins de ligne ramenées à `\n` pour que Windows et Linux donnent la même valeur). Au démarrage, chaque version est enregistrée dans `ConsentDocuments` ; **si une version existe déjà avec une autre empreinte, l’application refuse de démarrer** : modifier un texte oblige à augmenter sa version, sans quoi une acceptation passée ne prouverait plus quel texte a été lu.

*Écarté :* textes en base, modifiables depuis l’administration. Plus souple, mais le texte et sa preuve pourraient diverger sans revue.

## La version acceptée est celle affichée

Le formulaire envoie les versions qu’il a affichées. Si une nouvelle version a été publiée entre-temps, l’acceptation est refusée et le texte doit être relu ; rien n’est enregistré.

## Nouvelle version : redemandée à la connexion

À la connexion, un titulaire ou un demandeur qui n’a pas accepté la dernière version des CGU ou de la politique de confidentialité est envoyé sur `/cgu/accepter` avant d’aller plus loin. Le super administrateur sans ces rôles n’est pas concerné.

*Écarté :* contrôle à chaque requête. Plus strict, mais une requête de plus en base à chaque page pour un événement rare ; le ticket demande « à la connexion suivante ».

## Rendu Markdig sans HTML brut

Markdig avec les tableaux et `DisableHtml` : même un fichier modifié par erreur ne peut pas injecter de HTML dans la page.
