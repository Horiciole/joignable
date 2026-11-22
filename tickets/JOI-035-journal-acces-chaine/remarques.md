# Remarques

- La chaîne détecte une modification, pas la suppression des dernières lignes par un superutilisateur : JOI-044 doit conserver hors base la dernière empreinte vérifiée (ancre) pour la repérer.
- Le verrou consultatif sérialise les ajouts d’un même journal : sans effet au volume du pilote, à surveiller au-delà.
- Les identifiants d’`AccessLog` ne sont pas forcément contigus (une transaction annulée consomme une valeur) : la vérification suit l’ordre, pas la contiguïté.
