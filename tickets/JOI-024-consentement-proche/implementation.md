# Implémentation

## Ce qui a été fait

- `/i/{jeton}` (écran 5, `Pages/Invitation/Index`) : qui invite, ce qui est gardé, qui peut le voir, choix du mode (direct ; relais seulement si un compte existe à ce numéro), consentement, refus.
- Acceptation : `RelationService.StartAcceptanceAsync` mémorise le mode et ouvre une vérification `Relation` **attendue depuis le numéro déclaré** ; page d’attente `/invitation/verifier`.
- `RelationVerificationEffect` (à la réception du message) : statut `Validated`, `ValidatedVia`, `ConsentRecord` (document `RelationConsent`, preuve WhatsApp ou SMS), notification au titulaire dans l’application et par e-mail (Outbox).
- Refus : statut `Refused`, coordonnées et empreinte effacées.
- Table `Notifications` et `NotificationService` (préparés ici, complétés par JOI-036) ; e-mail générique sans nom ni numéro.

## Comment c’est vérifié

- `tests/Joignable.Web.IntegrationTests/RelationsTests.cs` `Proche_ValideDepuisSonNumero_PasDepuisCeluiDuTitulaire` : **le bon code envoyé depuis le numéro du titulaire est ignoré** ; depuis celui du proche, validation, consentement, notification et e-mail en file.
- `Refus_EffaceLesCoordonnees`, `ModeRelais_ExigeUnCompteAuNumeroDuProche`.
