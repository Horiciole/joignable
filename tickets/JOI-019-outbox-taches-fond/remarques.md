# Remarques

- L’« alerte » d’abandon est pour l’instant une ligne de journal au niveau Erreur (`ALERTE Outbox`) : la supervision (JOI-046) doit la remonter. Pas d’e-mail d’alerte, qui passerait par le même serveur en panne.
- Expiration : seules les vérifications existent aujourd’hui. Les invitations de proches (JOI-023) ajouteront leur requête à `ExpirationJob` ; les codes du pilote n’ont pas de statut, leur date d’expiration suffit.
- Le canal `Sms` de l’Outbox est prévu par le modèle mais refusé par l’envoi : les notifications ne passent jamais par SMS ; le repli SMS de vérification (JOI-018) enverra directement, sans file.
- Le quota compte les envois de la dernière heure glissante, toutes instances confondues (requête en base).
