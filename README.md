# GroupSwitch

Gestion des groupes pédagogiques et des demandes de changement de groupe.

## Architecture

```text
GroupSwitch/
├── frontend/                  # Application React (Vite), indépendante
├── exemples-csv/              # Fichiers d'import d'exemple
├── docs/                      # Captures d'écran et synthèse de l'utilisation de l'IA
└── backend/
    ├── GroupSwitch.Api/       # Endpoints HTTP, Hub SignalR, configuration DI + JWT + Swagger
    ├── GroupSwitch.Business/  # Règles métier (interfaces + services), DTO, scraping
    ├── GroupSwitch.Data/      # Classes EF Core, DbContext, migrations
    └── GroupSwitch.Tests/     # Tests automatisés (xUnit)
```

- **Api** ne contient aucune règle métier : un contrôleur reçoit la requête, appelle un service et traduit le résultat en code HTTP (200, 201, 204, 400, 401, 403, 404, 503).
- **Business** contient les règles. Chaque service est derrière une interface et injecté en `Scoped`. Le scraping est isolé dans le dossier `Scraping/` derrière `IScheduleScraper`, et l'IA derrière `IAiClient`.
- **Data** contient le modèle et l'accès à la base (SQLite).
- **frontend** affiche et envoie des données par l'API. Il ne décide de rien : droits, capacités et conflits sont vérifiés par le backend.

Le frontend et le backend se lancent séparément.

## Installation et lancement du backend

Prérequis : SDK .NET 10 (à jour), Microsoft Edge (utilisé pour le scraping) et l'outil EF (`dotnet tool install --global dotnet-ef`).

Toutes les commandes se lancent depuis `backend/`.

1. Configurer les secrets (ils ne sont **pas** dans Git, ils sont stockés par `dotnet user-secrets` dans le profil Windows) :

```bash
dotnet user-secrets set "Jwt:Key" "<chaîne aléatoire d'au moins 32 caractères>" --project GroupSwitch.Api
dotnet user-secrets set "FirstCoordinator:Username" "<login>" --project GroupSwitch.Api
dotnet user-secrets set "FirstCoordinator:Password" "<mot de passe, 8 caractères minimum>" --project GroupSwitch.Api
```

Pour voir les valeurs enregistrées sur sa machine : `dotnet user-secrets list --project GroupSwitch.Api`.

2. Créer la base de données :

```bash
dotnet ef database update --project GroupSwitch.Data --startup-project GroupSwitch.Api
```

3. Lancer l'API :

```bash
dotnet run --project GroupSwitch.Api --launch-profile https
```

Swagger : https://localhost:7259/swagger

## Installation et lancement du frontend

Prérequis : Node.js 22 ou plus récent, et le backend lancé. Depuis `frontend/` :

```bash
npm install
npm run dev
```

Application : http://localhost:5173. En développement, Vite transmet `/api` et `/hubs` au backend (`vite.config.js`). Si le backend est ailleurs : variable d'environnement `BACKEND_URL`.

Pour un déploiement : `npm run build`, puis servir `dist/` et le backend derrière la même adresse, **en HTTPS**.

## Démarrage rapide avec les exemples

1. Se connecter avec le compte coordinateur.
2. Étudiants : créer les catégories `B1`, `B2`, `B3`, `Allègement` et `Dispense externe`.
3. Import : importer dans l'ordre les 3 fichiers de `exemples-csv/` (les dernières lignes sont fausses exprès).
4. Blocs et groupes : « Récupérer les horaires » pour chaque bloc.
5. Étudiants : créer un compte pour Patrick, Bob et Carlo. Chacun demande un changement (groupe 1→2, 2→3, 3→1) : les groupes sont complets, seul l'échange en chaîne peut marcher.

### Premier compte coordinateur

Au démarrage, s'il n'existe encore aucun coordinateur, l'API crée le compte décrit par les secrets `FirstCoordinator:Username` / `FirstCoordinator:Password`. Ensuite le coordinateur crée les autres comptes via `POST api/auth/users`.

## Modèle de données

