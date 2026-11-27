# Implémentation

## Ce qui a été fait

- `/proches` (liste) et `/proches/{id}` : lien, ordre (liste déroulante 1..n), renvoi de l’invitation, retrait.
- Priorités recalculées sans trou ni doublon à chaque ajout, déplacement ou retrait.
- Retrait par le proche : avec son lien d’invitation (gardé après validation, sans expiration, seulement pour se retirer ou changer de mode avec une nouvelle preuve WhatsApp), ou depuis son compte (`/reglages`, « Je suis le contact de »).
- Retrait : `Withdrawn`, numéro, empreinte et e-mail effacés tout de suite, priorité remise à zéro.

## Comment c’est vérifié

- `tests/Joignable.Web.IntegrationTests/RelationsTests.cs` : `Priorites_SansTrouNiDoublon`, `ProcheValide_PeutSeRetirerAvecSonLien`, `ProcheDUnAutreTitulaire_Introuvable`.
- Absence dans les décisions d’accès après retrait : `AccessTests.ProcheRetire_NApparaitPlusDansAucuneDecision` (JOI-033/034).
