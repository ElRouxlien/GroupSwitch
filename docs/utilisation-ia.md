# Utilisation de l'IA pendant le développement

## Outil

Claude Code (Anthropic), dans l'application de bureau.

## Tâches principales

- lecture des supports du cours pour garder le même style de code (interfaces, services, injection par constructeur, contrôleurs) ;
- écriture du backend, des tests, du frontend et du README, étape par étape ;
- essais de l'application et recherche des erreurs.

Une grande partie du code a été écrite par l'IA à partir de l'énoncé et des exemples du cours.

## Exemples d'aide

1. **Échange en chaîne** : recherche récursive d'un cycle, puis application dans une transaction EF. Un test retire l'affectation du 3e étudiant pour vérifier que rien n'est modifié à moitié.
2. **Hyperplanning** : lecture des réponses JSON reçues par la page plutôt que du HTML affiché. La comparaison avec l'écran a permis de comprendre le format (position = jour × 56 + quart d'heure depuis 8 h) et de voir que les cours annulés sont dans une liste séparée.

## Choix retenus

| Choix | Raison |
| --- | --- |
| Une affectation = étudiant + groupe | un étudiant peut suivre plusieurs blocs, et changer l'un ne touche pas aux autres |
| SQLite | rien à installer, accepté par l'énoncé |
| Refuser un changement qui **ajoute** des conflits, pas tout conflit | un étudiant sur deux blocs a déjà des conflits entre cours communs |
| Ollama par défaut pour l'analyse du motif | gratuit, et le texte des étudiants ne sort pas de la machine |
| Sans horaire connu, une solution est « à vérifier » | on ne présente jamais comme compatible ce qui n'a pas été vérifié |

## Nos vérifications et corrections

À compléter par l'étudiant : ce que j'ai relu, testé, corrigé ou modifié moi-même.
