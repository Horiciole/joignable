# Joignable — Spécifications techniques du MVP

Nov 21, 2026 · @Boule

## 1. Décisions techniques et périmètre du MVP

Le MVP est une application web monolithique en C# avec Razor Pages, rendue côté serveur, pensée d’abord pour un téléphone d’entrée de gamme sur une connexion lente. Ce document traduit le cahier des charges de Joignable et les maquettes en choix techniques.

| Domaine | Choix | Raison | Écarté |
| --- | --- | --- | --- |
| Langage et plateforme | C# sur la dernière version LTS de .NET (la 10 à la date de rédaction) | Choix du porteur, support à long terme | — |
| Application web | ASP.NET Core Razor Pages, rendu serveur | Pages légères, très peu de JavaScript, modèle simple pour des écrans centrés sur un formulaire | Blazor Server (connexion permanente fragile sur réseau lent), Blazor WebAssembly (téléchargement initial lourd), MVC (plus de cérémonie pour peu de gain) |
| Interactivité | JavaScript natif minimal, htmx en option pour les mises à jour partielles | Évite une application monopage | React ou Vue |
| Style | CSS maison avec variables issues de la charte | Poids minimal, fidélité aux maquettes | Bootstrap (poids, rendu générique) |
| Données | PostgreSQL avec Entity Framework Core (pilote Npgsql) | Libre, robuste, peu coûteux à héberger | SQL Server (licence et hébergement plus coûteux) |
| Fichiers sensibles | Pièces d’identité chiffrées, sur un stockage objet compatible S3 ou, pour le pilote, un disque chiffré | Isoler ces fichiers de la base | Stockage en base |
| Hébergement | Un serveur Linux avec Docker Compose : application, PostgreSQL, reverse proxy Caddy avec HTTPS automatique | Un seul serveur suffit pour le pilote, coût bas | Kubernetes, services managés au départ |
| Messagerie | WhatsApp Business Platform (API Cloud), webhook entrant uniquement ; SMS via un fournisseur derrière une interface ; e-mail transactionnel | Validation gratuite par message entrant, repli SMS isolé | Réponses WhatsApp sortantes (payantes au-delà du quota) |
| Tâches de fond | `BackgroundService` et table d’envoi (outbox) | Suffisant pour le volume du pilote | Hangfire ou Quartz au départ |
| Journalisation | Serilog en JSON vers la sortie standard, sans données personnelles en clair | Exploitable, conforme à la minimisation | Journaux textuels avec numéros |

**Principes.**

- Un seul projet déployable, découpé en couches, pas de microservices.
- Toute décision d’accès aux contacts passe par un seul service (section 7).
- Aucun numéro ni e-mail n’est lu en clair en dehors de ce service.
- Le serveur est sans état : sessions par cookie, clés de protection des données en base, donc déployable en plusieurs instances plus tard.

**Dans le MVP** (reprend la section 13 du cahier des charges) : profil vérifié, relations avec validation WhatsApp inversé et repli SMS, QR et code, demande d’accès avec identité vérifiée et journal, signalement d’abus, outil de modération minimal pour le super administrateur.

**Hors MVP.** Application mobile native, comptes d’organisation d’urgence (phase 2), réglage d’accès direct aux urgences, vérification d’identité par prestataire, anglais, carte, vidéo.

## 2. Architecture

Un seul serveur héberge l’application, la base de données et les fichiers chiffrés ; seul le reverse proxy est exposé à Internet.

&#91;embedded content: architecture du MVP · 1 serveur, 4 services\]

Les navigateurs et WhatsApp arrivent par Caddy ; l’application parle à PostgreSQL, au volume de fichiers, au fournisseur SMS et au service d’e-mail, jamais l’inverse.

- **Entrant** : HTTPS vers Caddy, et le webhook de Meta vers `/webhooks/whatsapp`.
- **Sortant** : SMS en repli seulement, e-mails d’alerte ; aucun message WhatsApp sortant.
- **Réseau** : PostgreSQL et les fichiers restent sur le réseau interne de Docker, sans port publié ; seuls les ports 80 et 443 sont ouverts, SSH par clé uniquement.
- **Plus tard** : le serveur étant sans état, on pourra ajouter une seconde instance de l’application derrière le même proxy et déplacer la base vers un service géré.

## 3. Structure de la solution, pages et routes

La solution compte quatre projets en couches et trois projets de test ; chaque page Razor correspond à un écran de la maquette.

```text
Joignable.sln
├─ src/
│  ├─ Joignable.Domain          entités, énumérations, règles pures (AccessDecision)
│  ├─ Joignable.Application     services, interfaces (ISmsSender, IClock…), DTO
│  ├─ Joignable.Infrastructure  EF Core, migrations, chiffrement, stockage, e-mail, SMS, WhatsApp
│  └─ Joignable.Web             Razor Pages, middleware, webhook, wwwroot, ressources .resx
└─ tests/
   ├─ Joignable.Domain.Tests        tests unitaires des règles
   ├─ Joignable.Web.IntegrationTests  pages et webhook sur une vraie base
   └─ Joignable.E2E                 parcours complets sur navigateur
```

