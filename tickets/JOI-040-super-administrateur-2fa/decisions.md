# Décisions techniques

## Désignation par l’empreinte du numéro, appliquée à chaque connexion

`Admin:SuperAdminPhoneHashes` contient l’empreinte HMAC (`ILookupHasher`) du numéro, jamais le numéro : la configuration et `.env` ne contiennent aucune coordonnée. La commande `admin empreinte <numéro>`, lancée sur le serveur visé (l’empreinte dépend de `Crypto:LookupKey`), la calcule. Deux empreintes au plus (titulaire et secours), vérifié au démarrage.

À chaque connexion, le rôle `SuperAdmin` est donné si le numéro est désigné, et **retiré sinon** : retirer un numéro de la configuration suffit à destituer, sans manipulation en base.

*Écarté :* attribuer le rôle par une commande en base. Plus discret, mais la désignation ne serait plus lisible dans la configuration du déploiement.

## Compte créé à la première connexion du numéro désigné

L’inscription (JOI-014) exige un code d’invitation que seul le super administrateur peut créer. Pour sortir de ce cercle, le compte d’un numéro désigné est créé dès `/connexion`, sans rôle ni numéro vérifié ; il ne s’ouvre qu’après la preuve WhatsApp. Rien ne distingue ce cas dans les réponses.

## Second facteur porté par la session, échéance conservée

Après le code, la session est réémise avec la revendication `joignable:mfa` (heure de validation) et **la même échéance** : valider le second facteur ne prolonge pas les 2 heures absolues. L’heure sert aussi à `[RequireRecentSecondFactor]` (moins de 15 minutes) pour les actions sensibles à venir (JOI-042, JOI-041).

## Sans second facteur : vers la saisie du code, pas vers « accès refusé »

Un super administrateur sans `joignable:mfa` qui ouvre `/admin` est envoyé sur `/compte/second-facteur?retour=…` (événement `OnRedirectToAccessDenied`) ; les autres comptes reçoivent la page 403. La politique `RequireSuperAdmin` reste la seule porte des pages `/admin`.

## Codes TOTP non rejouables, codes de secours à usage unique

`Users.TotpLastStep` garde le dernier pas de temps accepté : un code intercepté ne sert pas une seconde fois, même dans sa fenêtre de validité. Dix codes de secours de 10 signes, empreintes seules dans `RecoveryCodes`, affichés une fois à l’enrôlement. Un nouvel enrôlement les remplace.

## Verrouillage après cinq codes faux

Cinq échecs en 15 minutes (enrôlement ou saisie) coupent la session et écrivent `SecondFactorLocked` dans `AdminAuditLog`. Le compteur est en mémoire : suffisant avec une instance ; la limite de 30 requêtes par minute s’ajoute.

## QR code en image `data:`

Le QR code est une image SVG en `data:` (autorisée par `img-src`), pas un SVG en ligne : aucune exception à la CSP.
