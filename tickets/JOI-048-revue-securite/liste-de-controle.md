# Liste de contrôle de sécurité (avant le pilote)

Revue faite sur le code de la branche, le 28 novembre 2026. ✅ vérifié (avec la preuve) · ⚠️ accepté avec réserve · ⏳ à faire hors code.

| # | Point | État | Preuve ou décision |
| --- | --- | --- | --- |
| 1 | En-têtes : CSP stricte sans `unsafe-inline`, `nosniff`, `frame-ancestors 'none'`, `Referrer-Policy: no-referrer`, `Permissions-Policy` (caméra seulement sur la page d’identité) | ✅ | `FoundationTests.Accueil_EnvoieLesEnTetesDeSecurite`, `AccessTests.DevenirDemandeur_…` ; aucune balise `style=""` ni `<script>` en ligne dans les pages (recherche dans `Pages/`) |
| 2 | HTTPS et HSTS | ✅ | `UseHsts` hors développement, Caddy (HTTPS automatique) |
| 3 | `no-store` sur les pages sensibles (jetons, révélation, export, pièces, relais) | ✅ | `SecurityReviewTests.ParcoursComplet_…`, `AccessTests.Revelation_…`, `RelationsTests.PagesPubliques_…` |
| 4 | Cookies : `__Host-`, `Secure`, `HttpOnly`, `SameSite=Lax` ; cookie de vérification chiffré et à durée limitée | ✅ | `SecurityReviewTests.ParcoursComplet_…`, `LoginTests.VerificationReussie_NeSertQuUneFois` |
| 5 | Sessions : durée par rôle, empreinte de sécurité, suspension immédiate, déconnexion partout | ✅ | `LoginTests` (expiration par rôle, suspension, coupure) |
| 6 | Autorisation sur les ressources : un titulaire ne voit jamais les données d’un autre | ✅ | identifiant de session seulement (`ClaimsExtensions.Id`) ; `RelationsTests.ProcheDUnAutreTitulaire_Introuvable`, `AccessTests.Relais_…` (404 pour un autre compte), `SecurityReviewTests.PagesPrivees_…`, `PagesDuTitulaire_RefuseesAUnDemandeurSansProfil` |
| 7 | Administration : second facteur, non rejouable, verrouillage, 2 h absolues, second facteur récent pour les actions sensibles, liste blanche facultative | ✅ | `AdminTests` |
| 8 | Énumération : jeton de 128 bits, code de 8 signes, réponses « introuvable » identiques, limites, captcha | ✅ | `RelationsTests.PagesPubliques_JetonRevoqueOuSupprimeCommeInconnu`, `HardeningTests` |
| 9 | Limites de débit du tableau §10 (`429`) | ✅ | `HardeningTests`, `LoginTests`, `AdminTests`, `WhatsAppWebhookTests` |
| 10 | Webhook : signature HMAC à temps constant, 256 Ko, idempotence | ✅ | `WhatsAppWebhookTests` |
| 11 | Téléversements : 5 Mo, type réel contrôlé, réencodage sans métadonnées, fichiers chiffrés, jamais servis directement | ✅ | `AccessTests.DevenirDemandeur_…`, `PieceDIdentite_TexteDeguiseEnImageRefuse` |
| 12 | Chiffrement des coordonnées (AES-GCM, données authentifiées), empreintes pour la recherche, rotation | ✅ | `DataModelTests.PhoneEnc_CopieDUneLigneALAutre_NeSeDechiffrePas`, `AdminTests.Rotation_…` |
| 13 | Clés Data Protection chiffrées au repos | ✅ | `AdminTests.ClesDeProtectionDesDonnees_ChiffreesEnBase` |
| 14 | Journaux à ajout seul, chaînés, vérifiés chaque semaine, purgés par un rôle dédié | ✅ | `AuditLogTests`, `HardeningTests.LigneModifieeALaMain_…`, `Purge_…` |
| 15 | Aucun numéro ni e-mail dans le journal technique | ✅ | **`SecurityReviewTests.ParcoursComplet_AucunNumeroNiEmailDansLeJournalTechnique`** (inscription, proche, demande, révélation), masquage Serilog (`LogMaskingTests`) |
| 16 | Seul chemin vers un numéro en clair : journal d’abord | ✅ | `AccessTests.JournalImpossibleAEcrire_RienNEstMontre` ; consultation administrateur : `AdminTests.Coordonnees_…` |
| 17 | Secrets : jamais dans le dépôt, fichiers Docker, `gitleaks` en CI | ✅ | `deploy/secrets/README.md`, `.gitignore`, job `secrets` de la CI |
| 18 | Dépendances : `dotnet list package --vulnerable` en CI ; ImageSharp 3.1 écartée (vulnérabilités), 4.1.4 retenue | ✅ | job `build-test` ; aucun paquet vulnérable au 28/11/2026 |
| 19 | Image Docker : utilisateur sans droits, système de fichiers en lecture seule, `no-new-privileges`, aucune capacité | ✅ | `Dockerfile`, `compose.yaml` (`read_only`, `cap_drop: [ALL]`) ; seuls `/tmp` et le volume des pièces sont inscriptibles |
| 20 | Base : rôle de l’application sans droit de modifier le schéma ni les journaux ; migrations par un rôle à part | ✅ | `deploy/postgres/init/01-roles.sh`, `AuditLogTests.RoleDeLApplication_NePeutNiModifierNiSupprimer` |
| 21 | Pages de développement (`/dev/*`) et fournisseurs simulés absents en production | ✅ | `FoundationTests.PagesDeDeveloppement_InvisiblesHorsDeveloppement` ; `Sms:Provider=Simulated` refusé au démarrage en production |
| 22 | Mode lecture seule pour les incidents | ✅ | `HardeningTests.LectureSeule_…` |
| 23 | Accès du super administrateur aux coordonnées en clair | ⚠️ | exception du lancement, annoncée dans les CGU, journalisée avec motif ; à remplacer par un déblocage à deux personnes avant l’ouverture au public |
| 24 | Captcha réel | ⚠️ | prestataire à choisir ; sans lui, le seuil bloque la recherche par code pour la journée |
| 25 | Test d’intrusion externe | ⏳ | recommandé avant l’ouverture au public (hors pilote) |
| 26 | Durées de conservation et textes juridiques | ⏳ | à valider avec le juriste (JOI-007) |
