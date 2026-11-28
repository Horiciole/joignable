# Implémentation

## Ce qui a été fait

- Limites du tableau §10, toutes en place et testées (réponse `429`) : création de vérification (5 par heure et par numéro, réglable par `Verification:MaxPerPhonePerHour` ; 20 par heure et par adresse), `/p` et `/c` (30 par minute et par adresse), demandes (quotas de `QuotaPolicy`), webhook (600 par minute), administration (30 par minute et par utilisateur).
- Captcha (`Web/Security/AntiAbuse.cs`, `CaptchaGate`) : au-delà de 100 codes introuvables par jour et par adresse (`Captcha:NotFoundThreshold`), la page `/c` l’exige. Prestataire à choisir ; `Captcha:Provider` = `Simulated` en développement (case « Je ne suis pas un robot »), `None` en production : au-delà du seuil, plus de recherche par code ce jour-là.
- `AbuseDetectionJob` (15 minutes) : même motif sur 4 profils ou plus en 24 h, 3 demandes ou plus la nuit (0 h – 5 h, heure du Cameroun), compte de moins de 7 jours avec 8 recherches ou plus en 24 h → signalement « Système » (un seul ouvert par demandeur, `Reports.SubjectUserId`) et notification aux super administrateurs.
- `ReadOnlyModeMiddleware` : `Features:ReadOnlyMode` refuse toute écriture (`503`, page claire, `Retry-After`) ; lecture, santé et déconnexion restent possibles ; le webhook répond `503` pour que Meta renvoie plus tard.

## Comment c’est vérifié

- `tests/Joignable.Web.IntegrationTests/HardeningTests.cs` : `PagesPubliques_TrenteRequetesParMinute`, `Webhook_SixCentsRequetesParMinute`, `CodesIntrouvables_CaptchaAuDelaDuSeuil`, les trois règles de détection (dont l’absence de doublon), `LectureSeule_EcrituresRefuseesLectureEtSantePossibles`.
- Autres limites : `LoginTests.CreationDeVerifications_LimiteeParAdresse`, `WhatsAppWebhookTests.PlafondParNumero_CinqVerificationsParHeure`, `AdminTests.PagesDAdministration_TrenteRequetesParMinute`, `AccessTests.Demande_ChaqueIssueASonMessage` (quota).
