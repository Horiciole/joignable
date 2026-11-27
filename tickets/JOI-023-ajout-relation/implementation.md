# Implémentation

## Ce qui a été fait

- `Domain/Relations/Relation.cs` : nom, prénom, numéro chiffré et empreinte, e-mail chiffré facultatif, lien (`RelationKind`), priorité, mode, statut, jeton d’invitation (empreinte) et expiration à 7 jours. Table `Relations` : unicité `(ProfileId, PhoneHash)` filtrée, jeton unique, jeton de concurrence `xmin`.
- `Application/Relations/Relations.cs` : `RelationContacts` (chiffrement), `RelationService.AddAsync` (refus de son propre numéro, des doublons, plus de 10 proches ; position « en premier / en deuxième / ensuite », renumérotation), `ResendInviteAsync`.
- `/proches/ajouter` (écran 3) puis `/proches/{id}/invitation` : bouton `wa.me` **vers le numéro du proche, ouvert sur le WhatsApp du titulaire**, message « Bonjour, c’est {prénom}… {lien} » ; le jeton n’est montré qu’une fois (TempData), « Créer un nouveau lien » sinon.
- `ExpirationJob` ferme les liens expirés.

## Comment c’est vérifié

- `tests/Joignable.Web.IntegrationTests/RelationsTests.cs` : `Invitation_MessageAvecSeulementPrenomDuTitulaireEtLien` (ni nom ni numéro du proche, ni nom du titulaire), `Ajout_RefuseSonPropreNumeroEtLesDoublons`, `Invitation_ExpireApresSeptJours`.
