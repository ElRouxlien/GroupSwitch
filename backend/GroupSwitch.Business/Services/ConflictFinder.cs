using GroupSwitch.Data.Models;

namespace GroupSwitch.Business.Services
{
    // Détection des chevauchements : uniquement des comparaisons de dates, sans DB et sans IA
    public static class ConflictFinder
    {
        // 2 séances se chevauchent si chacune commence avant la fin de l'autre.
        // 8h-10h et 10h-12h ne se chevauchent pas : elles se suivent.
        public static bool Overlap(CourseSession a, CourseSession b) => a.Start < b.End && b.Start < a.End;

        public static List<(CourseSession First, CourseSession Second)> Find(List<CourseSession> sessions)
        {
            var conflicts = new List<(CourseSession, CourseSession)>();
            var sorted = sessions.OrderBy(s => s.Start).ThenBy(s => s.Id).ToList();

            for (int i = 0; i < sorted.Count; i++)
            {
                // triées par début : dès qu'une séance commence après la fin de la séance i, on peut s'arrêter
                for (int j = i + 1; j < sorted.Count && sorted[j].Start < sorted[i].End; j++)
                {
                    if (Overlap(sorted[i], sorted[j]))
                        conflicts.Add((sorted[i], sorted[j]));
                }
            }

            return conflicts;
        }
    }
}
