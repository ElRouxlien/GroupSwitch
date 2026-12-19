using GroupSwitch.Business.Dtos;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.DataAccess;
using GroupSwitch.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Business.Services
{
    public class AssignmentService : IAssignmentService
    {
        private readonly GroupSwitchContext context;

        public AssignmentService(GroupSwitchContext _context)
        {
            context = _context;
        }

        public async Task<List<AssignmentDTO>> ListByStudent(int studentId)
        {
            var assignments = await context.Assignments
                .Include(a => a.Group)
                    .ThenInclude(g => g!.StudyBlock)
                .Where(a => a.StudentId == studentId)
                .AsNoTracking()
                .ToListAsync();

            return assignments.Select(a => Mapper.ToDTO(a)).ToList();
        }

        // Affecte un étudiant à un groupe.
        // S'il a déjà un groupe dans ce bloc, on change de groupe. Sinon on crée une nouvelle affectation.
        // Dans les 2 cas ses affectations dans les autres blocs ne sont pas touchées.
        public async Task<AssignmentDTO> Assign(int studentId, int groupId)
        {
            if (!await context.Students.AnyAsync(s => s.Id == studentId))
                throw new ArgumentException("Cet étudiant n'existe pas");

            var group = await context.Groups
                .Include(g => g.StudyBlock)
                .FirstOrDefaultAsync(g => g.Id == groupId);

            if (group is null)
                throw new ArgumentException("Ce groupe n'existe pas");

            // règle métier : pour un même bloc, un étudiant n'a qu'un seul groupe
            // => on cherche son affectation actuelle dans le bloc du groupe demandé
            var assignment = await context.Assignments
                .Include(a => a.Group)
                    .ThenInclude(g => g!.StudyBlock)
                .FirstOrDefaultAsync(a => a.StudentId == studentId && a.Group!.StudyBlockId == group.StudyBlockId);

            // il est déjà dans ce groupe => rien à faire
            if (assignment is not null && assignment.GroupId == groupId)
                return Mapper.ToDTO(assignment);

            // règle métier : la capacité maximale d'un groupe ne peut pas être dépassée
            var studentCount = await context.Assignments.CountAsync(a => a.GroupId == groupId);
            if (studentCount >= group.Capacity)
                throw new ArgumentException("Ce groupe est complet");

            if (assignment is null)
            {
                assignment = new Assignment { StudentId = studentId, Group = group };
                context.Assignments.Add(assignment);
            }
            else
            {
                assignment.Group = group; // seule cette affectation est modifiée
            }

            await context.SaveChangesAsync();

            return Mapper.ToDTO(assignment);
        }

        public async Task<bool> Delete(int id)
        {
            var oldAssignment = await context.Assignments.FirstOrDefaultAsync(a => a.Id == id);

            if (oldAssignment is null) return false;

            context.Assignments.Remove(oldAssignment);
            await context.SaveChangesAsync();

            return true;
        }
    }
}
