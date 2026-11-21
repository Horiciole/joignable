# Joignable — Cahier des charges

Nov 21, 2026 · @Boule

## 1. Vision et objectifs

L’application permet de joindre vite les proches d’une personne injoignable ou en détresse, sans jamais exposer les numéros au public.

**Problème.** Deux situations vécues le montrent : un ami injoignable dont on cherche un proche, et une personne inconnue hospitalisée dont la famille doit être retrouvée. Dans les deux cas, personne n’a de moyen fiable d’obtenir les bons contacts à temps.

**Solution.** Chaque personne crée un profil et y déclare ses relations prioritaires (nom, téléphone, e-mail). Chaque relation consent et prouve qu’elle possède le numéro. Un demandeur identifié, qui indique son motif, peut ensuite joindre ces relations, et chaque accès est tracé.

**Objectifs**

1. Permettre à un demandeur légitime d’atteindre un proche en quelques minutes.
2. Ne lister personne sans consentement vérifié.
3. Rendre tout abus identifiable et sanctionnable.
4. Fonctionner à coût quasi nul, avec WhatsApp comme canal principal et le SMS en repli.

**Hors périmètre de la v1.** Recherche par visage ou par photo, géolocalisation, messagerie entre utilisateurs, annuaire public consultable librement. L’application n’est pas un service d’urgence officiel et ne remplace ni la police, ni les hôpitaux.

## 2. Acteurs et rôles

Sept acteurs interviennent ; seuls le titulaire et la relation doivent consentir pour que des coordonnées existent dans le système.

| Acteur | Qui est-ce | Ce qu’il peut faire |
| --- | --- | --- |
| Titulaire | La personne qui crée son profil | Gérer son profil, déclarer et ordonner ses relations, régler l’accès aux urgences, consulter son journal d’accès, supprimer son profil |
| Relation | Le proche désigné à contacter en priorité | Accepter ou refuser, choisir le mode d’accès (direct ou relais), se retirer à tout moment ; un compte n’est pas obligatoire |
| Visiteur | Quiconque scanne un QR ou saisit un code | Voir une page minimale et l’invitation à s’identifier ; aucun contact affiché |
| Demandeur vérifié | Un particulier dont l’identité a été contrôlée une fois | Soumettre une demande avec motif et déclaration sur l’honneur |
| Organisation d’urgence | Hôpital, centre de santé, caserne de pompiers | Compte structure vérifié, avec des sous-comptes pour ses agents |
| Agent d’organisation | Un professionnel rattaché à une organisation | Demander un accès d’urgence, sous la responsabilité de sa structure |
| Équipe de modération | L’équipe qui exploite l’application | Vérifier les identités et les organisations, traiter les signalements, répondre aux réquisitions légales |

**Super administrateur (phase de lancement).** Une personne nommée qui administre l’application et peut lire les coordonnées en clair, dans les limites de la section 10. Les autres membres de la modération ne voient que des coordonnées masquées.

## 3. Principes directeurs

Sept règles tranchent les cas ambigus : en cas de doute, elles prennent le pas sur la commodité.

1. **Confidentialité par défaut.** Aucun numéro n’est visible sans identification du demandeur et sans motif, hors l’exception encadrée du super administrateur au lancement (section 10).
2. **Consentement vérifié.** Une relation n’existe que si son titulaire a prouvé qu’il possède le numéro et a accepté la politique de consentement.
3. **Minimisation.** L’application ne stocke que nom, prénom, téléphone, e-mail et lien avec le titulaire. Aucune donnée de santé, aucune photo de patient.
4. **Traçabilité.** Chaque accès est journalisé et visible par le titulaire.
5. **Contrôle permanent.** Le titulaire et chaque relation peuvent se retirer à tout moment, et le retrait est effectif immédiatement.
6. **Coût maîtrisé.** Pas de SMS par défaut ; on utilise les messages WhatsApp entrants, gratuits, et le SMS seulement en repli.
7. **Honnêteté sur les limites.** L’application aide seulement si un profil existe déjà ; elle ne prétend pas retrouver des inconnus.

## 4. Parcours fonctionnels

