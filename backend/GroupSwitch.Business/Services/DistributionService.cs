using GroupSwitch.Business.Dtos;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.DataAccess;
using GroupSwitch.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Business.Services
{
    // Première répartition des étudiants dans les groupes d'un bloc
    public class DistributionService : IDistributionService
    {
        private readonly GroupSwitchContext context;

        public DistributionService(GroupSwitchContext _context)
        {
            context = _context;
        }

        public async Task<DistributionResultDTO?> Distribute(int blockId, DistributionInputDTO input)
        {
            var block = await context.StudyBlocks
                .Include(b => b.Groups)
                    .ThenInclude(g => g.Assignments)
                        .ThenInclude(a => a.Student)
                            .ThenInclude(s => s!.Categories)
                .FirstOrDefaultAsync(b => b.Id == blockId);

            if (block is null) return null;

            var excludedIds = (input.ExcludedCategoryIds ?? new List<int>()).Distinct().ToList();

            var usedIds = excludedIds.Append(input.EligibleCategoryId).Distinct().ToList();
            if (await context.VirtualCategories.CountAsync(c => usedIds.Contains(c.Id)) != usedIds.Count)
                throw new ArgumentException("Une des catégories n'existe pas");

            if (excludedIds.Contains(input.EligibleCategoryId))
                throw new ArgumentException("La catégorie à répartir ne peut pas être exclue");

            // étudiants concernés : ils ont la catégorie du bloc, aucune catégorie exclue (dispense, ...)
            // et pas encore de groupe dans ce bloc
            var students = await context.Students
                .Include(s => s.Categories)
                .Where(s => s.Categories.Any(c => c.Id == input.EligibleCategoryId))
                .Where(s => !s.Categories.Any(c => excludedIds.Contains(c.Id)))
                .Where(s => !s.Assignments.Any(a => a.Group!.StudyBlockId == blockId))
                .OrderBy(s => s.Matricule) // ordre de départ fixe, sinon le seed ne suffit pas à reproduire le résultat
                .ToListAsync();

            int seed = input.Seed ?? Random.Shared.Next();
            var random = new Random(seed);

            // On mélange, puis on place d'abord ceux qui ont le plus de catégories à équilibrer.
            // OrderByDescending garde l'ordre du mélange entre les étudiants à égalité.
            var ordered = students
                .OrderBy(s => random.Next())
                .ToList()
                .OrderByDescending(s => s.Categories.Count);

            var newAssignments = new List<Assignment>();
            var unplaced = new List<UnplacedStudentDTO>();

            foreach (var student in ordered)
            {
                // la catégorie du bloc n'est pas à équilibrer : tout le monde l'a
                var categoryIds = student.Categories
                    .Select(c => c.Id)
                    .Where(id => id != input.EligibleCategoryId)
                    .ToList();

                // parmi les groupes qui ont encore de la place, on prend celui qui a
                // 1) le moins d'étudiants avec les mêmes catégories
                // 2) puis le moins d'étudiants tout court
                var group = block.Groups
                    .Where(g => g.Assignments.Count < g.Capacity)
                    .OrderBy(g => g.Assignments.Sum(a => a.Student!.Categories.Count(c => categoryIds.Contains(c.Id))))
                    .ThenBy(g => g.Assignments.Count)
                    .ThenBy(g => g.Id)
                    .FirstOrDefault();

                if (group is null)
                {
                    unplaced.Add(new UnplacedStudentDTO(student.Id, $"{student.FirstName} {student.LastName}"));
                    continue;
                }

                var assignment = new Assignment { Student = student, Group = group };
                group.Assignments.Add(assignment); // compte directement pour l'étudiant suivant
                newAssignments.Add(assignment);
            }

            // un seul SaveChanges => toute la répartition est enregistrée, ou rien
            await context.SaveChangesAsync();

            return new DistributionResultDTO(seed, newAssignments.Select(a => Mapper.ToDTO(a)).ToList(), unplaced);
        }
    }
}
