# Tickets

Chaque ticket est un dossier. Ensemble, les tickets décrivent tout le chemin jusqu’au MVP (jalons M0 à M6 des [spécifications techniques](../docs/specifications-techniques.md), §12).

## Structure d’un ticket

```text
tickets/JOI-012-webhook-whatsapp/
├─ description.md      obligatoire : contexte, objectif, périmètre, critères d’acceptation
├─ decisions.md        s’il y en a : décisions techniques, avec ce qui a été écarté et pourquoi
├─ implementation.md   obligatoire : ce qui a été fait et comment, et comment c’est vérifié
└─ remarques.md        s’il y en a : limites connues, points d’attention, pistes pour plus tard
```

Le dossier [`_exemple/`](_exemple/) montre un ticket rempli. Pour en créer un, copiez-le et renommez-le `JOI-NNN-titre-court`.

## Règles

- **Numérotation** : `JOI-NNN`, par dizaine selon le jalon (001-009 cadrage et fondations, 010-019 M2, 020-029 M3, 030-039 M4, 040-049 M5, 050+ M6). Un numéro n’est jamais réutilisé.
- **Statuts** : `À faire`, `À décider` (une décision doit être prise avant de coder), `En cours`, `Bloqué` (dépend d’autre chose, à préciser dans `remarques.md`), `Terminé`.
- **Pendant la réalisation** : `implementation.md` se remplit au fil de l’eau (fichiers touchés, choix faits en chemin) ; toute décision non triviale va dans `decisions.md`.
- **À la fin** : critères d’acceptation cochés, statut `Terminé`, tableau ci-dessous mis à jour dans le même commit que le code.
- **Pas de coordonnées réelles** (numéros, e-mails) dans les tickets, même en exemple.

## Décisions transverses

| Sujet | Décision | Ticket |
| --- | --- | --- |
| E-mails | Boîte e-mail LWS en SMTP pour commencer (peu d’utilisateurs pendant le pilote) | [JOI-005](JOI-005-messagerie-email-lws/) |
| SMS de repli | **À trancher** entre Twilio, Vonage et Infobip (les trois sont branchés, choix par `SMS_PROVIDER`) après un test Orange et MTN ; procédure : [docs/integrations/whatsapp-et-sms.md](../docs/integrations/whatsapp-et-sms.md) | [JOI-006](JOI-006-fournisseur-sms/) |
| Hébergement | **À trancher** | [JOI-004](JOI-004-hebergement-domaine/) |
| Captcha | Seuil et parcours en place, captcha simulé en développement ; **prestataire à choisir** | [JOI-043](JOI-043-anti-abus/) |
| Stockage des pièces d’identité | Volume Docker dédié, fichiers chiffrés par l’application (pilote) | [JOI-030](JOI-030-verification-identite/) |

## Tableau des tickets

### M1 — Fondations

| Ticket | Titre | Statut | Dépend de |
| --- | --- | --- | --- |
| [JOI-001](JOI-001-mise-en-place-depot/) | Mise en place du dépôt et fondations techniques | Terminé | — |
| [JOI-002](JOI-002-robustesse-installation-dev/) | Robustesse du script d’installation de développement | Terminé | JOI-001 |

### M0 — Cadrage

| Ticket | Titre | Statut | Dépend de |
| --- | --- | --- | --- |
| [JOI-003](JOI-003-compte-whatsapp-business/) | Compte WhatsApp Business Platform et vérification de l’entreprise | En cours | — |
| [JOI-004](JOI-004-hebergement-domaine/) | Hébergeur, serveur et nom de domaine | À décider | JOI-007 |
| [JOI-005](JOI-005-messagerie-email-lws/) | Envoi d’e-mails par une boîte LWS (SMTP) | En cours | JOI-001 |
| [JOI-006](JOI-006-fournisseur-sms/) | Choix du fournisseur SMS de repli | En cours | — |
| [JOI-007](JOI-007-validation-juridique/) | Validation juridique avant le pilote | À faire | — |

### M2 — Vérification des numéros

| Ticket | Titre | Statut | Dépend de |
| --- | --- | --- | --- |
| [JOI-010](JOI-010-modele-donnees-socle/) | Modèle de données socle : utilisateurs, vérifications, consentements, invitations | Terminé | JOI-001 |
| [JOI-011](JOI-011-documents-consentement/) | CGU, politique de confidentialité et consentements versionnés | En cours | JOI-010, JOI-007 |
| [JOI-012](JOI-012-webhook-whatsapp/) | Webhook WhatsApp entrant | Terminé | JOI-010, JOI-003 |
| [JOI-013](JOI-013-simulateur-webhook-dev/) | Simulateur de webhook WhatsApp pour le développement | Terminé | JOI-012 |
| [JOI-014](JOI-014-inscription-titulaire/) | Inscription du titulaire (écran 1) | Terminé | JOI-011, JOI-012, JOI-017 |
| [JOI-015](JOI-015-verification-email/) | Vérification de l’adresse e-mail par lien | Terminé | JOI-005, JOI-019 |
| [JOI-016](JOI-016-connexion-sessions/) | Connexion par WhatsApp et gestion des sessions | Terminé | JOI-012 |
| [JOI-017](JOI-017-invitations-pilote/) | Codes d’invitation du pilote | Terminé | JOI-010 |
| [JOI-018](JOI-018-repli-sms/) | Repli SMS de la vérification | Terminé | JOI-006, JOI-012, JOI-019 |
| [JOI-019](JOI-019-outbox-taches-fond/) | Outbox, envoi d’e-mails en tâche de fond et socle des tâches planifiées | Terminé | JOI-005, JOI-010 |

