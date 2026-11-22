# Remarques

- **Interrupteur `RegistrationOpen`** : l’option existe (`Features:RegistrationOpen`, faux par défaut). Masquer le champ « code d’invitation » quand elle est vraie relève de la page d’inscription (JOI-014).
- **Ordre à l’inscription** (JOI-014) : créer l’utilisateur, puis appeler `TryConsumeAsync` dans la même transaction (la clé étrangère `UsedByUserId` exige que l’utilisateur existe) ; annuler la transaction si la consommation échoue.
- La page d’administration de génération viendra en M5 (JOI-040) ; elle renseignera `CreatedBy`.
