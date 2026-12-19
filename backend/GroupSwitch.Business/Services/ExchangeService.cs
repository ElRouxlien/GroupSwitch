using GroupSwitch.Business.Dtos;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.DataAccess;
using GroupSwitch.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Business.Services
{
    // Echange en chaîne.
    // Exemple : Patrick veut passer de A à B, Bob de B à C et Carlo de C à A.
    // Aucun changement direct n'est possible si les groupes sont complets,
    // mais si les 3 bougent en même temps chaque groupe perd 1 étudiant et en gagne 1.
    public class ExchangeService : IExchangeService
    {
        private readonly GroupSwitchContext context;
        private readonly IScheduleService scheduleService;
        private readonly INotificationService notificationService;

        public ExchangeService(GroupSwitchContext _context, IScheduleService _scheduleService,
                               INotificationService _notificationService)
        {
            context = _context;
            scheduleService = _scheduleService;
            notificationService = _notificationService;
        }

        public async Task<List<ExchangeProposalDTO>> FindProposals(int blockId)
        {
            // les demandes en attente du bloc, de la plus ancienne à la plus récente
            var requests = await RequestsWithDetails()
                .Where(r => r.Status == RequestStatus.Pending && r.CurrentGroup!.StudyBlockId == blockId)
                .AsNoTracking()
                .OrderBy(r => r.CreatedAt)
                .ToListAsync();

            // on retire les demandes qui ne pourraient pas être appliquées :
            // l'étudiant a changé de groupe entre-temps, ou le changement ajoute des conflits d'horaire
            var pending = new List<ChangeRequest>();
            foreach (var request in requests)
            {
                bool stillInGroup = await context.Assignments
                    .AnyAsync(a => a.StudentId == request.StudentId && a.GroupId == request.CurrentGroupId);

                if (stillInGroup && !await AddsConflicts(request))
                    pending.Add(request);
            }

            var proposals = new List<ExchangeProposalDTO>();

            // on cherche un cycle à partir de chaque demande
            foreach (var start in pending.ToList())
            {
                // cette demande a déjà été placée dans une proposition précédente
                if (!pending.Contains(start)) continue;

                var cycle = new List<ChangeRequest> { start };

                if (SearchCycle(cycle, pending))
                {
                    // une demande ne peut servir que dans une seule proposition
                    pending.RemoveAll(r => cycle.Contains(r));

                    var moves = cycle.Select(r => new ExchangeMoveDTO(
                        r.Id, r.StudentId, $"{r.Student!.FirstName} {r.Student.LastName}",
                        r.CurrentGroupId, r.CurrentGroup!.Name,
                        r.RequestedGroupId, r.RequestedGroup!.Name)).ToList();

                    proposals.Add(new ExchangeProposalDTO(blockId, start.CurrentGroup!.StudyBlock!.Name, moves));
                }
            }

            return proposals;
        }

        // Recherche récursive d'un cycle simple.
        // cycle contient le chemin en cours : A->B, B->C, ...
        // On cherche une demande qui part du groupe où la dernière arrive, jusqu'à revenir au groupe de départ.
        private bool SearchCycle(List<ChangeRequest> cycle, List<ChangeRequest> pending)
        {
            var first = cycle.First();
            var last = cycle.Last();

            // la dernière demande arrive dans le groupe de départ => le cycle est fermé
            if (last.RequestedGroupId == first.CurrentGroupId) return true;

            // les demandes qui peuvent continuer le chemin :
            // elles partent du groupe d'arrivée, et ce groupe n'est pas déjà un point de départ dans le chemin
            // (cycle simple : chaque groupe et chaque demande n'apparaissent qu'une fois)
            var candidates = pending
                .Where(r => r.CurrentGroupId == last.RequestedGroupId)
                .Where(r => !cycle.Any(c => c.CurrentGroupId == r.CurrentGroupId))
                .ToList();

            foreach (var next in candidates)
            {
                cycle.Add(next);

                if (SearchCycle(cycle, pending)) return true;

                cycle.Remove(next); // cul-de-sac : on revient en arrière et on essaie le candidat suivant
            }

            return false;
        }

        public async Task<List<ChangeRequestDTO>> Apply(List<int> requestIds)
        {
            if (requestIds is null || requestIds.Count < 2)
                throw new ArgumentException("Un échange concerne au moins 2 demandes");

            // une même demande ne peut pas être utilisée plusieurs fois
            if (requestIds.Distinct().Count() != requestIds.Count)
                throw new ArgumentException("Une demande apparaît plusieurs fois dans l'échange");

            var requests = await RequestsWithDetails()
                .Where(r => requestIds.Contains(r.Id))
                .ToListAsync();

            if (requests.Count != requestIds.Count)
                throw new ArgumentException("Une des demandes n'existe pas");

            // les demandes peuvent-elles encore être traitées ?
            if (requests.Any(r => r.Status != RequestStatus.Pending))
                throw new ArgumentException("Une des demandes a déjà été traitée");

            // un échange concerne des groupes d'un même bloc
            var blockId = requests.First().CurrentGroup!.StudyBlockId;
            if (requests.Any(r => r.CurrentGroup!.StudyBlockId != blockId || r.RequestedGroup!.StudyBlockId != blockId))
                throw new ArgumentException("Toutes les demandes doivent concerner le même bloc");

            // On ne fait pas confiance à la liste reçue : on revérifie que c'est bien un cycle.
            // Chaque groupe doit apparaître exactement 1 fois comme départ et 1 fois comme arrivée,
            // ainsi chaque groupe perd 1 étudiant et en gagne 1 : les capacités restent respectées.
            var fromGroups = requests.Select(r => r.CurrentGroupId).OrderBy(id => id).ToList();
            var toGroups = requests.Select(r => r.RequestedGroupId).OrderBy(id => id).ToList();

            if (fromGroups.Distinct().Count() != requests.Count || !fromGroups.SequenceEqual(toGroups))
                throw new ArgumentException("Ces demandes ne forment pas un cycle d'échange");

            foreach (var request in requests)
            {
                if (await AddsConflicts(request))
                    throw new ArgumentException($"L'échange ajoute des conflits d'horaire pour {request.Student!.FirstName} {request.Student.LastName}");
            }

            // Transaction : tout est appliqué ou rien du tout
            using var transaction = await context.Database.BeginTransactionAsync();
            try
            {
                foreach (var request in requests)
                {
                    // l'étudiant possède-t-il toujours l'affectation concernée ?
                    var assignment = await context.Assignments
                        .FirstOrDefaultAsync(a => a.StudentId == request.StudentId && a.GroupId == request.CurrentGroupId);

                    if (assignment is null)
                        throw new ArgumentException($"{request.Student!.FirstName} {request.Student.LastName} n'est plus dans le groupe de départ");

                    // seule l'affectation concernée est modifiée
                    assignment.GroupId = request.RequestedGroupId;
                    request.Status = RequestStatus.Accepted;

                    await context.SaveChangesAsync();
                }

                await transaction.CommitAsync();
            }
            catch (Exception)
            {
                // une erreur au milieu => on annule tout ce qui a déjà été fait dans la transaction
                await transaction.RollbackAsync();
                throw;
            }

            // après le Commit : si l'échange avait échoué, personne n'aurait été prévenu
            var result = requests.Select(r => Mapper.ToDTO(r)).ToList();
            foreach (var request in result)
                await notificationService.RequestChanged(request);

            return result;
        }

        private async Task<bool> AddsConflicts(ChangeRequest request)
        {
            var check = await scheduleService.CheckChange(request.StudentId, request.RequestedGroupId);
            return check.ConflictsAfter > check.ConflictsBefore;
        }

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