**Conventions.**

- Pages à handlers `OnGet` et `OnPost`, avec redirection après soumission pour éviter les doubles envois.
- Un modèle de page par écran ; la validation utilise les annotations de données, avec les messages dans les fichiers `.resx` (français par défaut).
- Les composants de la charte (bouton, pastille de statut, encadré d’information, champ) sont des vues partielles ou des balises personnalisées réutilisables.
- Un jeton antifalsification sur tous les formulaires, activé par défaut dans Razor Pages.
- Toutes les heures sont stockées en UTC et affichées en heure du Cameroun (UTC+1).

**Routes.**

| Route | Page | Accès | Écran |
| --- | --- | --- | --- |
| `/inscription` | Account/Register | Visiteur | 1 |
| `/inscription/verifier` | Account/VerifyPhone | Visiteur | 1 (attente du message WhatsApp) |
| `/connexion` | Account/Login | Visiteur | 1 |
| `/profil` | Profile/Index | Titulaire | 2 |
| `/proches/ajouter` | Relations/Add | Titulaire | 3 |
| `/proches/{id}` | Relations/Edit | Titulaire | 3 (modifier, retirer) |
| `/journal` | Audit/Index | Titulaire | 4 |
| `/reglages` | Settings/Index | Titulaire | Réglages (affichage du prénom) |
| `/i/{jeton}` | Invitation/Index | Public, par jeton | 5 |
| `/p/{jeton}` | Public/Profile | Visiteur | 6 |
| `/c/{code}` | Public/ByCode | Visiteur | 6 (redirige vers `/p/{jeton}`) |
| `/demande/{jeton}` | Access/Request | Demandeur vérifié | 7 |
| `/demande/{id}/contact` | Access/Reveal | Demandeur vérifié | 8 |
| `/verification-identite` | Identity/Submit | Demandeur | Pièce et selfie |
| `/signalement/{id}` | Report/Create | Titulaire, relation, demandeur | Signalement |
| `/autocollant` | Profile/Sticker | Titulaire | 9, version imprimable |
| `/admin/identites` | Admin/Identities | Super administrateur | File de vérification |
| `/admin/signalements` | Admin/Reports | Super administrateur | Instruction des abus |
| `/admin/coordonnees/{id}` | Admin/Reveal | Super administrateur | Consultation journalisée |
| `/webhooks/whatsapp` | Point d’accès minimal | Meta, signature obligatoire | — |
| `/sante` | Vérification de santé | Supervision | — |

## 4. Modèle de données

Le schéma compte quinze tables PostgreSQL ; les numéros et e-mails sont chiffrés, et deux tables de journal n’acceptent que l’ajout de lignes.

**Conventions.** Identifiants `uuid` (v7 si possible), dates en `timestamptz` UTC, énumérations stockées en texte avec contrainte `CHECK`, suppression logique par `DeletedAt` pour les profils et relations (purge définitive après un délai fixé avec le juriste). Les champs `*Enc` sont du `bytea` chiffré (section 8) ; les champs `*Hash` sont des empreintes HMAC servant aux recherches exactes.

