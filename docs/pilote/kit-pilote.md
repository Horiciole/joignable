# Kit du pilote fermé à Yaoundé (JOI-050)

## 1. Avant le lancement

- [ ] Validation juridique des textes (JOI-007) et publication des versions définitives (`src/Joignable.Web/Legal/`).
- [ ] Serveur, domaine et HTTPS (JOI-004) ; déploiement continu configuré (JOI-045).
- [ ] Compte WhatsApp Business vérifié et webhook inscrit (JOI-003, JOI-012).
- [ ] Boîte d’envoi LWS, SPF, DKIM, DMARC ; `email tester` vers Gmail et Outlook (JOI-005).
- [ ] Fournisseur SMS choisi et plafond mensuel réglé (JOI-006, JOI-018).
- [ ] Super administrateur et secours désignés, second facteur activé, codes de secours imprimés (JOI-040).
- [ ] Sauvegarde hors du serveur et restauration testée (JOI-046) ; supervision de `/sante` active.
- [ ] Revue de sécurité relue (JOI-048).

## 2. Choix de la communauté

Critères : 50 à 200 personnes, un relais local de confiance, des familles joignables sur WhatsApp. Pistes : une association de quartier, une promotion d’université, une entreprise partenaire.

## 3. Invitations

```bash
sudo docker compose run --rm app invitations creer --nombre 50 --jours 30
```

Distribuer un code par personne, en main propre ou par message individuel. Garder la liste des codes distribués hors de l’application.

### Message de lancement (à envoyer sur WhatsApp)

> Bonjour ! Tu fais partie des premières personnes à tester **Joignable** à Yaoundé.
> Le principe : si un jour tu es injoignable ou en détresse, une personne identifiée peut prévenir tes proches, sans que leurs numéros soient publics.
> 1. Va sur https://joignable.net/inscription
> 2. Ton code d’invitation : **XXXX-XXXX-XXXX**
> 3. Ajoute 2 ou 3 proches : ils confirment eux-mêmes par WhatsApp.
> 4. Imprime ton autocollant (menu « Mon profil »).
> Joignable n’est pas un service d’urgence officiel. Tes retours nous aident : réponds simplement à ce message.

## 4. Autocollants

Page « Mon autocollant » : format 80 × 50 mm. Prévoir une séance d’impression collective (étiquettes autocollantes) et vérifier la lecture du QR avec deux téléphones d’entrée de gamme (critère de JOI-021).

## 5. Suivi

Tableau de bord `/admin`, section « Suivi du pilote (30 jours) » : titulaires, proches validés, taux de réussite WhatsApp, recours au SMS, demandes (et refus), signalements. Relevé chaque semaine dans le tableau ci-dessous.

| Semaine | Titulaires | Proches validés | WhatsApp réussies | SMS | Demandes | Refus | Signalements | Remarques |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| S1 | | | | | | | | |

Calibrages possibles sans nouvelle version (configuration) : `Verification:MaxPerPhonePerHour`, `Sms:MonthlyCap`, `Captcha:NotFoundThreshold`, `Retention:*`. Les quotas de demandes (`QuotaLimits`) et les seuils de détection (`AbuseDetectionJob`) demandent un changement de code.

## 6. Bilan (à rédiger en fin de pilote)

1. Chiffres de suivi (tableau ci-dessus) et faits marquants.
2. Retours des titulaires, des proches et des demandeurs (5 entretiens au moins).
3. Incidents, signalements et décisions de la modération.
4. Ajustements des quotas et des seuils.
5. **Décision** : passer ou non à la phase suivante (ouverture plus large, organisations d’urgence), avec les conditions.
