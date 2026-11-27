# Décisions techniques

## Rien n’est créé avant la preuve WhatsApp

Le formulaire est gardé dans le cookie chiffré de la vérification (`PendingVerification.Registration`), dans le navigateur de la personne. Le compte, le profil, les consentements et la consommation du code d’invitation sont écrits **en une transaction**, une fois le message reçu : un numéro qui n’est jamais prouvé ne laisse aucune trace, et un code d’invitation n’est jamais consommé sans compte.

## Même parcours pour un numéro déjà inscrit

Le formulaire et la page d’attente se comportent de la même façon ; « Ce numéro a déjà un compte » ne s’affiche qu’après la preuve de possession. Aucun second compte n’est créé et le code d’invitation n’est pas consommé.

## Table `Profiles` complète dès maintenant (avec JOI-020)

JOI-020 décrit la table et dit « créer le profil à l’inscription ». La table est créée ici entière (noms et formes normalisées, jeton du QR de 128 bits, code court de 8 signes, options, `DeletedAt`) : ajouter plus tard des colonnes obligatoires à des lignes existantes serait plus délicat. La page `/profil`, le QR, la révocation et le partage restent dans JOI-020.

## E-mail facultatif

Recommandé (c’est le canal des notifications d’accès), mais pas obligatoire : beaucoup de titulaires visés n’en utilisent pas. Une adresse déjà prise par un autre compte arrête l’inscription avec un message clair (après la preuve du numéro).

## Transaction explicite dans `IUnitOfWork`

`InTransactionAsync` : la consommation du code d’invitation est une mise à jour directe en base (`ExecuteUpdate`) ; seule une transaction englobante permet de l’annuler avec le reste.
