# Remarques

- **Reste à faire hors code** (statut `En cours` jusque-là) :
  1. créer la boîte d’envoi chez LWS, par exemple `ne-pas-repondre@joignable.net` (domaine : JOI-004) ;
  2. relever hôte, port et quotas horaire et journalier dans l’espace client LWS ; renseigner `SMTP_*` dans `.env` et le mot de passe dans `deploy/secrets/smtp_password` ;
  3. DNS du domaine : SPF incluant LWS, DKIM activé chez LWS, DMARC (`p=none` pour commencer, avec une adresse de rapports, puis `quarantine`) ;
  4. `sudo docker compose run --rm app email tester <adresse>` vers une boîte Gmail et une boîte Outlook : vérifier l’arrivée en boîte de réception et les en-têtes `spf=pass`, `dkim=pass`, `dmarc=pass` ; cocher alors le premier critère.
- Vérifier le quota d’envoi horaire et journalier de l’offre LWS avant le pilote : l’Outbox (JOI-019) le respectera.
- Le domaine d’envoi doit correspondre à celui de la boîte (alignement SPF/DKIM pour DMARC).
- MailKit 5.0 vient de sortir : rester en 4.18 jusqu’à une revue des changements.
