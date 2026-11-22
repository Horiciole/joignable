# Décisions techniques

## À trancher

Priorité donnée à un opérateur qui propose un palier gratuit ou des crédits d’essai, puisque le volume du pilote sera faible.

Pistes à étudier (aucune n’est vérifiée à ce stade) :

- les API SMS des opérateurs camerounais eux-mêmes (Orange, MTN), souvent proposées aux développeurs avec un forfait de départ ;
- des agrégateurs africains présents au Cameroun ;
- des agrégateurs internationaux (crédits d’essai, mais coût par SMS souvent plus élevé vers le Cameroun).

En attendant : `SmsFallbackEnabled=false`, `NullSmsSender` reste branché, et la vérification passe uniquement par WhatsApp.