| Table | Colonnes principales | Contraintes et index |
| --- | --- | --- |
| `Users` | `Id`, `PhoneEnc`, `PhoneHash`, `EmailEnc`, `EmailHash`, `PhoneVerifiedAt`, `EmailVerifiedAt`, `Status` (Active, Suspended, Banned), `TotpSecretEnc`, `CreatedAt`, `LastLoginAt` | `PhoneHash` unique ; `EmailHash` unique s’il existe |
| `UserRoles` | `UserId`, `Role` (Holder, Requester, OrgAgent, SuperAdmin) | Clé `(UserId, Role)` |
| `Profiles` | `Id`, `UserId`, `FirstName`, `LastName`, `City`, `PublicToken` (22 caractères, 128 bits), `ShortCode` (8 caractères), `ShowFirstName`, `AllowEmergencyDirect`, `CreatedAt`, `DeletedAt` | `UserId` unique ; `PublicToken` et `ShortCode` uniques ; index sur nom, prénom et ville normalisés (sans accents, minuscules) |
| `Relations` | `Id`, `ProfileId`, `UserId` (si la relation a un compte), `FirstName`, `LastName`, `PhoneEnc`, `PhoneHash`, `EmailEnc`, `Kind`, `Priority`, `Mode` (Direct, Relay), `Status` (Pending, Validated, Refused, Withdrawn), `InviteTokenHash`, `InviteExpiresAt`, `ValidatedAt`, `ValidatedVia` (WhatsApp, Sms) | `(ProfileId, PhoneHash)` unique ; `(ProfileId, Priority)` ; `InviteTokenHash` unique |
| `Verifications` | `Id`, `Purpose` (Register, Login, Relation, RequesterPhone), `SubjectId`, `ExpectedPhoneHash`, `CodeHash`, `Channel`, `Status` (Pending, Verified, Expired, Failed), `Attempts`, `ProviderMessageId`, `CreatedAt`, `ExpiresAt`, `VerifiedAt` | `ProviderMessageId` unique (idempotence) ; index sur `(ExpectedPhoneHash, Status)` |
| `ConsentDocuments` | `Id`, `Kind` (Terms, Privacy, RelationConsent), `Version`, `PublishedAt`, `ContentHash` | `(Kind, Version)` unique |
| `ConsentRecords` | `Id`, `SubjectKind` (Holder, Relation), `SubjectId`, `DocumentId`, `AcceptedAt`, `Proof` (WhatsApp, Sms, Web) | Index sur `(SubjectKind, SubjectId)` |
| `IdentityChecks` | `Id`, `UserId`, `DocumentBlobKey`, `SelfieBlobKey`, `Status` (Submitted, Approved, Rejected), `ReviewedBy`, `ReviewedAt`, `RejectReason`, `RetainUntil` | Index sur `Status` pour la file de vérification |
| `AccessRequests` | `Id`, `RequesterId`, `ProfileId`, `Reason` (Unreachable, Medical, Accident, Other), `ReasonText`, `OathAcceptedAt`, `Decision` (Denied, Relay, RevealOne), `CreatedAt` | Index sur `(RequesterId, CreatedAt)` pour les quotas |
| `AccessLog` | `Id` (bigint), `At`, `RequestId`, `RequesterId`, `ProfileId`, `RelationId`, `Action` (RevealOne, RevealNext, Relay), `IpHash`, `DeviceHash`, `PrevHash`, `RowHash` | Ajout seul, chaîne d’empreintes (section 8) |
| `AdminAuditLog` | `Id` (bigint), `At`, `AdminId`, `Action`, `TargetKind`, `TargetId`, `Reason`, `PrevHash`, `RowHash` | Ajout seul, distinct de `AccessLog` |
| `Reports` | `Id`, `AccessLogId`, `AuthorKind` (Holder, Relation, Requester), `AuthorRef`, `Text`, `Status` (New, UnderReview, Upheld, Rejected), `Decision`, `CreatedAt`, `ClosedAt` | Index sur `Status` |
| `Notifications` et `Outbox` | `Notifications` : `Id`, `UserId`, `Kind`, `Payload` (sans coordonnées), `CreatedAt`, `ReadAt`. `Outbox` : `Id`, `Channel` (Email, Sms), `ToEnc`, `Template`, `Payload`, `Attempts`, `NextAttemptAt`, `SentAt` | Index sur `NextAttemptAt` pour le traitement |

Les noms et prénoms ne sont pas chiffrés : ils servent à identifier un profil et à instruire un signalement. Le code court d’un profil utilise un alphabet sans caractères ambigus (pas de 0, O, 1, I), généré par un générateur cryptographique.

La quinzième table, `PilotInvites` (`Id`, `CodeHash`, `CreatedBy`, `UsedByUserId`, `UsedAt`, `ExpiresAt`), conserve les codes d’invitation du pilote ; seule leur empreinte est stockée. Elle est décrite en section 11 et absente du tableau ci-dessus.

## 5. Authentification et autorisation

Il n’y a aucun mot de passe : on se connecte en prouvant qu’on possède son numéro par le mécanisme de la section 6, puis une session par cookie prend le relais.

**Session.**

- Authentification par cookie d’ASP.NET Core, avec une table `Users` maison, sans mots de passe.
- Cookie `HttpOnly`, `Secure`, `SameSite=Lax`, avec le préfixe `__Host-`.
- Durées : 30 jours glissants pour un titulaire (« se souvenir de cet appareil »), 12 heures pour un demandeur, 2 heures absolues pour le super administrateur.
- Une valeur `SecurityStamp` en base permet de couper toutes les sessions d’un utilisateur ; elle est vérifiée à chaque requête, avec un cache d’une minute.
- Un compte suspendu ou banni est refusé dès la requête suivante.

**Rôles.**

| Rôle | Comment on l’obtient | Contrôles |
| --- | --- | --- |
| Visiteur | Rien | Limitation de débit par adresse |
| Titulaire | Numéro vérifié, CGU acceptées | Session de 30 jours |
| Demandeur vérifié | Numéro vérifié et pièce d’identité approuvée dans `IdentityChecks` | Session de 12 heures, quotas de demandes |
| Agent d’organisation | Compte rattaché à une organisation (phase 2) | Second facteur obligatoire |
| Super administrateur | Défini dans la configuration au déploiement | Second facteur obligatoire, session de 2 heures, journal `AdminAuditLog` |

Un même utilisateur peut cumuler plusieurs rôles, par exemple titulaire et demandeur.

**Politiques d’autorisation.**

- Des politiques nommées (`RequireHolder`, `RequireVerifiedRequester`, `RequireSuperAdmin`) appliquées par convention aux dossiers de pages.
- Une autorisation sur la ressource : un titulaire ne lit et ne modifie que son propre profil et ses propres relations, vérifié par un gestionnaire dédié, jamais par un simple paramètre d’URL.
- Les pages par jeton (`/i/{jeton}`, `/p/{jeton}`) sont anonymes : le jeton d’invitation fait 256 bits, seule son empreinte est stockée, il expire après 7 jours et ne sert qu’une fois pour accepter.