Cinq parcours couvrent la v1 : inscription, ajout d’une relation, demande d’accès, scan d’un QR en urgence, retrait.

**4.1 Inscription du titulaire**

1. Il saisit son numéro de téléphone, qui est vérifié par le mécanisme de la section 5.
2. Il renseigne nom, prénom et e-mail ; l’e-mail est vérifié par un lien.
3. Il lit et accepte les CGU et la politique de consentement (version et date enregistrées).
4. Il règle deux options : « Autoriser l’accès direct de mes contacts aux services d’urgence vérifiés » et « Afficher mon prénom sur ma page publique ».
5. L’application génère son code et son QR code, à imprimer ou à enregistrer.

**4.2 Ajout d’une relation**

1. Le titulaire saisit nom, prénom, numéro, e-mail facultatif, lien (parent, conjoint, ami…) et ordre de priorité.
2. L’application ouvre WhatsApp avec un message pré-rempli contenant un lien de validation, envoyé depuis le téléphone du titulaire.
3. La relation suit la validation décrite en section 5 et choisit son mode d’accès : **direct** ou **relais**.
4. Tant qu’elle n’est pas validée, la relation reste « en attente » et n’est jamais divulguée. L’invitation expire après 7 jours.
5. Si la relation a déjà un compte, elle valide depuis son application et reçoit une notification gratuite.

**4.3 Demande d’accès à un profil**

1. Le demandeur arrive par un QR, un code, ou une recherche par nom et prénom exacts accompagnés d’une information de levée d’ambiguïté (ville, par exemple). La recherche est réservée aux demandeurs vérifiés et ne montre jamais de numéro.
2. Il s’identifie, ou termine sa vérification d’identité (une seule fois).
3. Il choisit un motif dans une liste (personne injoignable, urgence médicale, accident, autre), ajoute une explication libre et signe une déclaration sur l’honneur.
4. Le système applique les règles d’accès de la section 6 : révélation du numéro ou relais.
5. L’accès est journalisé, et le titulaire est notifié.

**4.4 Scan d’un QR en urgence**

1. La page publique affiche, au plus, le prénom du titulaire si celui-ci l’a autorisé.
2. Un professionnel d’urgence se connecte avec son compte d’agent ; un particulier passe par la demande de 4.3.
3. Si le titulaire a coché l’accès direct aux urgences, l’agent voit immédiatement les relations marquées « direct ».

**4.5 Retrait et suppression**

1. Une relation se retire via un lien de désinscription ou depuis son compte, sans justification.
2. Un titulaire supprime son profil ; ses relations sont supprimées avec lui.
3. Les journaux d’accès sont conservés pour la durée fixée en section 8, puis effacés.

## 5. Vérification des numéros par WhatsApp inversé

Le titulaire d’un numéro prouve qu’il le possède en écrivant lui-même un code à l’application sur WhatsApp, ce qui évite d’envoyer un SMS payant.

&#91;embedded content: validation d’une relation · 3 acteurs, 6 étapes\]

WhatsApp garantit le numéro de l’expéditeur : le propriétaire ne peut donc pas valider à la place de son proche. Le même mécanisme sert à l’inscription du titulaire, à la validation des relations et à la vérification du téléphone des demandeurs et des agents.

**Règles.**

- Le code est à usage unique, lié à une validation précise, et expire vite (30 minutes proposées).
- Le message doit venir du numéro déclaré ; sinon il est rejeté sans réponse.
- Cinq essais au maximum par validation.
- L’application n’envoie aucune réponse WhatsApp : la confirmation s’affiche sur la page web et dans l’application, pour rester dans le gratuit.
- La relation est marquée « validée par WhatsApp » avec la date de preuve.

**Repli SMS.** Si le proche n’a pas WhatsApp, ou après trois essais infructueux, l’application envoie un code SMS classique, avec un plafond par numéro et par jour et un plafond mensuel global pour maîtriser le coût.

**Prérequis techniques.** Un compte WhatsApp Business Platform (API Cloud) avec un numéro dédié, la réception des messages entrants par webhook, et la vérification de l’entreprise chez Meta.

## 6. Niveaux d’accès et règles de révélation

