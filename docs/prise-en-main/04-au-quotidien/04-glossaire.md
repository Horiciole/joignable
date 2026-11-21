# Glossaire

## Métier

Les termes du code sont en anglais ; voici leur correspondance avec le vocabulaire du [cahier des charges](../../cahier-des-charges.md).

| Code | Français | Sens |
| --- | --- | --- |
| `Holder` | titulaire | personne qui crée son profil et déclare ses proches |
| `Relation` | relation, proche | personne déclarée par un titulaire, qui consent et prouve son numéro |
| `Requester` | demandeur | personne identifiée qui cherche à joindre les proches d’un titulaire |
| `OrgAgent` | agent d’organisation | phase 2 : secours, hôpitaux |
| `SuperAdmin` | super administrateur | modération, vérification des identités |
| `Profile` | profil | fiche publique minimale d’un titulaire, accessible par jeton ou code |
| `PublicToken` | jeton public | identifiant aléatoire de 128 bits dans l’URL `/p/{jeton}` (QR) |
| `ShortCode` | code court | 8 caractères à saisir à la main, `/c/{code}` |
| `Priority` | priorité | ordre dans lequel les relations sont proposées |
| `RelationMode.Direct` | mode direct | le numéro peut être montré au demandeur |
| `RelationMode.Relay` | mode relais | le numéro n’est jamais montré ; la relation est prévenue et rappelle si elle le souhaite |
| `AccessReason` | motif | raison de la demande : injoignable, médical, accident, autre |
| `Oath` | déclaration sur l’honneur | case à cocher engageant le demandeur |
| `RevealOne` | révélation | un numéro montré au demandeur |
| `AccessLog` | journal d’accès | trace de chaque révélation ou relais, visible du titulaire |
| `Verification` | vérification | preuve de possession d’un numéro (message WhatsApp entrant ou code SMS) |
| `IdentityCheck` | vérification d’identité | contrôle de la pièce d’identité d’un demandeur |
| `Report` | signalement | plainte pour abus, instruite par le super administrateur |
| `PilotInvite` | code d’invitation | condition d’inscription pendant le pilote |

## Technique

| Terme | Anglais | Sens |
| --- | --- | --- |
| analyseur | analyzer | outil qui examine le code à la compilation et émet des avertissements (`CAxxxx`, `IDExxxx`) |
| assembly | assembly | résultat compilé d’un projet (`.dll`) |
| attribut | attribute | métadonnée entre crochets sur un élément de code : `[Fact]` |
| chaîne d’empreintes | hash chain | chaque ligne d’un journal contient l’empreinte de la précédente ; toute modification est détectable |
| chiffrement authentifié | authenticated encryption | chiffrement qui détecte aussi toute modification (AES-GCM) |
| conteneur d’injection | DI container | composant qui construit les objets et leurs dépendances |
| contexte (EF) | `DbContext` | session avec la base de données |
| CSP | Content Security Policy | en-tête qui dit au navigateur quelles ressources il peut charger |
| CSRF | cross-site request forgery | attaque où un site tiers fait soumettre un formulaire ; contrée par le jeton antifalsification |
| durée de vie | lifetime | singleton, scoped ou transient (injection de dépendances) |
| E.164 | E.164 | format international normalisé d’un numéro : `+237690000012` |
| empreinte | hash | valeur dérivée non réversible d’une donnée |
| fixture | fixture | objet partagé entre tests (application démarrée, base) |
| gestionnaire de page | page handler | méthode `OnGet`, `OnPost`… d’un `PageModel` |
| HMAC | HMAC | empreinte avec clé secrète |
| hôte | host | ce qui héberge l’application : configuration, services, serveur, journaux |
| idempotent | idempotent | qu’on peut répéter sans changer le résultat (traiter deux fois le même message) |
| jeton antifalsification | antiforgery token | valeur cachée dans chaque formulaire, vérifiée au POST |
| middleware | middleware | maillon du pipeline HTTP |
| migration | migration | classe qui fait évoluer le schéma de la base |
| modèle de page | page model | classe `PageModel` associée à une page Razor |
| nonce | nonce | valeur aléatoire à usage unique utilisée par le chiffrement |
| options | options pattern | classe fortement typée liée à une section de configuration |
| outbox | outbox | table d’envois en attente, traitée par une tâche de fond |
| point de terminaison | endpoint | ce qui répond à une URL (une page, `/sante`) |
| poivre | pepper | secret global ajouté au calcul d’une empreinte |
| PRG | Post/Redirect/Get | redirection après un POST réussi |
| record | record | type de données immuable comparé par valeur |
| revendication | claim | information sur l’utilisateur portée par sa session |
| rotation des clés | key rotation | remplacement progressif d’une clé de chiffrement |
| sans état | stateless | le serveur ne garde rien en mémoire entre deux requêtes |
| scope | scope | portée d’injection, une par requête HTTP |
| tag helper | tag helper | attribut `asp-*` transformé par le serveur dans une vue Razor |
| verrou consultatif | advisory lock | verrou applicatif PostgreSQL, utilisé pour sérialiser des opérations |
| vue partielle | partial view | morceau de vue réutilisable, `_Nom.cshtml` |