**Second facteur.** Application d’authentification (TOTP, bibliothèque OtpNet), le secret étant stocké chiffré. L’enrôlement est obligatoire à la première connexion du super administrateur, avec des codes de secours imprimés. Une liste blanche d’adresses IP est possible en option.

## 6. Vérification des numéros

Le serveur reçoit un message WhatsApp contenant un code, et compare le numéro de l’expéditeur, garanti par WhatsApp, au numéro attendu : c’est la preuve de possession, sans SMS ni réponse sortante.

**Déroulé technique.**

1. La page crée une ligne `Verifications` avec l’empreinte du numéro attendu, un code de 8 caractères (alphabet sans ambiguïtés) dont seule l’empreinte est gardée, et une expiration à 30 minutes.
2. Elle affiche un bouton `https://wa.me/<numéro de l’app>?text=<message pré-rempli contenant le code>`.
3. La page interroge `/inscription/verifier/statut` toutes les 3 secondes, avec un délai maximal, et passe à l’étape suivante dès que le statut devient `Verified`.
4. `POST /webhooks/whatsapp` reçoit le message. Le serveur vérifie la signature `X-Hub-Signature-256` (HMAC-SHA256 du corps brut avec le secret de l’application Meta, comparaison à temps constant), extrait l’expéditeur, l’identifiant du message et le texte.
5. Le numéro de l’expéditeur est normalisé en E.164 (bibliothèque libphonenumber), puis converti en empreinte et recherché avec le code dans les vérifications en attente et non expirées.
6. En cas de correspondance, la vérification passe à `Verified` et l’effet dépend de son `Purpose` (tableau ci-dessous). L’identifiant du message, unique en base, rend le traitement idempotent.
7. Le point d’accès répond toujours `200` rapidement, y compris pour un message inconnu, pour éviter les rediffusions en rafale. Il n’envoie aucune réponse.

`GET /webhooks/whatsapp` répond à l’étape de vérification de Meta : si `hub.verify_token` correspond à la configuration, il renvoie `hub.challenge`.

| Usage (`Purpose`) | Effet quand la vérification réussit |
| --- | --- |
| `Register` | Le numéro de l’utilisateur est marqué vérifié, une session est ouverte sur la page en attente |
| `Login` | Une session est ouverte sur la page en attente |
| `Relation` | La relation passe à `Validated`, un `ConsentRecord` avec la preuve WhatsApp est créé, le titulaire est notifié dans l’application et par e-mail |
| `RequesterPhone` | Le numéro du demandeur est vérifié, première étape avant l’examen de sa pièce d’identité |

**Limites et cas d’erreur.**

| Cas | Comportement |
| --- | --- |
| Mauvais code depuis le bon numéro | Compteur d’essais incrémenté, la vérification échoue après 5 essais |
| Code correct depuis un autre numéro | Ignoré, journalisé sans le contenu du message |
| Vérification expirée | Rejetée ; la page propose de recommencer |
| Trop de demandes pour un même numéro | Plafond d’environ 5 vérifications par heure et par numéro, à calibrer, plus un plafond par adresse |
| Signature invalide ou corps trop gros | `401`, aucune donnée lue ; le corps est limité à 256 Ko |

**Repli SMS.** Derrière une interface `ISmsSender`, avec un fournisseur à choisir. Le serveur envoie un code à 6 chiffres valable 10 minutes que l’utilisateur saisit dans la page. Limite d’un SMS par numéro et par jour, plus un plafond mensuel global dans la configuration, avec une alerte à 80 %. Le repli s’active si le proche n’a pas WhatsApp, ou après trois essais infructueux.

**Prérequis Meta.** Un compte WhatsApp Business Platform avec vérification de l’entreprise, un numéro dédié enregistré sur l’API Cloud (pas sur l’application WhatsApp classique), une URL de webhook en HTTPS. Les corps de messages ne sont jamais écrits dans les journaux : seuls les identifiants le sont.

## 7. Règles d’accès aux contacts

Un seul service pur, sans accès à la base, décide si un contact est montré, relayé ou refusé ; c’est la traduction directe de la section 6 du cahier des charges, et la partie la plus testée du code.

```csharp
public enum DenyReason { IdentityRequired, AccountSuspended, InvalidRequest, QuotaExceeded, NoContact }

public abstract record AccessDecision
{
    public sealed record Deny(DenyReason Reason) : AccessDecision;
    public sealed record Relay(Guid RelationId) : AccessDecision;
    public sealed record RevealOne(Guid RelationId) : AccessDecision;
}

public interface IAccessDecisionService
{
    AccessDecision Decide(AccessContext context);
}
```

`AccessContext` contient le demandeur (statut, vérification d’identité), la demande (motif, déclaration sur l’honneur), les relations validées du profil par ordre de priorité, les contacts déjà montrés pour cette demande et l’état des quotas.

