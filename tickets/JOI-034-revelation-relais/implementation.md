# Implémentation

## Ce qui a été fait

- `AccessService` (seul chemin vers un numéro de proche en clair) : dans une transaction, ligne `AccessLog` (`RevealOne`, `RevealNext` ou `Relay`, empreintes de l’adresse et de l’appareil), notification du titulaire, notification du proche en relais ; **puis seulement** le déchiffrement.
- Écran 8 dans la réponse au formulaire (`no-store`, numéro jamais dans une URL) : nom, lien, numéro, « Appeler » (`tel:`), « Écrire sur WhatsApp ».
- « Pas de réponse ? Voir le contact suivant » : case de confirmation obligatoire, trois contacts au plus par demande.
- Relais : « Demande transmise » ; le proche voit `/relais/{demande}` (nom vérifié et numéro du demandeur, motif) et décide de rappeler.

## Comment c’est vérifié

- `tests/Joignable.Web.IntegrationTests/AccessTests.cs` : `Revelation_JournalAvantNumero_NotificationEtEmail_ContactSuivantSurConfirmation` (une ligne par contact montré, **pas de second contact sans confirmation**, chaîne intacte), `JournalImpossibleAEcrire_RienNEstMontre` (journal en panne → erreur, aucun numéro dans la réponse), `Relais_DemandeTransmiseAuCompteDuProche`, `ProcheRetire_NApparaitPlusDansAucuneDecision`.
- Tests unitaires du service de décision (une règle par ligne du tableau) : `tests/Joignable.Domain.Tests/Access`.
