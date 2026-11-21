# Le domaine pur : l’exemple de la décision d’accès

La règle la plus sensible de Joignable — qui peut obtenir le numéro d’un proche — est écrite comme une **fonction pure** : elle reçoit tout ce dont elle a besoin en entrée et renvoie une décision, sans rien lire ni écrire ailleurs.

## Les trois pièces

### 1. L’entrée : `AccessContext`

[AccessContext.cs](../../../src/Joignable.Domain/Access/AccessContext.cs) est un record immuable qui rassemble **tous** les faits nécessaires à la décision :

| Fait | Propriété |
| --- | --- |
| statut du demandeur | `RequesterStatus` |
| identité approuvée ? | `IdentityApproved` |
| motif et explication | `Reason`, `ReasonText` |
| déclaration sur l’honneur | `OathAccepted` |
| quotas dépassés ? | `QuotaExceeded` |
| relations validées du profil | `ValidatedRelations` |
| contacts déjà montrés pour cette demande | `AlreadyShown` |
| confirmation que le précédent n’a pas répondu | `PreviousDidNotAnswer` |
| plafond par demande | `MaxContactsPerRequest` |

Il ne contient **aucune coordonnée** : les relations ne sont que des identifiants, une priorité et un mode (`RelationCandidate`). Le service de décision ne peut donc pas laisser fuir un numéro, puisqu’il n’en voit jamais.

Les propriétés indispensables sont `required` : impossible d’oublier un fait en construisant le contexte.

### 2. La règle : `AccessDecisionService`

[AccessDecisionService.cs](../../../src/Joignable.Domain/Access/AccessDecisionService.cs) traduit le tableau des [spécifications, section 7](../../specifications-techniques.md#7-règles-daccès-aux-contacts) : les règles sont évaluées **dans l’ordre**, la première qui s’applique gagne. Chaque bloc porte en commentaire le numéro de la ligne correspondante du tableau.

L’ordre a un sens : un compte suspendu est refusé comme tel même si son identité n’est pas vérifiée, pour ne pas lui suggérer de faire vérifier son identité. Les tests le vérifient (`Regle1_…` met à la fois `Suspended` et `IdentityApproved = false`).

### 3. La sortie : `AccessDecision`

[AccessDecision.cs](../../../src/Joignable.Domain/Access/AccessDecision.cs) est une hiérarchie fermée (voir [pattern matching](../01-csharp/04-pattern-matching.md)) : `Deny(raison)`, `Relay(relation)` ou `RevealOne(relation)`. Le type lui-même garantit qu’**une décision ne désigne jamais plus d’un contact**.

## Pourquoi « pur » ?

Une fonction pure :

- donne toujours le même résultat pour la même entrée ;
- n’a pas d’effet de bord (pas d’écriture en base, pas d’envoi, pas de journal) ;
- ne dépend de rien de caché (pas d’heure système, pas de configuration lue en douce, pas de base).

Conséquences :

| Avantage | Pour Joignable |
| --- | --- |
| **Testable de façon exhaustive** | un test par ligne du tableau, plus des propriétés générales, exécutés en quelques millisecondes ([AccessDecisionServiceTests.cs](../../../tests/Joignable.Domain.Tests/Access/AccessDecisionServiceTests.cs)) |
| **Relisible par un non-développeur** | le juriste ou le porteur du projet peut comparer le code au cahier des charges |
| **Déterministe** | en cas de signalement, on peut rejouer une décision à partir des faits journalisés |
| **Sûr par construction** | aucune coordonnée en entrée, une seule relation en sortie |

## Qui construit le contexte ? Qui exécute la décision ?

Le domaine décide ; il ne fait rien. Le travail autour est fait par un **service applicatif** (dans Application, jalon M4), qui suit le schéma « charger, décider, agir » :

```text
ContactRevealService (Application)
  1. charge depuis la base : demandeur, identité, relations validées, contacts déjà montrés
  2. calcule les quotas avec QuotaPolicy.WouldExceed(usage, limites, clock.UtcNow, …)
  3. construit un AccessContext
  4. decision = accessDecisionService.Decide(context)            ← domaine pur
  5. selon la décision :
       Deny       → enregistrer la demande refusée, alerter si quota
       Relay      → journaliser, notifier la relation
       RevealOne  → journaliser dans une transaction, PUIS déchiffrer, notifier le titulaire
```

C’est le motif « cœur fonctionnel, coquille impérative » (*functional core, imperative shell*) : la logique délicate est pure et testée à fond, les effets de bord sont regroupés à la périphérie, dans un code simple et linéaire.

[QuotaPolicy.cs](../../../src/Joignable.Domain/Access/QuotaPolicy.cs) suit le même modèle : il reçoit la consommation (`QuotaUsage`), les limites (`QuotaLimits`) et **l’heure courante en paramètre**, et renvoie un booléen. Il ne compte rien lui-même en base.

## Faire évoluer une règle

1. Mettre à jour le cahier des charges ou les spécifications (la règle doit d’abord exister sur papier).
2. Écrire le test qui décrit le nouveau comportement, à partir de `ValidContext()` avec `with`.
3. Modifier `AccessDecisionService` en respectant l’ordre des règles, avec un commentaire qui renvoie au tableau.
4. Si un nouveau fait est nécessaire, l’ajouter à `AccessContext` (en `required` s’il n’a pas de valeur par défaut évidente) ; le compilateur signalera alors tous les endroits qui construisent un contexte.
5. Si une nouvelle issue est nécessaire (la phase 2 prévoit `RevealAll` pour les organisations d’urgence), ajouter un cas à `AccessDecision` et traiter ce cas partout où l’on fait un `switch` sur la décision.

La même approche est recommandée pour toute nouvelle règle métier non triviale : un contexte immuable en entrée, un résultat typé en sortie, aucun accès externe.