| Ordre | Condition | Décision |
| --- | --- | --- |
| 1 | Demandeur suspendu ou banni | `Deny(AccountSuspended)` |
| 2 | Identité non approuvée | `Deny(IdentityRequired)` |
| 3 | Motif vide ou déclaration non cochée | `Deny(InvalidRequest)` |
| 4 | Quota dépassé | `Deny(QuotaExceeded)` et alerte à la modération |
| 5 | Aucune relation validée | `Deny(NoContact)` |
| 6 | Prochaine relation par priorité en mode `Direct` | `RevealOne(relation)` |
| 7 | Prochaine relation en mode `Relay` | `Relay(relation)` |
| 8 | Demande du contact suivant | Mêmes règles 6 et 7 sur la relation suivante, à condition que le demandeur confirme l’absence de réponse, dans la limite de trois contacts par demande (à calibrer) |

**Quotas de départ** (à calibrer après le pilote) : 5 demandes par jour et par demandeur, 2 pour un compte de moins de 7 jours, 3 profils distincts par heure.

**Le seul chemin vers un numéro en clair** est `ContactRevealService`, qui enchaîne :

1. appeler `Decide` ;
2. écrire la ligne `AccessLog` dans une transaction, avant toute révélation : si l’écriture échoue, rien n’est montré ;
3. déchiffrer le numéro de la relation choisie ;
4. notifier le titulaire dans l’application et par e-mail, sans y mettre le numéro ni le nom de la relation ;
5. répondre avec `Cache-Control: no-store`, sans mettre le numéro dans une URL ni dans un journal technique.

Pour le mode `Relay`, la relation reçoit une notification dans son compte avec un résumé de la demande ; elle décide ensuite de rappeler ou non.

**Phase 2 (hors MVP).** Un agent d’organisation dont le titulaire a coché `AllowEmergencyDirect` obtient `RevealAll` sur les relations `Direct`. Le contréle de `Decide` est conçu pour accueillir cette décision sans toucher aux autres.

**Tests.** Un test unitaire par ligne du tableau, plus des tests de propriétés : jamais de révélation sans ligne de journal, jamais deux contacts en une seule demande sans confirmation.

## 8. Chiffrement, journal d’audit et protection des données

Les numéros et e-mails sont chiffrés par l’application avant d’arriver en base, et les journaux d’accès ne peuvent qu’être complétés, jamais modifiés.

| Donnée | Protection |
| --- | --- |
| Numéros et e-mails (`*Enc`) | AES-256-GCM via `AesGcm` du framework ; format : version, identifiant de clé, nonce de 12 octets, étiquette de 16 octets, texte chiffré ; l’identifiant de ligne et le nom de colonne servent de données authentifiées, ce qui empêche de copier un chiffré d’une ligne vers une autre |
| Recherche exacte (`*Hash`) | HMAC-SHA256 du numéro normalisé E.164 avec une clé distincte de celle du chiffrement |
| Codes de vérification et jetons | Seule l’empreinte est stockée (SHA-256 avec un poivre secret) |
| Secret TOTP | Chiffré comme les numéros |
| Pièces d’identité et selfies | Fichiers chiffrés sur un volume lui-même chiffré ; sorties uniquement par une page d’administration qui déchiffre en flux |
| Sauvegardes | Chiffrées avant de quitter le serveur |

**Gestion des clés.**

- Clés fournies par des secrets Docker ou des variables d’environnement, jamais dans le dépôt ni dans la base ; un coffre de clés managé viendra après le pilote.
- Un identifiant de clé dans chaque valeur chiffrée permet la rotation : les anciennes lignes restent lisibles, les nouvelles utilisent la clé courante, et une tâche réécrit les anciennes.
- Changer la clé des empreintes impose de recalculer toutes les empreintes : à prévoir comme opération exceptionnelle.
- Le masquage pour l’affichage (par exemple `+237 6•• ••• •12`) est produit par un service unique, jamais par les pages.

**Super administrateur (phase de lancement).** La page `/admin/coordonnees/{id}` déchiffre un numéro ou un e-mail pour le super administrateur. Elle exige un second facteur récent et un motif saisi, et écrit une ligne dans `AdminAuditLog` avant d’afficher quoi que ce soit. Le déblocage à deux personnes remplacera cet accès avant l’ouverture au public.

**Pièces d’identité.** Formats JPEG et PNG, 5 Mo au maximum, réencodés à l’envoi pour retirer les métadonnées. Suppression automatique à la date `RetainUntil`, valeur par défaut d’un an après la dernière activité, à valider avec le juriste.

**Journaux d’audit à écriture seule.**

- L’utilisateur de base de données de l’application n’a que les droits `INSERT` et `SELECT` sur `AccessLog` et `AdminAuditLog` ; les migrations utilisent un autre rôle.
- Chaîne d’empreintes : `RowHash = SHA-256(PrevHash || contenu canonique de la ligne)`. L’ajout se fait dans une transaction avec un verrou consultatif PostgreSQL pour garder l’ordre.
- Une tâche hebdomadaire vérifie toute la chaîne ; une autre envoie chaque jour la dernière empreinte à l’adresse du super administrateur, comme point d’ancrage hors de la base.
- La purge après 12 mois (durée à valider) passe par un rôle de maintenance dédié et enregistre un point de contrôle de la chaîne avant de supprimer.