Un numéro n’est jamais montré à un visiteur ; seul un demandeur dont l’identité est vérifiée peut l’obtenir, et le mode choisi par chaque relation décide de ce qu’il voit.

| Demandeur | Condition | Ce qu’il obtient | Contrôles |
| --- | --- | --- | --- |
| Visiteur | Aucune | Page minimale (prénom si autorisé) et invitation à s’identifier | Aucun contact affiché |
| Particulier vérifié | Identité vérifiée, motif, déclaration sur l’honneur | Relation « direct » : numéro affiché, un contact à la fois. Relation « relais » : message transmis | Journal, notification du titulaire, quotas |
| Agent d’organisation vérifié, case urgences cochée | Compte agent, second facteur, motif | Toutes les relations « direct », par ordre de priorité | Journal avec agent et structure, notification après coup |
| Agent d’organisation, case non cochée | Compte agent | Même traitement qu’un particulier vérifié | Mêmes contrôles |

&#91;embedded content: décision d’accès · 3 questions, 4 issues\]

Le diagramme se lit de haut en bas : l’identité est la seule porte d’entrée, puis le statut d’agent autorisé ou le mode de la relation déterminent ce qui est montré.

**Modes d’une relation.**

- **Direct** : le numéro est montré à un demandeur autorisé. C’est le seul mode possible pour un proche sans compte ; s’il le refuse, il n’est pas enregistré comme relation.
- **Relais** : disponible si la relation a un compte. La demande lui parvient par notification gratuite et elle décide de rappeler ou non.

**Révélation progressive.** Un particulier voit un seul contact à la fois, par ordre de priorité. Pour voir le suivant, il indique que le précédent n’a pas répondu, et la demande est journalisée. Les agents d’urgence voient d’emblée tous les contacts « direct ».

**Notification du titulaire.** Par notification dans l’application et par e-mail, jamais par SMS. Si le titulaire est lui-même injoignable, il retrouve la trace de l’accès à son retour.

## 7. Comptes professionnels et services d’urgence

Les services d’urgence vérifiés obtiennent un accès direct aux relations marquées « direct », à une seule condition : le titulaire a coché la case d’autorisation.

**Case côté titulaire.** Libellé proposé : « Autoriser l’accès direct de mes contacts aux services d’urgence vérifiés ». Le consentement est explicite à l’inscription et modifiable à tout moment. Sans la case, un agent suit la même voie qu’un particulier vérifié.

**Organisations visées, par phases.**

| Phase | Organisations | Condition |
| --- | --- | --- |
| 1 | Hôpitaux, centres de santé, pompiers | Partenariat avec quelques établissements pilotes |
| 2 | Protection civile, ambulances privées | Convention écrite |
| 3 | Police et gendarmerie | Cadre légal précis (réquisition ou convention), après avis d’un juriste |

**Vérification d’une organisation.**

1. Un responsable dépose les justificatifs officiels de la structure.
2. L’équipe de modération confirme par un contact indépendant (appel au standard officiel).
3. Le responsable crée les sous-comptes de ses agents ; chaque agent vérifie son identité et son numéro.
4. Si un agent part ou abuse, la structure ou la modération coupe son compte sans toucher à celui de l’organisation.

**Règles d’usage.** Chaque accès enregistre l’agent, la structure et le motif. Le titulaire est notifié après coup. Une authentification renforcée (second facteur) est obligatoire pour les agents. Une revue périodique de la liste des agents actifs est faite avec chaque organisation.

## 8. Traçabilité, signalement d’abus et sanctions

Chaque accès laisse une trace que le titulaire peut lire et que les autorités peuvent obtenir sur réquisition ; c’est ce qui rend un recours réaliste en cas de faux motif.

**Contenu du journal d’accès.**

| Champ | Exemple |
| --- | --- |
| Date et heure | 2026-11-21 05:30 |
| Demandeur | Identifiant interne + identité vérifiée |
| Organisation et agent | Le cas échéant |
| Profil consulté | Identifiant du profil |
| Relation concernée | Identifiant de la relation |
| Motif | Catégorie + texte libre |
| Type d’accès | Direct, relais ou urgence |
| Adresse réseau et appareil | Pour l’enquête |

