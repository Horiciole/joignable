# Implémentation

## Ce qui a été fait

- `src/Joignable.Application/Invites/PilotInviteCode.cs` : codes de 12 signes (alphabet sans 0, O, 1, I, environ 60 bits), affichés par groupes de 4 (`ABCD-EFGH-JKMN`) ; la saisie est normalisée (majuscules, sans espaces ni tirets).
- `src/Joignable.Application/Invites/PilotInviteService.cs` :
  - `CreateBatchAsync` : lot de 1 à 500 codes, expiration configurable ; renvoie les codes en clair une seule fois, n’enregistre que leur empreinte (`ISecretHasher`).
  - `IsValidAsync` : contrôle avant l’inscription.
  - `TryConsumeAsync` : consommation atomique.
- `IPilotInviteRepository.TryConsumeAsync` (Infrastructure) : une seule instruction `UPDATE "PilotInvites" SET "UsedAt", "UsedByUserId" WHERE "CodeHash" = … AND "UsedAt" IS NULL AND "ExpiresAt" > now` ; un seul appel concurrent obtient une ligne modifiée. `FindByCodeAsync` est en lecture seule (non suivie) pour ne pas masquer cette mise à jour.
- `src/Joignable.Web/Commands/AdminCommands.cs` et `Program.cs` : commande d’administration exécutée par le même binaire, avec la configuration et les secrets de l’application, puis arrêt :

  ```bash
  # développement
  dotnet run --project src/Joignable.Web -- invitations creer --nombre 20 --jours 30
  # serveur
  docker compose run --rm app invitations creer --nombre 20 --jours 30
  ```

  Les codes sortent sur la sortie standard uniquement, jamais dans les journaux.

## Comment c’est vérifié

- `PilotInviteTests.Code_NeSertQuUneFois_MemeAvecDeuxInscriptionsSimultanees` : quatre consommations parallèles du même code par deux comptes, une seule réussit.
- `PilotInviteTests` : saisie en minuscules avec espaces acceptée, code inconnu refusé, commande qui crée le nombre demandé de codes valides, arguments invalides refusés avec l’usage.
