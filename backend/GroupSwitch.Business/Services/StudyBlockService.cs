using GroupSwitch.Business.Dtos;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.DataAccess;
using GroupSwitch.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Business.Services
{
    public class StudyBlockService : IStudyBlockService
    {
        private readonly GroupSwitchContext context;

        public StudyBlockService(GroupSwitchContext _context)
        {
            context = _context;
        }

        public async Task<List<StudyBlockDTO>> List()
        {
            var blocks = await context.StudyBlocks
                .Include(b => b.Groups)
                    .ThenInclude(g => g.Assignments) // pour compter les étudiants de chaque groupe
                .AsNoTracking()
                .OrderBy(b => b.Name)
                .ToListAsync();

            return blocks.Select(b => Mapper.ToDTO(b)).ToList();
        }

        public async Task<StudyBlockDTO?> Get(int id)
        {
            var block = await context.StudyBlocks
                .Include(b => b.Groups)
                    .ThenInclude(g => g.Assignments)
                .FirstOrDefaultAsync(b => b.Id == id);

            if (block is null) return null;

            return Mapper.ToDTO(block);
        }

        public async Task<StudyBlockDTO> Create(StudyBlockInputDTO newBlock)
        {
            if (string.IsNullOrWhiteSpace(newBlock.Name))
                throw new ArgumentException("Le nom du bloc est obligatoire");

            var block = new StudyBlock { Name = newBlock.Name, ScheduleName = CleanName(newBlock.ScheduleName) };

            context.StudyBlocks.Add(block);
            await context.SaveChangesAsync();

            return Mapper.ToDTO(block);
        }

        public async Task<StudyBlockDTO?> Update(int id, StudyBlockInputDTO newBlock)
        {
            if (string.IsNullOrWhiteSpace(newBlock.Name))
                throw new ArgumentException("Le nom du bloc est obligatoire");

            var oldBlock = await context.StudyBlocks
                .Include(b => b.Groups)
                    .ThenInclude(g => g.Assignments)
                .FirstOrDefaultAsync(b => b.Id == id);

            if (oldBlock is null) return null;

            var scheduleName = CleanName(newBlock.ScheduleName);
            if (scheduleName != oldBlock.ScheduleName)
            {
                // autre promotion => les séances déjà récupérées ne sont plus les bonnes
                var oldSessions = await context.CourseSessions.Where(s => s.StudyBlockId == id).ToListAsync();
                context.CourseSessions.RemoveRange(oldSessions);
                oldBlock.ScheduleUpdatedAt = null;
            }

            oldBlock.Name = newBlock.Name;
            oldBlock.ScheduleName = scheduleName;
            await context.SaveChangesAsync();

            return Mapper.ToDTO(oldBlock);
        }

        public async Task<GroupDTO?> CreateGroup(int blockId, GroupInputDTO newGroup)
        {
            Validate(newGroup);

            var block = await context.StudyBlocks.FirstOrDefaultAsync(b => b.Id == blockId);

            if (block is null) return null;

            var group = new Group
            {
                Name = newGroup.Name,
                Capacity = newGroup.Capacity,
                ScheduleName = CleanName(newGroup.ScheduleName),
                StudyBlock = block // on travaille avec la relation C#, EF s'occupe de la clé étrangère
            };

            context.Groups.Add(group);
            await context.SaveChangesAsync();

            return Mapper.ToDTO(group);
        }

        public async Task<GroupDTO?> UpdateGroup(int groupId, GroupInputDTO newGroup)
        {
            Validate(newGroup);

            var oldGroup = await context.Groups
                .Include(g => g.Assignments)
                .FirstOrDefaultAsync(g => g.Id == groupId);

            if (oldGroup is null) return null;

            // règle métier : la capacité ne peut pas descendre sous le nombre d'étudiants déjà dans le groupe
            if (newGroup.Capacity < oldGroup.Assignments.Count)
                throw new ArgumentException($"Il y a déjà {oldGroup.Assignments.Count} étudiants dans ce groupe");

            oldGroup.Name = newGroup.Name;
            oldGroup.Capacity = newGroup.Capacity;
            oldGroup.ScheduleName = CleanName(newGroup.ScheduleName);
            await context.SaveChangesAsync();

            return Mapper.ToDTO(oldGroup);
        }

        // un champ laissé vide dans le formulaire = pas configuré
        private static string? CleanName(string? name) => string.IsNullOrWhiteSpace(name) ? null : name.Trim();

        private void Validate(GroupInputDTO group)
        {
            if (string.IsNullOrWhiteSpace(group.Name))
                throw new ArgumentException("Le nom du groupe est obligatoire");

            if (group.Capacity < 1)
                throw new ArgumentException("La capacité doit être d'au moins 1");
        }
    }
}
