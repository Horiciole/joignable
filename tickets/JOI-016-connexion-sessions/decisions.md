# Décisions techniques

## La vérification est liée au navigateur qui l’a demandée

Après `/connexion`, un cookie chiffré et signé (`__Host-joignable-verif`, protection des données, 30 minutes) garde l’identifiant de la vérification et le code à afficher. Seul ce navigateur peut ouvrir la session une fois le message reçu : connaître le numéro de quelqu’un ne suffit pas.

*Écarté :* identifiant de vérification dans l’URL de la page d’attente. Quiconque obtient l’URL (historique, capture d’écran) pourrait ouvrir la session.

## Une vérification réussie ne sert qu’une fois (`ConsumedAt`)

Nouvelle colonne `Verifications.ConsumedAt` : la session s’ouvre au plus une fois par vérification, et au plus 10 minutes après la réception du message. Un cookie copié avant la connexion ne permet pas d’en ouvrir une seconde.

## Même parcours avec ou sans compte

La vérification est créée même si le numéro n’a pas de compte (`SubjectId` nul) : rien ne distingue les deux cas avant la preuve de possession. « Aucun compte n’est associé à ce numéro » ne s’affiche qu’à la personne qui vient de prouver qu’elle possède ce numéro.

## Avec plusieurs rôles, la durée la plus stricte l’emporte

Super administrateur (2 h), puis demandeur (12 h), puis titulaire (30 jours glissants). Un compte sans rôle reçoit 12 h. Un titulaire devenu demandeur a donc des sessions de 12 h : c’est le prix de la vérification d’identité qui va avec le rôle de demandeur.

*Écarté :* une session par rôle, ou une élévation de session au moment d’une demande d’accès. Plus confortable, mais plus complexe ; à revoir si les titulaires-demandeurs s’en plaignent pendant le pilote.

## Durée absolue par `AllowRefresh = false`

Pour les durées fixes, la session est créée avec `ExpiresUtc` et `AllowRefresh = false` : le gestionnaire de cookies ne la prolonge jamais. Un événement `OnCheckSlidingExpiration` a été essayé puis retiré : il faisait double emploi.

## Cache d’une minute, vidé tout de suite par l’instance qui agit

`SessionValidator` garde une minute en mémoire l’empreinte de sécurité et le statut du compte (spécifications §5). `UserSessions` (déconnexion de tous les appareils, changement de statut) vide l’entrée aussitôt (`IUserSessionInvalidator`) : l’effet est immédiat sur l’instance qui agit, et d’au plus une minute sur une autre.

## Encodage HTML : lettres accentuées laissées telles quelles

`AddWebEncoders` avec `UnicodeRanges.All` : Razor écrivait « re&#xE7;u ». Les caractères dangereux en HTML restent encodés. Pages plus légères et lisibles, sans changement pour la sécurité.