**Règles.**

- Le journal est en écriture seule : personne, y compris l’équipe, ne peut modifier une ligne.
- Le titulaire voit tous les accès à son profil dans l’application.
- Durée de conservation proposée : 12 mois après l’accès, à faire valider par un juriste.
- Chaque demande exige une déclaration sur l’honneur, rappelant que le faux motif est sanctionnable.

**Signalement.** Un bouton « Signaler un abus » figure sur chaque notification d’accès et sur le journal. Il est accessible au titulaire comme à la relation.

**Traitement et sanctions.**

| Étape | Action |
| --- | --- |
| Réception | Suspension préventive du demandeur si le signalement est sérieux |
| Instruction | La modération examine le motif, le journal et les échanges |
| Abus avéré | Avertissement, suspension, ou bannissement du compte, de la pièce d’identité et du numéro |
| Faute grave | Transmission aux autorités sur réquisition ; la personne lésée peut aussi porter plainte elle-même avec l’extrait du journal |

L’application ne se substitue pas à la justice : elle fournit l’identité vérifiée et la trace qui permettent à un recours d’aboutir.

## 9. Modèle de données

Dix entités suffisent pour la v1 ; les numéros de téléphone sont chiffrés et ne servent jamais directement de clé de recherche.

| Entité | Champs principaux | Remarques |
| --- | --- | --- |
| Utilisateur | id, téléphone (chiffré + empreinte), e-mail, statut de vérification, rôle | Un titulaire, un demandeur ou un agent |
| Profil | id, nom, prénom, code public, jeton QR, option prénom visible, option accès urgences | Le jeton QR est aléatoire et révocable |
| Relation | id, profil, nom, prénom, téléphone (chiffré), e-mail, lien, priorité, mode (direct ou relais), statut | Statuts : en attente, validée, refusée, retirée |
| Validation | id, relation, jeton, code, canal (WhatsApp ou SMS), expiration, date de preuve | Un seul usage, expire après 7 jours |
| Identité vérifiée | id, utilisateur, type de pièce, référence chiffrée, décision, date | Pièce conservée chiffrée, durée à fixer |
| Organisation | id, nom, type, justificatifs, statut, responsable | Parent des agents |
| Agent | id, utilisateur, organisation, statut | Révocable par la structure ou la modération |
| Demande d’accès | id, demandeur, profil, motif (catégorie + texte), déclaration, résultat | Lien vers le journal |
| Journal d’accès | id, demande, relation, type d’accès, date, adresse réseau, appareil | Écriture seule |
| Signalement | id, journal, auteur, texte, état, décision | Liens vers les sanctions |

Une table de consentements conserve, pour chaque titulaire et chaque relation, la version des CGU acceptée, la date et le canal de preuve.

## 10. Sécurité et anti-abus

Le principal risque est que l’application serve à harceler, pister ou arnaquer ; chaque mesure ci-dessous réduit ce risque ou le rend visible.

**Protection des données.**

- Numéros et e-mails chiffrés au repos, avec une empreinte pour les recherches exactes.
- Chiffrement en transit (HTTPS) partout ; sauvegardes chiffrées.
- Aucune donnée de santé stockée ; le motif médical est une simple catégorie.

**Identifiants publics.**

- Le QR contient un jeton aléatoire d’au moins 128 bits, jamais dérivé d’un nom ni d’un numéro.
- Le code court tapable est plus court mais plafonné : quelques tentatives par appareil et par heure, captcha au-delà.
- Le titulaire peut révoquer et régénérer son QR si ses affaires sont perdues.

**Anti-scraping et anti-abus.**

- Quota de demandes par demandeur et par jour (valeur de départ à calibrer, par exemple 5), plus strict pour les nouveaux comptes.
- Alerte automatique sur les schémas suspects : beaucoup de profils différents, motifs identiques, demandes nocturnes en rafale.
- La recherche par nom exige nom, prénom et un second critère, et ne renvoie jamais de liste longue.
- Le mode relais est le réglage par défaut dès qu’une relation a un compte.

**Identité des demandeurs.**