| Classe | Rôle |
| --- | --- |
| `Student` | Étudiant (matricule unique, nom, prénom, e-mail) |
| `StudyBlock` | Bloc d'études (B1, B2, ...), avec le nom de sa promotion dans Hyperplanning |
| `Group` | Groupe pédagogique d'un bloc, avec une capacité maximale et son nom dans Hyperplanning |
| `CourseSession` | Séance de cours récupérée : bloc, groupe (ou tout le bloc), matière, local, début, fin |
| `Assignment` | Affectation : lien entre un étudiant et un groupe |
| `VirtualCategory` | Catégorie virtuelle (many-to-many avec `Student`) |
| `ChangeRequest` | Demande de changement : étudiant, groupe actuel, groupe souhaité, motif, statut |
| `User` | Compte de connexion (mot de passe haché, rôle, étudiant lié) |

Un étudiant n'a pas « un groupe » : il a une liste d'`Assignment`. Comme chaque groupe appartient à un bloc, il peut avoir une affectation en B2 et une autre en B3. La règle « un seul groupe par bloc pour un étudiant » est vérifiée dans `AssignmentService`.

## Authentification et droits

- `POST api/auth/login` renvoie un JWT valable 30 minutes (signature HMAC-SHA256, émetteur, audience et expiration vérifiés à chaque requête).
- L'API est protégée par défaut (`FallbackPolicy`) : un endpoint sans attribut demande quand même d'être connecté. Seul le login est public.
- Les mots de passe sont hachés avec `PasswordHasher` (jamais stockés en clair).
- Le message d'erreur du login est le même que le compte existe ou non.
- L'identité de l'étudiant vient toujours du token (claim `StudentId`), jamais d'une valeur envoyée par le frontend.
- Le frontend garde le token dans `sessionStorage` : il disparaît à la fermeture de l'onglet et à la déconnexion. **Risque** : un script malveillant exécuté dans la page (XSS) pourrait le lire. On le limite avec un token court (30 minutes), sans HTML injecté (React échappe les textes) et avec peu de dépendances. Comme ce n'est pas un cookie, il n'y a pas de risque CSRF.
- Pas de *refresh token* : après 30 minutes, il faut se reconnecter.

| Endpoint | Non connecté | Student | Coordinator |
| --- | --- | --- | --- |
| `POST api/auth/login` | oui | oui | oui |
| `GET api/studyblocks` (blocs, groupes, places) | non | oui | oui |
| `GET api/assignments/mine`, `changerequests/mine`, `schedules/mine` | non | oui | non |
| `POST api/changerequests` (créer sa demande) | non | oui | non |
| `api/students`, `api/categories`, `api/auth/users` | non | non | oui |
| Écriture blocs / groupes / affectations | non | non | oui |
| `GET api/changerequests`, accepter / refuser, analyse IA, solutions | non | non | oui |
| `api/imports`, `api/exports`, `api/distributions`, `api/exchanges`, autres `api/schedules` | non | non | oui |
| Hub SignalR `/hubs/requests` | non | ses demandes | toutes les demandes |

## Échange en chaîne

Réservé au coordinateur (`ExchangeService`).

- `GET api/exchanges/block/{blockId}` : cherche des cycles parmi les demandes **en attente** du bloc et renvoie des propositions (étudiant, groupe avant, groupe après). Rien n'est modifié.
- `POST api/exchanges/apply` avec `{ "requestIds": [2, 3, 4] }` : valide une proposition.

Recherche : chaque demande est vue comme une flèche « groupe actuel → groupe souhaité ». À partir d'une demande, on suit les flèches (recherche récursive avec retour en arrière) jusqu'à revenir au groupe de départ. Un groupe et une demande n'apparaissent qu'une fois par cycle, et une demande ne sert que dans une seule proposition.

Application : le backend ne fait pas confiance à la liste reçue. Il revérifie que les demandes sont en attente, dans le même bloc, et qu'elles forment bien un cycle (chaque groupe perd un étudiant et en gagne un, donc les capacités restent respectées). Les changements sont faits dans une **transaction EF** : si un étudiant n'a plus son affectation de départ, tout est annulé (`Rollback`) et aucune affectation ni aucun statut n'est modifié.

Les demandes qui ajouteraient des conflits d'horaire ne sont pas proposées, et l'application le revérifie.

