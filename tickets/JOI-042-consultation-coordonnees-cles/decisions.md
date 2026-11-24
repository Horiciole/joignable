# Décisions techniques

## Rien n’est déchiffré avant le motif et le journal

La page `/admin/coordonnees/{id}` n’affiche d’abord que l’identifiant, le statut et la date de création du compte, **sans même un numéro masqué** (le masquage demande de déchiffrer). Le déchiffrement n’a lieu qu’au `POST`, après la validation du motif et l’écriture de `ContactViewed` dans `AdminAuditLog` ; si l’écriture échoue, rien n’est affiché. Réponse `Cache-Control: no-store`.

## Second facteur de moins de 15 minutes pour toute la page

`[RequireRecentSecondFactor]` s’applique aussi à l’affichage du formulaire : on ne prépare pas une consultation avec une session validée il y a longtemps. Le code redemandé ramène ensuite sur la page.

## Motif : trois cas, plus une référence sans coordonnée

Réquisition judiciaire, signalement instruit, incident technique (cahier des charges §10), plus une référence libre de 10 à 500 caractères, refusée si elle ressemble à un numéro ou une adresse (le journal est en clair). Le journal garde `<cas> : <référence>`.

## Clés Data Protection chiffrées par le chiffreur des champs

Les clés ASP.NET Data Protection, en base, sont chiffrées par `IFieldEncryptor` (AES-256-GCM, identifiant de ligne nul, colonne `DataProtectionKey`). Pas de nouveau secret ni de certificat à gérer, et la rotation des clés de chiffrement s’applique aussi à elles.

*Écarté :* `ProtectKeysWithCertificate`. Un certificat de plus à créer, sauvegarder et renouveler, pour la même protection.

## Rotation : réécriture quotidienne par lots

`ReencryptionJob` (chaque jour, sous verrou) parcourt les comptes par lots de 200 et réécrit téléphone, e-mail et secret TOTP chiffrés avec une ancienne clé, puis les destinataires de l’Outbox en attente. L’empreinte de sécurité ne change pas : les sessions restent ouvertes.