- Une seule vérification : numéro prouvé, pièce d’identité et selfie de contrôle. Contrôle manuel au début ; un prestataire plus tard si le volume l’exige.
- Aucune vidéo à chaque demande, et aucun film de la personne malade.

**Comptes et accès.**

- Second facteur obligatoire pour les agents d’organisation et la modération.
- Journal en écriture seule, sauvegardé séparément.
- Procédure d’incident : notification des personnes concernées et de l’autorité compétente en cas de fuite.

**Accès aux coordonnées en clair (phase de lancement).** Pour démarrer, un super administrateur peut lire les numéros et les e-mails en clair, le temps de construire les mécanismes de déblocage encadré (réquisitions, signalements). Cette exception est limitée :

- Une seule personne nommée, avec au plus une seconde en secours ; aucun partage de compte.
- Second facteur obligatoire, depuis un appareil identifié.
- Chaque consultation est journalisée (qui, quand, quel profil, quel motif saisi) dans un journal en écriture seule, distinct du journal d’accès des demandeurs.
- Usage limité à trois cas : réquisition légale, signalement d’abus instruit, incident technique. Aucun export en masse.
- Le reste de l’équipe de modération ne voit que des coordonnées masquées (par exemple +237 6•• ••• •12) et ne lit jamais les e-mails : les messages passent par le système.
- Cette possibilité est annoncée dans les CGU (section 11).
- **Fin de l’exception.** Avant l’ouverture au public (phase 3), le déblocage au cas par cas avec l’accord d’une seconde personne remplace l’accès permanent.

## 11. Conformité juridique et CGU

L’application traite des données de tiers ; la validation par un juriste local est une condition du lancement, pas une option. Cette section liste les points à faire valider et ne constitue pas un avis juridique.

**Cadre à vérifier.**

- La loi camerounaise de 2024 sur la protection des données personnelles (référence exacte et obligations de déclaration à confirmer auprès de l’autorité compétente).
- Le RGPD si l’application est utilisée par des personnes installées en Europe, par exemple la diaspora.
- Les règles sur les données sensibles : l’application évite d’en stocker, mais un motif médical peut en évoquer.

**Points à trancher avec un juriste.**

1. Base légale : consentement du titulaire et de chaque relation, avec preuve conservée.
2. Statut de l’entité qui porte l’application (association, société) et responsable du traitement.
3. Durée de conservation des journaux et des pièces d’identité (12 mois proposés).
4. Hébergement et transferts de données hors du pays (cloud, WhatsApp, prestataire SMS).
5. Cadre d’accès de la police et de la gendarmerie, et réponse aux réquisitions.
6. Responsabilité en cas de faux motif, et clause d’indemnisation de la personne lésée.

**Contenu minimal des CGU et de la politique de confidentialité.**

- Finalité unique : joindre des proches en cas de besoin réel.
- Droits de chacun : accès, rectification, retrait, suppression.
- Obligations du demandeur : motif exact, usage limité au contact, interdiction de revendre ou de copier les données.
- Journalisation, durées de conservation, sanctions et transmission aux autorités. Mention explicite que le super administrateur peut accéder aux coordonnées pendant la phase de lancement.
- Âge minimal de 18 ans pour créer un profil ; aucun mineur ne peut être déclaré comme relation.

## 12. Coûts, démarrage et adoption

Le seul poste qui croît avec l’usage est le SMS de repli ; tout le reste est fixe ou presque nul si l’on s’en tient aux messages WhatsApp entrants.