**Droits des personnes.**

- Retrait d’une relation : `PhoneEnc` et `EmailEnc` sont mis à vide immédiatement ; les journaux ne gardent que des identifiants.
- Suppression de profil : suppression logique, puis purge définitive après 30 jours (délai à valider).
- Export des données d’un titulaire : fichier JSON généré à la demande, avec le contenu de son journal d’accès.

**Journaux techniques.** Une règle de déstructuration Serilog masque tout champ nommé comme un numéro ou un e-mail, et un test automatique vérifie qu’aucun numéro n’apparaît dans les sorties du journal.

## 9. Interface très responsive et performance

Le CSS est écrit pour un écran de 360 px d’abord, puis élargi par des media queries, et chaque page doit rester utilisable sans JavaScript, sur un téléphone d’entrée de gamme.

**Principes.**

- Mobile d’abord : base à 360 px, améliorations à partir de 600 px et 900 px. Sur grand écran, le contenu reste dans une colonne centrée de 640 px maximum, comme dans les maquettes ; seules les pages d’administration utilisent des tableaux plus larges.
- Balise `viewport` standard, sans bloquer le zoom ; les mises en page utilisent `flex`, `grid`, des unités `rem`, `clamp()` pour les tailles de texte, `100dvh` et les marges de zone sûre des téléphones.
- Les couleurs et espacements de la charte deviennent des variables CSS (`--lagune`, `--braise`, `--sable`, `--encre`, `--brume`).
- Zones tactiles d’au moins 44 px (52 px pour les boutons principaux), focus visible, `prefers-reduced-motion` respecté.
- Champs adaptés au mobile : `type="tel"`, `inputmode`, `autocomplete`, `enterkeyhint`.
- Polices : Figtree auto-hébergée en `woff2` limitée aux caractères latins, avec `font-display: swap` et repli `system-ui`. On abandonne l’appel à Google Fonts utilisé dans les maquettes.
- Images : icônes en SVG ; le QR est rendu côté serveur en SVG (bibliothèque QRCoder), donc aucun téléchargement d’image.
- JavaScript : moins de 20 Ko compressés au total, sans framework ; htmx en option. Sans JavaScript, la page d’attente WhatsApp offre un bouton « J’ai envoyé le message » qui recharge le statut.

**Objectifs de performance** (cibles à mesurer, pas des résultats) :

| Mesure | Cible |
| --- | --- |
| CSS | 20 Ko compressés au plus |
| JavaScript | 20 Ko compressés au plus |
| Première page (HTML, CSS, police) | 100 Ko transférés au plus |
| Affichage du plus gros élément (LCP) | 2,5 s ou moins, profil mobile lent de Lighthouse |
| Décalage de mise en page (CLS) | 0,1 ou moins |
| Score Lighthouse sur les pages clés | Performance 90 ou plus, Accessibilité 95 ou plus |

**Côté serveur.** Compression Brotli et gzip, fichiers statiques fingerprintés avec `Cache-Control: immutable`, HTTP/2 et HTTP/3 assurés par Caddy, aucune mise en cache des pages personnelles (`no-store` sur les pages avec contacts).

**Application installable (PWA).** Un fichier `manifest.webmanifest` (nom, icônes tirées du logo, `display: standalone`, `theme-color` Lagune) et un service worker minimal qui garde en cache la coque statique et une page « Pas de connexion ». Il ne met jamais en cache une page contenant des données personnelles.

**Impression de l’autocollant.** La page `/autocollant` a une feuille de style d’impression (`@page` de 80 × 50 mm, marges nulles) et propose le téléchargement du QR en SVG, avec une zone blanche autour du code.

**Matrice de test.** Écrans 360 × 640, 390 × 844, 768 × 1024 et 1280 × 800 ; Chrome et Samsung Internet sur Android, Safari sur iOS, Firefox ; processeur ralenti ×4 ; zoom du navigateur à 200 % ; accessibilité WCAG 2.2 niveau AA sur les parcours clés, y compris au lecteur d’écran.

## 10. Sécurité applicative, anti-abus, notifications et tâches de fond

La sécurité repose sur trois couches : des en-têtes et des limites qui ferment les attaques courantes, une détection qui rend les abus visibles, et des notifications qui ne contiennent jamais de coordonnées.

**En-têtes et navigateur.**

- HTTPS obligatoire avec HSTS ; redirection automatique depuis HTTP.
- Content-Security-Policy stricte : `default-src 'self'`, `script-src 'self'`, `frame-ancestors 'none'`, `base-uri 'self'`, `form-action 'self'`, sans script ni style en ligne.
- `X-Content-Type-Options: nosniff`, `Referrer-Policy: no-referrer` (les jetons sont dans les URL), `Permissions-Policy` réduite au minimum.
- Les pages `/p/{jeton}` et `/i/{jeton}` n’appellent aucune ressource tierce, envoient `X-Robots-Tag: noindex` et ne sont pas indexables.
- Jeton antifalsification sur tous les formulaires, validation côté serveur de toute entrée, requêtes paramétrées via EF Core, encodage de sortie par défaut de Razor, redirections limitées aux adresses locales.