Refuser une proposition = ne pas l'appliquer : les demandes restent en attente et peuvent toujours être refusées une par une.

## Import CSV

Réservé au coordinateur (`ImportService`). Trois fichiers, à importer **dans cet ordre** (exemples dans `exemples-csv/`, avec volontairement quelques lignes fausses) :

| Endpoint | En-tête obligatoire | Remarques |
| --- | --- | --- |
| `POST api/imports/students` | `Matricule;Nom;Prenom;Email;Categories` | Email et catégories facultatifs. Plusieurs catégories : `B2\|Allègement`. Les catégories doivent déjà exister (`POST api/categories`). |
| `POST api/imports/groups` | `Bloc;Groupe;Capacite;PromotionHyperplanning;GroupeHyperplanning` | Le bloc est créé s'il n'existe pas. Les 2 dernières valeurs sont facultatives (ex : `IODA B2` et `1`). |
| `POST api/imports/assignments` | `Matricule;Bloc;Groupe` | Une ligne par affectation, donc plusieurs lignes pour un étudiant qui suit plusieurs blocs. |

- Séparateur `;`, encodage UTF-8 (avec ou sans BOM), 5 Mo maximum. Dans Excel : « CSV UTF-8 ».
- Une valeur qui contient `;` ou `"` se met entre guillemets, et un guillemet se double (`""`). Les retours à la ligne dans une valeur ne sont pas acceptés à l'import.
- Une ligne invalide, en doublon ou avec une référence inconnue n'arrête pas l'import. La réponse contient le nombre de lignes importées et, pour chaque ligne refusée, son numéro et la raison.
- Un mauvais en-tête ou un mauvais encodage refuse tout le fichier (400).
- Un import ne modifie jamais un étudiant ou une affectation qui existe déjà.

## Export CSV et PDF

`GET api/exports/block/{blockId}/csv` pour tout le bloc, avec `?groupId=3` pour un seul groupe.

- Colonnes : `Bloc;Groupe;Capacite;Effectif;Matricule;Nom;Prenom`, tri par nom puis prénom. UTF-8 avec BOM.
- Un groupe vide a une ligne avec un effectif de 0.
- Une valeur qui commence par `=`, `+`, `-` ou `@` reçoit une apostrophe devant, pour qu'un tableur ne l'exécute pas comme une formule.
- Nom du fichier : `groupes_B2_2026-12-19.csv`.

`GET api/exports/block/{blockId}/pdf` donne les mêmes listes en PDF (bibliothèque QuestPDF, licence Community) : titre, date de génération, un tableau par groupe avec son effectif, en-têtes répétés sur chaque page, numéros de page. Une ligne n'est jamais coupée entre deux pages.

## Répartition initiale

`POST api/distributions/block/{blockId}` avec `{ "eligibleCategoryId": 1, "excludedCategoryIds": [4], "seed": 42 }` (`DistributionService`).

1. Étudiants retenus : ceux qui ont la catégorie `eligibleCategoryId` (ex : « B2 »), aucune catégorie exclue (ex : « Dispense externe ») et pas encore de groupe dans ce bloc.
2. Ils sont mélangés avec `seed`. Sans seed, il est choisi au hasard et renvoyé dans la réponse. Même seed + mêmes données = même répartition.
3. Chacun va dans le groupe non complet qui a le moins d'étudiants avec les mêmes catégories, puis le moins d'étudiants.
4. Si tous les groupes sont pleins, l'étudiant est renvoyé dans `unplaced`.

Les affectations existantes et celles des autres blocs ne sont jamais modifiées.

## Analyse IA du motif

`POST api/changerequests/{id}/analysis` lance l'analyse et l'enregistre, `GET` sur la même adresse relit la dernière.