**WhatsApp.** Les messages que les utilisateurs envoient au numéro WhatsApp Business de l’application sont gratuits. Depuis le 1er octobre 2026, les réponses envoyées dans la fenêtre de 24 heures sont facturées au-delà de 1 000 par mois ([Sinch](https://support.app.sinch.com/hc/en-us/articles/17433223449103-How-WhatsApp-pricing-works), [Meta](https://developers.facebook.com/documentation/business-messaging/whatsapp/pricing)). La validation par WhatsApp inversé n’a donc besoin d’aucune réponse : la confirmation s’affiche sur la page web et dans l’application. Tarifs relevés dans des pages de résultats de recherche le 2026-11-21, à revérifier avant de construire.

| Poste | Nature du coût | Remarque |
| --- | --- | --- |
| Hébergement et base de données | Fixe, faible au départ | Chiffrement et sauvegardes inclus |
| WhatsApp Business | Quasi nul si seulement des messages entrants | Vérification de l’entreprise chez Meta à prévoir |
| SMS de repli | Variable | Seulement si le proche n’a pas WhatsApp |
| Vérification d’identité | Temps humain au départ | Prestataire plus tard si le volume l’exige |
| Impression des QR et autocollants | Variable | Peut être confiée à des partenaires |
| Juriste | Ponctuel | Avant le lancement |

**Financement.** Le projet est à but non lucratif. La recherche de financements (subventions, partenaires, dons) viendra après le pilote, pour faire tourner l’application à plus grande échelle.

**Démarrage.** Un annuaire n’a de valeur que rempli, donc on lance petit :

1. Une communauté pilote bien délimitée à Yaoundé (université, association, quartier, entreprise).
2. L’autocollant QR comme produit utile dès le premier utilisateur, même sans ses proches inscrits.
3. Deux ou trois partenaires pilotes côté santé et pompiers pour tester l’accès d’urgence.
4. Un message de lancement simple, pensé pour WhatsApp, avec le lien d’inscription.

## 13. Périmètre MVP, feuille de route, risques et questions ouvertes

La v1 se limite à cinq briques ; tout ce qui touche à la vidéo, à la carte ou à la police vient après la preuve que le cœur fonctionne.

**Dans la v1.**

1. Profil vérifié (téléphone par WhatsApp inversé, e-mail par lien).
2. Relations avec validation par WhatsApp inversé et repli SMS, modes direct et relais.
3. Code et QR par profil, avec révocation.
4. Demande d’accès avec vérification d’identité, motif, déclaration sur l’honneur et journal.
5. Signalement d’abus et outil de modération minimal.

**Feuille de route.**

1. **Phase 0 — Cadrage.** Avis juridique, compte WhatsApp Business, choix de la communauté pilote. Passage : feu vert du juriste.
2. **Phase 1 — Pilote fermé.** MVP ci-dessus, quelques dizaines d’utilisateurs, contrôle manuel des identités et super administrateur avec accès aux coordonnées. Passage : validations fiables et aucun abus non détecté.
3. **Phase 2 — Urgences.** Comptes d’organisation pour la santé et les pompiers, case d’accès direct, deux ou trois établissements partenaires. Passage : convention signée.
4. **Phase 3 — Ouverture.** Inscription large, stickers et cartes QR, vérification d’identité par prestataire si le volume l’exige.
5. **Phase 4 — Cadre de l’ordre public.** Police et gendarmerie, seulement avec un cadre légal écrit.

**Risques principaux.**

| Risque | Conséquence | Réponse |
| --- | --- | --- |
| Usage de harcèlement ou de pistage | Atteinte grave aux personnes, risque juridique | Identité vérifiée, relais par défaut, quotas, signalement, sanctions |
| Annuaire vide | Aucune utilité perçue | Pilote communautaire, autocollant utile seul |
| Fuite de données | Perte de confiance, sanctions | Chiffrement, minimisation, procédure d’incident |
| Blocage du compte WhatsApp | Validation interrompue | Repli SMS, numéro de secours, respect des règles Meta |
| Faux professionnel d’urgence | Accès direct abusif | Vérification de l’organisation, second facteur, journal, révocation |
| Charge de modération | Retards de vérification | Quotas d’inscription du pilote, outillage progressif |

**Questions ouvertes.**

- [x] Forme juridique et responsable du traitement : projet à but non lucratif, forme à définir avec un juriste.
- [x] Ville du pilote : Yaoundé (Cameroun). Reste à choisir la communauté de départ.
- [ ] Quels établissements de santé et casernes approcher en premier ?
- [ ] Quelle durée de conservation retenir pour les journaux et pour les pièces d’identité ?
- [x] Nom retenu : Joignable (joignable.net) ; la disponibilité de la marque reste à vérifier (OAPI).
- [x] Déclaration auprès de l’autorité de protection des données : non prévue avant le pilote, à faire confirmer par le juriste.