### M3 — Profil et relations

| Ticket | Titre | Statut | Dépend de |
| --- | --- | --- | --- |
| [JOI-020](JOI-020-profil-titulaire/) | Profil du titulaire, code et jeton QR (écran 2) | Terminé | JOI-014 |
| [JOI-021](JOI-021-qr-autocollant/) | QR code SVG et autocollant imprimable (écran 9) | En cours | JOI-020 |
| [JOI-022](JOI-022-pages-publiques/) | Pages publiques du QR et du code (écran 6) | Terminé | JOI-020 |
| [JOI-023](JOI-023-ajout-relation/) | Ajout d’un proche et invitation (écran 3) | Terminé | JOI-020 |
| [JOI-024](JOI-024-consentement-proche/) | Page d’invitation et consentement du proche (écran 5) | Terminé | JOI-023, JOI-011, JOI-012 |
| [JOI-025](JOI-025-gestion-relations-retrait/) | Modifier, réordonner et retirer un proche ; retrait par le proche | Terminé | JOI-024 |
| [JOI-026](JOI-026-reglages-droits-personnes/) | Réglages, suppression du profil et export des données | Terminé | JOI-020 |

### M4 — Demande d’accès

| Ticket | Titre | Statut | Dépend de |
| --- | --- | --- | --- |
| [JOI-030](JOI-030-verification-identite/) | Vérification d’identité du demandeur | Terminé | JOI-016 |
| [JOI-031](JOI-031-file-verification-identites/) | File de vérification des identités (administration) | Terminé | JOI-030, JOI-040 |
| [JOI-032](JOI-032-recherche-profil/) | Recherche d’un profil par nom | Terminé | JOI-030, JOI-020 |
| [JOI-033](JOI-033-demande-acces/) | Demande d’accès : motif et déclaration sur l’honneur (écran 7) | Terminé | JOI-030, JOI-022 |
| [JOI-034](JOI-034-revelation-relais/) | Révélation du contact prioritaire et relais (écran 8) | Terminé | JOI-033, JOI-035 |
| [JOI-035](JOI-035-journal-acces-chaine/) | Journal d’accès en ajout seul, chaîné | Terminé | JOI-010 |
| [JOI-036](JOI-036-notifications/) | Notifications dans l’application et par e-mail | Terminé | JOI-019, JOI-034 |
| [JOI-037](JOI-037-journal-titulaire/) | Journal d’accès du titulaire (écran 4) | Terminé | JOI-035, JOI-036 |
| [JOI-038](JOI-038-signalement-abus/) | Signalement d’un abus | Terminé | JOI-035 |
| [JOI-040](JOI-040-super-administrateur-2fa/) | Espace super administrateur et second facteur | Terminé | JOI-016, JOI-035 |

### M5 — Administration et durcissement

| Ticket | Titre | Statut | Dépend de |
| --- | --- | --- | --- |
| [JOI-041](JOI-041-instruction-signalements/) | Instruction des signalements et sanctions | Terminé | JOI-038, JOI-040 |
| [JOI-042](JOI-042-consultation-coordonnees-cles/) | Consultation journalisée des coordonnées et protection des clés | Terminé | JOI-040 |
| [JOI-043](JOI-043-anti-abus/) | Détection d’abus, limites de débit complètes et captcha | Terminé | JOI-033, JOI-038 |
| [JOI-044](JOI-044-retention-integrite/) | Rétention, purges et intégrité des journaux | Terminé | JOI-035, JOI-030, JOI-007 |
| [JOI-045](JOI-045-deploiement-continu/) | Déploiement continu sur la recette et la production | En cours | JOI-004 |
| [JOI-046](JOI-046-sauvegardes-supervision/) | Sauvegardes hors serveur, restauration testée et supervision | En cours | JOI-004 |
| [JOI-047](JOI-047-pwa-performance-accessibilite/) | Application installable, performance et accessibilité mesurées | Terminé | JOI-037 |
| [JOI-048](JOI-048-revue-securite/) | Revue de sécurité avant le pilote | Terminé | JOI-042, JOI-043 |

### M6 — Pilote fermé

| Ticket | Titre | Statut | Dépend de |
| --- | --- | --- | --- |
| [JOI-050](JOI-050-pilote-yaounde/) | Pilote fermé à Yaoundé | En cours | JOI-048, JOI-045, JOI-046, JOI-007 |
