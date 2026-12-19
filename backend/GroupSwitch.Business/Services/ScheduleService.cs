using GroupSwitch.Business.Dtos;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Business.Scraping;
using GroupSwitch.Data.DataAccess;
using GroupSwitch.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Business.Services
{
    // Horaires des étudiants et conflits, à partir des séances récupérées depuis Hyperplanning
    public class ScheduleService : IScheduleService
    {
        private readonly GroupSwitchContext context;
        private readonly IScheduleScraper scraper;

        public ScheduleService(GroupSwitchContext _context, IScheduleScraper _scraper)
        {
            context = _context;
            scraper = _scraper;
        }

        public async Task<ScheduleRefreshDTO?> Refresh(int blockId)
        {
            var block = await context.StudyBlocks.FirstOrDefaultAsync(b => b.Id == blockId);

            if (block is null) return null;

            if (block.ScheduleName is null)
                throw new ArgumentException("Le nom de la promotion Hyperplanning n'est pas configuré pour ce bloc");

            var scraped = await scraper.Scrape(block.ScheduleName);

            // on garde les anciens horaires plutôt que de les remplacer par rien
            if (scraped.Count == 0)
                throw new ScheduleUnavailableException("Hyperplanning n'a renvoyé aucun cours");

            var oldSessions = await context.CourseSessions.Where(s => s.StudyBlockId == blockId).ToListAsync();
            context.CourseSessions.RemoveRange(oldSessions);

            foreach (var session in scraped)
            {
                // pas de groupe => toute la promotion (null). Sinon une ligne par groupe.
                var groupNames = session.Groups.Count == 0
                    ? new List<string?> { null }
                    : session.Groups.Distinct().Select(g => (string?)g).ToList();

                foreach (var groupName in groupNames)
                {
                    context.CourseSessions.Add(new CourseSession
                    {
                        StudyBlockId = blockId,
                        Subject = session.Subject,
                        GroupName = groupName,
                        Teacher = session.Teacher,
                        Room = session.Room,
                        Start = session.Start,
                        End = session.End
                    });
                }
            }

            block.ScheduleUpdatedAt = DateTime.UtcNow;

            // un seul SaveChanges : les anciennes séances sont remplacées en une fois
            await context.SaveChangesAsync();

            return new ScheduleRefreshDTO(scraped.Count, block.ScheduleUpdatedAt.Value);
        }

        public async Task<List<SessionDTO>> ListByBlock(int blockId)
        {
            var sessions = await context.CourseSessions
                .Include(s => s.StudyBlock)
                .Where(s => s.StudyBlockId == blockId)
                .AsNoTracking()
                .OrderBy(s => s.Start)
                .ToListAsync();

            return sessions.Select(s => Mapper.ToDTO(s)).ToList();
        }

        public async Task<List<SessionDTO>> ListByStudent(int studentId)
        {
            var sessions = await GetSessions(await GetGroups(studentId));

            return sessions.Select(s => Mapper.ToDTO(s)).ToList();
        }

        public async Task<List<ConflictDTO>> FindConflicts(int studentId)
        {
            var sessions = await GetSessions(await GetGroups(studentId));

            return ToDTO(ConflictFinder.Find(sessions));
        }

        public async Task<ChangeCheckDTO> CheckChange(int studentId, int newGroupId)
        {
            var newGroup = await context.Groups
                .Include(g => g.StudyBlock)
                .AsNoTracking()
                .FirstOrDefaultAsync(g => g.Id == newGroupId);

            if (newGroup is null)
                throw new ArgumentException("Ce groupe n'existe pas");

            // seules les séances à venir comptent : on ne peut plus rien changer au passé
            var before = Upcoming(await GetSessions(await GetGroups(studentId)));
            var after = await GetSessionsWithGroup(studentId, newGroupId);

            var conflictsBefore = ConflictFinder.Find(before);
            var conflictsAfter = ConflictFinder.Find(after);

            // les conflits entre 2 cours communs existent avant ET après : ils ne viennent pas du changement
            var oldKeys = conflictsBefore.Select(c => (c.First.Id, c.Second.Id)).ToHashSet();
            var newConflicts = conflictsAfter.Where(c => !oldKeys.Contains((c.First.Id, c.Second.Id))).ToList();

            // l'horaire n'est connu que s'il l'est pour TOUS les blocs de l'étudiant, pas seulement celui du changement
            bool scheduleKnown = true;
            foreach (var group in await GetGroupsWith(studentId, newGroup))
            {
                if (!await IsScheduleKnown(group)) scheduleKnown = false;
            }

            return new ChangeCheckDTO(
                scheduleKnown,
                conflictsBefore.Count,
                conflictsAfter.Count,
                ToDTO(newConflicts));
        }

        public async Task<List<CourseSession>> GetSessionsWithGroup(int studentId, int newGroupId)
        {
            var newGroup = await context.Groups.AsNoTracking().FirstAsync(g => g.Id == newGroupId);

            return Upcoming(await GetSessions(await GetGroupsWith(studentId, newGroup)));
        }

        // les groupes de l'étudiant après le changement :
        // on remplace uniquement le groupe du même bloc, ses autres blocs ne bougent pas
        private async Task<List<Group>> GetGroupsWith(int studentId, Group newGroup)
        {
            return (await GetGroups(studentId))
                .Where(g => g.StudyBlockId != newGroup.StudyBlockId)
                .Append(newGroup)
                .ToList();
        }

        // Connaît-on vraiment l'horaire de ce groupe ? Aucune séance trouvée ne veut pas dire aucun cours.
        private async Task<bool> IsScheduleKnown(Group group)
        {
            // horaires jamais récupérés pour ce bloc
            if (!await context.StudyBlocks.AnyAsync(b => b.Id == group.StudyBlockId && b.ScheduleUpdatedAt != null))
                return false;

            var groupNames = await context.CourseSessions
                .Where(s => s.StudyBlockId == group.StudyBlockId && s.GroupName != null)
                .Select(s => s.GroupName)
                .Distinct()
                .ToListAsync();

            // soit le bloc n'est pas divisé en groupes, soit on doit y retrouver le nom du groupe
            return groupNames.Count == 0 || groupNames.Contains(group.ScheduleName);
        }

        // les groupes de l'étudiant, tous blocs confondus
        private async Task<List<Group>> GetGroups(int studentId)
        {
            return await context.Assignments
                .Where(a => a.StudentId == studentId)
                .Select(a => a.Group!)
                .AsNoTracking()
                .ToListAsync();
        }

        // séances communes au bloc (GroupName null) + séances du groupe
        private async Task<List<CourseSession>> GetSessions(List<Group> groups)
        {
            var sessions = new List<CourseSession>();

            foreach (var group in groups)
            {
                sessions.AddRange(await context.CourseSessions
                    .Include(s => s.StudyBlock)
                    .Where(s => s.StudyBlockId == group.StudyBlockId
                        && (s.GroupName == null || s.GroupName == group.ScheduleName))
                    .AsNoTracking()
                    .ToListAsync());
            }

            return sessions.OrderBy(s => s.Start).ToList();
        }

        private static List<CourseSession> Upcoming(List<CourseSession> sessions)
        {
            return sessions.Where(s => s.End > DateTime.Now).ToList();
        }

        private static List<ConflictDTO> ToDTO(List<(CourseSession First, CourseSession Second)> conflicts)
        {
            return conflicts.Select(c => new ConflictDTO(Mapper.ToDTO(c.First), Mapper.ToDTO(c.Second))).ToList();
        }
    }
}
