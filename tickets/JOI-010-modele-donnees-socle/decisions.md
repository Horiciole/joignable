# Décisions techniques

## Proposées

- Conversion des énumérations en texte par une convention globale (`ConfigureConventions`), plus une contrainte `CHECK` générée par énumération.
- Chiffrement explicite dans les services (pas de convertisseur de valeur EF) : l’identifiant de ligne, nécessaire aux données authentifiées, n’est pas disponible dans un convertisseur.
