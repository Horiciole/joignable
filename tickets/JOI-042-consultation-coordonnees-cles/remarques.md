# Remarques

- Les clés Data Protection créées avant ce ticket restent en clair jusqu’à leur expiration (90 jours) ; les nouvelles sont chiffrées. Pour forcer : supprimer les lignes de `DataProtectionKeys` (déconnecte tout le monde).
- Ne jamais retirer une ancienne clé de `Crypto:EncryptionKeys` avant que `ReencryptionJob` ait tourné (journal « Rechiffrement : … ») : les clés Data Protection et les valeurs anciennes ne se liraient plus.
- Les coordonnées des proches (`Relations`, JOI-023) devront être ajoutées à la page et à la tâche de rechiffrement. Les pages de modération (JOI-031, JOI-041) n’afficheront que des coordonnées masquées par `IContactMasker`, avec un lien vers cette page.
- Le déblocage à deux personnes remplacera cet accès avant l’ouverture au public (hors MVP).