**Limites de débit** (middleware `RateLimiter` d’ASP.NET Core ; valeurs de départ à calibrer).

| Point d’accès | Limite | Clé |
| --- | --- | --- |
| Création d’une vérification | 5 par heure | Empreinte du numéro |
| Création d’une vérification | 20 par heure | Adresse IP |
| `/p/{jeton}` et `/c/{code}` | 30 par minute | Adresse IP |
| Recherche par code sans résultat | 100 par jour, puis captcha | Adresse IP |
| Demandes d’accès | Quotas de la section 7 | Demandeur |
| `/webhooks/whatsapp` | 600 par minute, global | Point d’accès |
| Pages d’administration | 30 par minute | Utilisateur |

Derrière Caddy, l’application ne fait confiance qu’à l’en-tête de transfert envoyé par ce proxy pour connaître l’adresse réelle. Un service de captcha respectueux de la vie privée est à choisir ; il ne s’active qu’après les seuils ci-dessus.

**Énumération des profils.** Le code court a 8 caractères d’un alphabet de 32 signes (environ 40 bits) : il n’est acceptable que parce que les tentatives sont limitées et alertées. Les réponses « code introuvable » ont toutes le même message et le même temps de réponse approximatif.

**Détection d’abus.** Une tâche repère les motifs suspects : un demandeur qui consulte beaucoup de profils différents avec un motif identique, des rafales nocturnes, un compte neuf à fort volume. Elle crée un signalement automatique (auteur « Système ») et envoie une alerte au super administrateur.

**Chaîne d’approvisionnement et conteneur.** Mises à jour automatiques de dépendances, `dotnet list package --vulnerable` dans l’intégration continue, analyse de secrets dans le dépôt, image Docker minimale exécutée sans droits administrateur et en lecture seule, hors volumes de données.

**Notifications.**

- Dans l’application : table `Notifications`, pastille sur l’onglet Journal, liste lue ou non lue.
- Par e-mail : via la table `Outbox`, envoi par un service de fond, fournisseur transactionnel ou SMTP à choisir. Le message dit seulement qu’un accès a eu lieu et renvoie vers le journal ; il ne contient ni numéro, ni nom de relation.
- Reprises : trois essais espacés de 1, 5 puis 30 minutes, puis alerte. Jamais de SMS.
- Mode relais : notification dans le compte de la relation, gratuite.

**Tâches de fond** (`BackgroundService` ; un verrou consultatif PostgreSQL garantit qu’une tâche ne tourne qu’une fois si l’on passe à plusieurs instances).

| Tâche | Fréquence | Rôle |
| --- | --- | --- |
| Envoi de l’Outbox | Toutes les 15 secondes | E-mails en attente |
| Expiration | Toutes les 10 minutes | Vérifications et invitations expirées |
| Détection d’abus | Toutes les 15 minutes | Schémas suspects |
| Purge des pièces d’identité | Chaque jour | Fichiers arrivés à `RetainUntil` |
| Ancrage du journal | Chaque jour | Envoi de la dernière empreinte |
| Vérification de la chaîne | Chaque semaine | Contrôle de `AccessLog` et `AdminAuditLog` |
| Purge du journal | Chaque mois | Lignes de plus de 12 mois, avec point de contrôle |

## 11. Tests, intégration continue, déploiement et exploitation

Chaque modification passe par des tests automatiques avant d’atteindre un serveur, et l’exploitation du pilote tient dans un petit nombre de gestes documentés.

**Tests.**

| Niveau | Outils | Ce qui est couvert |
| --- | --- | --- |
| Unitaires | xUnit | Une vérification par ligne du tableau de décision (section 7), chiffrement (aller-retour, détection de modification, données authentifiées incorrectes), normalisation des numéros, générateur de codes, chaîne d’empreintes |
| Intégration | `WebApplicationFactory` et Testcontainers PostgreSQL | Inscription, webhook (signature valide et invalide, idempotence, mauvais expéditeur), invitation et validation, demande et révélation avec journal, droits entre titulaires, refus d’un `UPDATE` sur les journaux |
| Parcours complets | Playwright pour .NET | Parcours critiques à 360 × 640 et à 1280 × 800, le webhook WhatsApp étant simulé par une requête signée |
| Non-régression de sécurité | Tests d’intégration | En-têtes (CSP, `no-store`), absence de numéros dans les journaux techniques, réponses `429` aux dépassements de limite |
| Accessibilité | axe-core dans Playwright | Contrôles automatiques sur chaque page clé |

**Intégration continue (GitHub Actions).**

1. Restauration, compilation, analyseurs de code.
2. Tests unitaires et d’intégration, avec PostgreSQL en conteneur de service.
3. Contrôle des dépendances vulnérables et analyse de secrets.
4. Tests de parcours complets sur chaque demande de fusion vers la branche principale.
5. Construction de l’image Docker et publication dans un registre.
6. Déploiement automatique sur la recette depuis la branche principale ; déploiement en production après validation manuelle.

