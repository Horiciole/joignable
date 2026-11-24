# Remarques

- **Mise en service** : sur le serveur, `sudo docker compose run --rm app admin empreinte <numéro>`, valeur dans `SUPER_ADMIN_PHONE_HASH` (et le secours dans `SUPER_ADMIN_BACKUP_PHONE_HASH`), `sudo docker compose up -d`, puis se connecter sur `/connexion` et activer le second facteur. Imprimer les codes de secours.
- Changer `Crypto:LookupKey` change toutes les empreintes : refaire `admin empreinte` dans ce cas.
- Perte du téléphone et des codes de secours : il faut effacer `Users.TotpSecretEnc` en base (procédure « compromission du compte du super administrateur » à écrire, spécifications §11) ; l’enrôlement est alors redemandé.
- Le tableau de bord affichera les identités à vérifier (JOI-031) et les signalements (JOI-041) quand ils existeront.
- Contrôle axe-core de la page d’enrôlement à ajouter aux tests Playwright quand un compte administrateur de test sera disponible sur la recette.