- **Service** : `AiClient` est un `HttpClient` typé qui appelle `{Ai:BaseUrl}chat/completions`. Par défaut : Ollama en local, donc aucun texte ne sort de la machine et il n'y a pas de clé.
- **Configuration** : `Ai:BaseUrl`, `Ai:Model` et `Ai:TimeoutSeconds` dans `appsettings.json`. Pour un fournisseur en ligne compatible, la clé va dans les secrets : `dotnet user-secrets set "Ai:ApiKey" "<clé>" --project GroupSwitch.Api`.
- **Installation du modèle local** : installer Ollama (https://ollama.com), puis `ollama pull llama3.2`.
- **Données envoyées** : uniquement le motif. Le nom, le prénom, le matricule et l'e-mail de l'étudiant y sont remplacés par `[étudiant]`. Limite : d'autres informations personnelles écrites dans le motif (un surnom, un autre nom) ne sont pas détectées.
- **Format de sortie** :

```json
{
  "summary": "Souhaite éviter le mercredi après-midi",
  "constraints": ["texte d'une contrainte impérative"],
  "preferences": ["texte d'une préférence"],
  "activities": [{ "name": "Programmation avancée", "mandatory": true }],
  "avoidSlots": [{ "day": "mercredi", "from": "12:00", "to": "18:00", "mandatory": false }],
  "pointsToCheck": [],
  "missingInformation": []
}
```

- **Validation** (`AnalysisParser`) : résumé, contraintes et préférences obligatoires, types vérifiés, jours et heures valides, taille limitée, refus si un élément est à la fois contrainte et préférence.
- **Mode simulé** : `Ai:Simulated` à `true` remplace l'IA par une recherche de mots, pour essayer l'interface. Le résumé commence alors par `[SIMULATION]`.
- **En cas d'échec** (panne, délai dépassé, réponse invalide) : code 503 avec un message. La demande n'est pas touchée et peut toujours être acceptée ou refusée.

L'IA aide à lire le motif. Elle ne modifie aucune donnée et ne dit jamais si un horaire est compatible.

## Recherche de solutions

`GET api/changerequests/{id}/solutions` (`SolutionService`). Les candidats sont les autres groupes du bloc, plus un échange en chaîne s'il y en a un pour cette demande. Le backend vérifie pour chacun :

| Vérification | Impérative ? |
| --- | --- |
| Capacité du groupe | oui |
| Pas plus de conflits d'horaire qu'avant (tous les blocs de l'étudiant) | oui |
| Critère `avoidSlots` : aucune séance à venir dans la plage | selon `mandatory` |
| Critère `activities` : le cours est dans l'horaire et sans conflit | selon `mandatory` |

- Une vérification impérative ratée → `Incompatible`.
- Une vérification impérative impossible (horaire d'un des blocs de l'étudiant absent, groupe ou cours introuvable dans Hyperplanning, contrainte que le programme ne sait pas vérifier) → `ToCheck`, jamais `Compatible`.
- Une préférence non respectée est seulement signalée.

Sans analyse IA, la recherche marche quand même, avec seulement la capacité et les conflits.

## Horaires Hyperplanning

`POST api/schedules/block/{blockId}/refresh` lance une vraie récupération (quelques secondes).

1. `HyperplanningScraper` ouvre la page publique avec Playwright, dans Edge sans fenêtre. Il choisit la promotion puis clique sur chaque semaine qui contient des cours. Un simple `HttpClient` ne suffit pas, car la page est construite en JavaScript.
2. Il lit les réponses JSON que la page reçoit. `HyperplanningParser` les transforme en `ScrapedSession` (matière, groupes, professeur, local, début, fin) et vérifie les valeurs.
3. `ScheduleService` remplace les séances du bloc en une seule fois.

- Les cours annulés ne sont pas repris. Une séance sans groupe concerne tout le bloc.
- Hyperplanning ne publie que la période ouverte à la consultation (en décembre 2026 : semaines 1 à 20).
- Si le site ne répond pas ou change de format : code 503 avec un message, et les anciens horaires sont gardés.
- Configuration : `Hyperplanning:Url` et `Hyperplanning:Browser` dans `appsettings.json`.

**Conflits** (`ConflictFinder`) : deux séances se chevauchent si chacune commence avant la fin de l'autre. Le calcul prend tous les blocs de l'étudiant.

**Règle à l'acceptation** : une demande ou un échange est refusé s'il augmente le nombre de conflits à venir. On ne demande pas zéro conflit, car un étudiant qui suit deux blocs en a souvent déjà entre les cours communs, quel que soit son groupe. Le coordinateur peut quand même changer un groupe à la main dans la fiche de l'étudiant : cette action ne bloque pas sur les conflits, l'horaire les affiche.

## SignalR

Hub `/hubs/requests` (`RequestsHub`). Un seul événement, `RequestChanged`, avec `{ requestId, studyBlockId, status }`. Il est envoyé **après** la réussite d'une création, d'une acceptation, d'un refus ou d'un échange.

- **Destinataires** : le groupe des coordinateurs et l'étudiant concerné. Le serveur choisit le groupe à la connexion, à partir du token. Le Hub n'a aucune méthode appelable, donc un client ne peut pas rejoindre un groupe lui-même.
- **Données** : seulement des identifiants. Le frontend relit ensuite les détails avec l'API, qui vérifie les droits.
- **Connexion** : un navigateur ne peut pas mettre d'en-tête sur un WebSocket, donc le token passe dans l'adresse (`access_token`), accepté uniquement pour `/hubs`. La connexion est fermée quand il expire.
- **Frontend** (`useRequestsHub`) : l'état de la connexion est affiché. En cas de coupure, il réessaie, puis relit les données. Après plusieurs échecs, un bouton permet de se reconnecter.

## Tests

```bash
dotnet test
```

Depuis `backend/`. Les tests démarrent la vraie API en mémoire avec une base SQLite vide par test. L'IA et Hyperplanning sont remplacés par de faux services : pas besoin d'Internet.

| Fichier | Contenu |
| --- | --- |
| `AssignmentTests`, `ChangeRequestTests` | capacité, plusieurs blocs, une seule affectation modifiée |
| `ExchangeTests` | cycle de trois étudiants, rien de modifié si l'échange échoue |
| `ScheduleTests` | chevauchements, lecture d'Hyperplanning, conflits entre blocs |
| `AnalysisTests` | réponse valide / invalide, IA en panne, critères et solutions |
| `ExportTests`, `ImportDistributionTests` | CSV, PDF, import, répartition |
| `SecurityTests` | 401 / 403 sur les endpoints, JWT invalide ou expiré, données d'un autre étudiant |
| `SignalRTests` | destinataires autorisés, connexion refusée sans token |

Résultat au 19/12/2026 : **91 tests réussis sur 91**.

L'application a aussi été essayée dans Edge avec de vrais horaires : connexion, demande, échange à trois, mise à jour en direct, import, répartition, exports. L'analyse a été essayée avec le mode simulé, puis avec un vrai modèle local (Ollama, `llama3.2`) sur un motif. Ce petit modèle peut se contredire (un même cours classé à la fois en préférence et en critère impératif) : c'est le coordinateur qui décide.

## Captures d'écran

Données fictives, horaires réels, analyse IA en mode simulé.

| Écran | Fichier |
| --- | --- |
| Connexion | [1-connexion.png](docs/captures/1-connexion.png) |
| Demande, analyse, solutions et échange | [2-demande-analyse-solutions.png](docs/captures/2-demande-analyse-solutions.png) |
| Espace étudiant | [3-espace-etudiant.png](docs/captures/3-espace-etudiant.png) |
| Demande acceptée, reçue en direct | [4-signalr-demande-acceptee.png](docs/captures/4-signalr-demande-acceptee.png) |
| Conflits d'un étudiant sur deux blocs | [5-etudiant-conflits.png](docs/captures/5-etudiant-conflits.png) |
| Blocs et groupes | [6-blocs-groupes.png](docs/captures/6-blocs-groupes.png) |
| Import avec lignes refusées | [7-import.png](docs/captures/7-import.png) |
| PDF exporté | [exemple-export.pdf](docs/captures/exemple-export.pdf) |

Utilisation de l'IA pendant le développement : [docs/utilisation-ia.md](docs/utilisation-ia.md).

## Ce qui n'a pas été vu au cours

Scraping (Playwright), SignalR, tests (xUnit), PDF (QuestPDF), hachage des mots de passe et frontend (React) sont demandés par l'énoncé mais ne sont pas dans les supports du cours. Le code garde la même logique que les exemples du prof : interface + service + injection par constructeur, contrôleur qui ne fait que traduire en HTTP.