**Migrations.** Un exécutable de migration (`dotnet ef migrations bundle`) est lancé avec le rôle de migration avant la nouvelle version. Les migrations sont rétrocompatibles (ajouter d’abord, retirer plus tard) pour pouvoir revenir en arrière.

**Environnements.**

- Développement : Docker Compose local avec PostgreSQL et un simulateur de webhook WhatsApp.
- Recette : copie de la production avec le numéro de test fourni par Meta pour le développement (à confirmer).
- Production : serveur Linux avec Docker Compose (application, PostgreSQL, Caddy), volumes pour la base et les fichiers d’identité, secrets en fichiers, vérification de santé sur `/sante`. L’arrêt de quelques secondes lors d’un déploiement est accepté pour le pilote, avec une page de maintenance servie par Caddy.

**Interrupteurs de configuration.** `RegistrationOpen` (faux pendant le pilote : l’inscription exige un code d’invitation généré par le super administrateur, table `PilotInvites`), `SmsFallbackEnabled`, `RequesterSignupOpen`, `ReadOnlyMode` pour figer l’application en cas d’incident.

**Exploitation.**

- Journaux : Serilog en JSON sur la sortie standard, avec rotation des journaux Docker ; une plateforme de collecte pourra venir plus tard.
- Supervision : contrôle externe de `/sante` avec alerte par e-mail.
- Sauvegardes : sauvegarde de la base chaque nuit, chiffrée, copiée hors du serveur chez un autre prestataire ; 7 sauvegardes quotidiennes et 4 hebdomadaires ; les fichiers d’identité suivent la même règle ; test de restauration chaque mois.
- Objectifs du pilote, sans engagement contractuel : perte de données de 24 heures au plus, remise en service en quelques heures.
- Procédures écrites : fuite de données (notification et rotation des clés), compromission du compte du super administrateur, panne ou blocage du compte WhatsApp (bascule en mode SMS seul), restauration d’une sauvegarde.

## 12. Plan de réalisation et questions ouvertes

Le MVP se construit en sept jalons, chacun fermant sur un critère vérifiable ; les durées sont à estimer avec l’équipe qui développera, je n’en avance aucune.

1. **M0 — Cadrage et prérequis.** Compte WhatsApp Business Platform et vérification de l’entreprise chez Meta, nom de domaine `joignable.net`, serveur, avis juridique, choix des fournisseurs de SMS et d’e-mail. *Passage : le webhook reçoit un message de test.*
2. **M1 — Fondations.** Solution et projets, intégration continue, Docker Compose, PostgreSQL, mise en page et composants de la charte en CSS, authentification par cookie, chiffrement, journaux techniques. *Passage : déploiement sur la recette avec `/sante` et tests verts.*
3. **M2 — Vérification des numéros.** Webhook, table `Verifications`, inscription et connexion, repli SMS. *Passage : une personne s’inscrit de bout en bout depuis un vrai téléphone.*
4. **M3 — Profil et relations.** Profil, QR et code, ajout d’une relation, invitation et consentement du proche, validation par WhatsApp, autocollant imprimable. *Passage : une relation est validée de bout en bout.*
5. **M4 — Demande d’accès.** Vérification d’identité du demandeur et file de contrôle, service de décision, révélation, journal chaîné, notifications, journal du titulaire, signalement. *Passage : les écrans 5 à 8 fonctionnent sur le parcours complet.*
6. **M5 — Administration et durcissement.** Pages d’administration, limites de débit, politique CSP, détection d’abus, sauvegardes avec test de restauration, accessibilité et performance mesurées. *Passage : liste de contrôle de sécurité validée et budgets de la section 9 atteints.*
7. **M6 — Pilote fermé à Yaoundé.** Invitations, suivi, réglage des quotas. *Passage : les critères de la phase 1 du cahier des charges (validations fiables, aucun abus non détecté).*

**Questions techniques ouvertes.**

- [ ] Hébergeur et région du serveur : latence depuis Yaoundé, résidence des données, avis du juriste.
- [ ] Fournisseur de SMS pour le repli : couverture au Cameroun, coût, délivrabilité ; chercher un opérateur avec un palier gratuit si possible (ticket JOI-006).
- [x] Fournisseur d’e-mail : une boîte e-mail LWS en SMTP pour commencer, vu le faible nombre d’utilisateurs (ticket JOI-005).
- [ ] API Cloud de Meta en direct, ou via un partenaire.
- [ ] Qui développe et qui exploite : compétences .NET disponibles et temps de maintenance.
- [ ] Service de captcha.
- [ ] Stockage des pièces d’identité : disque chiffré ou stockage objet.
- [ ] Qui contrôle les identités à la main pendant le pilote, et avec quelle disponibilité.
- [x] Version exacte de .NET au démarrage : .NET 10 (LTS), paquets figés sur la ligne 10.x (ticket JOI-001).
