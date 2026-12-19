using GroupSwitch.Business.Dtos;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.DataAccess;
using GroupSwitch.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Business.Services
{
    public class ChangeRequestService : IChangeRequestService
    {
        private readonly GroupSwitchContext context;
        private readonly IScheduleService scheduleService;
        private readonly INotificationService notificationService;

        public ChangeRequestService(GroupSwitchContext _context, IScheduleService _scheduleService,
                                    INotificationService _notificationService)
        {
            context = _context;
            scheduleService = _scheduleService;
            notificationService = _notificationService;
        }

        public async Task<List<ChangeRequestDTO>> List()
        {
            var requests = await RequestsWithDetails()
                .AsNoTracking()
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync();

            return requests.Select(r => Mapper.ToDTO(r)).ToList();
        }

        public async Task<List<ChangeRequestDTO>> ListByStudent(int studentId)
        {
            var requests = await RequestsWithDetails()
                .Where(r => r.StudentId == studentId)
                .AsNoTracking()
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync();

            return requests.Select(r => Mapper.ToDTO(r)).ToList();
        }

        public async Task<ChangeRequestDTO> Create(int studentId, ChangeRequestInputDTO newRequest)
        {
            // le motif libre est obligatoire
            if (string.IsNullOrWhiteSpace(newRequest.Reason))
                throw new ArgumentException("Le motif est obligatoire");

            var requestedGroup = await context.Groups.FirstOrDefaultAsync(g => g.Id == newRequest.RequestedGroupId);

            if (requestedGroup is null)
                throw new ArgumentException("Le groupe souhaité n'existe pas");

            // une demande concerne une affectation existante :
            // on cherche l'affectation de l'étudiant dans le bloc du groupe souhaité.
            // Comme ça le groupe actuel et le groupe souhaité sont forcément dans le même bloc.
            var assignment = await context.Assignments
                .FirstOrDefaultAsync(a => a.StudentId == studentId && a.Group!.StudyBlockId == requestedGroup.StudyBlockId);

            if (assignment is null)
                throw new ArgumentException("Vous n'avez pas d'affectation dans le bloc de ce groupe");

            if (assignment.GroupId == requestedGroup.Id)
                throw new ArgumentException("Vous êtes déjà dans ce groupe");

            // une seule demande en attente par bloc pour un étudiant
            var alreadyPending = await context.ChangeRequests.AnyAsync(r =>
                r.StudentId == studentId
                && r.Status == RequestStatus.Pending
                && r.CurrentGroup!.StudyBlockId == requestedGroup.StudyBlockId);

            if (alreadyPending)
                throw new ArgumentException("Vous avez déjà une demande en attente pour ce bloc");

            var request = new ChangeRequest
            {
                StudentId = studentId,
                CurrentGroupId = assignment.GroupId,
                RequestedGroupId = requestedGroup.Id,
                Reason = newRequest.Reason,
                Status = RequestStatus.Pending,
                CreatedAt = DateTime.UtcNow
            };

            context.ChangeRequests.Add(request);
            await context.SaveChangesAsync();

            // on recharge la demande avec toutes ses relations pour construire le DTO
            var created = await RequestsWithDetails().FirstAsync(r => r.Id == request.Id);

            var result = Mapper.ToDTO(created);
            await notificationService.RequestChanged(result); // après la réussite de l'opération

            return result;
        }

        public async Task<ChangeRequestDTO?> Accept(int id)
        {
            var request = await RequestsWithDetails().FirstOrDefaultAsync(r => r.Id == id);

            if (request is null) return null;

            // la demande peut-elle encore être traitée dans son état actuel ?
            if (request.Status != RequestStatus.Pending)
                throw new ArgumentException("Cette demande a déjà été traitée");

            // l'étudiant possède-t-il toujours l'affectation concernée ?
            var assignment = await context.Assignments
                .FirstOrDefaultAsync(a => a.StudentId == request.StudentId && a.GroupId == request.CurrentGroupId);

            if (assignment is null)
                throw new ArgumentException("L'étudiant n'est plus dans le groupe de départ");

            // le groupe souhaité appartient-il au bon bloc ?
            if (request.RequestedGroup!.StudyBlockId != request.CurrentGroup!.StudyBlockId)
                throw new ArgumentException("Le groupe souhaité n'est pas dans le même bloc");

            // le groupe souhaité a-t-il encore de la place ?
            var studentCount = await context.Assignments.CountAsync(a => a.GroupId == request.RequestedGroupId);
            if (studentCount >= request.RequestedGroup.Capacity)
                throw new ArgumentException("Le groupe souhaité est complet");

            // le changement ne peut pas ajouter de conflits d'horaire (calculé en C# avec les données Hyperplanning)
            var check = await scheduleService.CheckChange(request.StudentId, request.RequestedGroupId);
            if (check.ConflictsAfter > check.ConflictsBefore)
                throw new ArgumentException("Ce changement ajoute des conflits d'horaire pour l'étudiant");

            // seule l'affectation concernée est modifiée, les autres affectations de l'étudiant ne bougent pas
            assignment.GroupId = request.RequestedGroupId;
            request.Status = RequestStatus.Accepted;

            // Unit of Work : les 2 modifications sont envoyées ensemble, c'est tout ou rien
            await context.SaveChangesAsync();

            var result = Mapper.ToDTO(request);
            await notificationService.RequestChanged(result);

            return result;
        }

        public async Task<ChangeRequestDTO?> Refuse(int id)
        {
            var request = await RequestsWithDetails().FirstOrDefaultAsync(r => r.Id == id);

            if (request is null) return null;

            if (request.Status != RequestStatus.Pending)
                throw new ArgumentException("Cette demande a déjà été traitée");

            request.Status = RequestStatus.Refused;
            await context.SaveChangesAsync();

            var result = Mapper.ToDTO(request);
            await notificationService.RequestChanged(result);

            return result;
        }

        // une demande avec l'étudiant, le groupe actuel (+ son bloc) et le groupe souhaité
        private IQueryable<ChangeRequest> RequestsWithDetails()
        {
            return context.ChangeRequests
                .Include(r => r.Student)
                .Include(r => r.CurrentGroup)
                    .ThenInclude(g => g!.StudyBlock)
                .Include(r => r.RequestedGroup);
        }
    }
}
