# Décisions techniques

## Stockage des pièces : volume Docker, fichiers chiffrés par l’application

Tranché pour le pilote : volume dédié, chiffrement par le chiffreur des champs (même gestion et même rotation des clés que les numéros). Un stockage objet compatible S3 pourra remplacer `EncryptedIdentityFileStore` sans toucher au reste.

*Écarté pour le pilote :* une clé de fichiers à part. Une clé de plus à générer, sauvegarder et faire tourner, pour un gain faible tant que la base et le volume sont sur le même serveur.
