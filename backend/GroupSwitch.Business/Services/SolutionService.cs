using GroupSwitch.Business.Dtos;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.DataAccess;
using GroupSwitch.Data.Models;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Text.RegularExpressions;
using Group = GroupSwitch.Data.Models.Group;

namespace GroupSwitch.Business.Services
{
    // Recherche de solutions pour une demande.
    // L'IA a seulement transformé le motif en critères. Ici c'est le C# qui vérifie chaque critère
    // avec les capacités et les horaires réels. Rien n'est modifié : le coordinateur décide.
    public class SolutionService : ISolutionService
    {
        private const string Satisfied = "Satisfied";
        private const string NotSatisfied = "NotSatisfied";
        private const string ToCheck = "ToCheck";

        private readonly GroupSwitchContext context;
        private readonly IAnalysisService analysisService;
        private readonly IScheduleService scheduleService;
        private readonly IExchangeService exchangeService;

        public SolutionService(GroupSwitchContext _context, IAnalysisService _analysisService,
                               IScheduleService _scheduleService, IExchangeService _exchangeService)
        {
            context = _context;
            analysisService = _analysisService;
            scheduleService = _scheduleService;
            exchangeService = _exchangeService;
        }

        public async Task<List<SolutionDTO>?> FindSolutions(int requestId)
        {
            var request = await context.ChangeRequests
                .Include(r => r.CurrentGroup)
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.Id == requestId);

            if (request is null) return null;

            if (request.Status != RequestStatus.Pending)
                throw new ArgumentException("Cette demande a déjà été traitée");

            // null si l'IA n'a pas été utilisée : la recherche fonctionne quand même, mais sans critères
            var analysis = await analysisService.Get(requestId);

            // tous les autres groupes du bloc sont des candidats
            var groups = await context.Groups
                .Include(g => g.Assignments)
                .Where(g => g.StudyBlockId == request.CurrentGroup!.StudyBlockId && g.Id != request.CurrentGroupId)
                .AsNoTracking()
                .ToListAsync();

            // un échange qui contient cette demande (il ne peut mener qu'au groupe souhaité)
            var exchange = (await exchangeService.FindProposals(request.CurrentGroup!.StudyBlockId))
                .FirstOrDefault(p => p.Moves.Any(m => m.RequestId == requestId));

            var solutions = new List<SolutionDTO>();

            foreach (var group in groups)
            {
                var checks = await CheckSchedule(request.StudentId, group, analysis);
                bool isRequested = group.Id == request.RequestedGroupId;
                int freePlaces = group.Capacity - group.Assignments.Count;

                var capacityCheck = new SolutionCheckDTO("Capacité", true,
                    freePlaces > 0 ? Satisfied : NotSatisfied,
                    $"{group.Assignments.Count} étudiants pour {group.Capacity} places");

                solutions.Add(CreateSolution("Direct", group, isRequested, checks.Prepend(capacityCheck), new List<ExchangeMoveDTO>()));

                if (isRequested && exchange is not null)
                {
                    var exchangeCheck = new SolutionCheckDTO("Capacité", true, Satisfied,
                        $"Échange entre {exchange.Moves.Count} étudiants : le nombre d'étudiants par groupe ne change pas");

                    solutions.Add(CreateSolution("Exchange", group, isRequested, checks.Prepend(exchangeCheck), exchange.Moves));
                }
            }

            // les meilleures d'abord : compatibles, puis le groupe souhaité, puis le plus de préférences respectées
            var order = new List<string> { "Compatible", ToCheck, "Incompatible" };

            return solutions
                .OrderBy(s => order.IndexOf(s.Verdict))
                .ThenByDescending(s => s.IsRequestedGroup)
                .ThenByDescending(s => s.Checks.Count(c => !c.Mandatory && c.Status == Satisfied))
                .ThenBy(s => s.GroupName)
                .Take(10)
                .ToList();
        }

        private static SolutionDTO CreateSolution(string type, Group group, bool isRequested,
                                                  IEnumerable<SolutionCheckDTO> checks, List<ExchangeMoveDTO> exchange)
        {
            var list = checks.ToList();
            var mandatory = list.Where(c => c.Mandatory).ToList();

            // Une préférence non respectée n'empêche pas la solution, elle est juste signalée.
            // Une contrainte impérative qu'on n'a pas pu vérifier => pas "Compatible" mais "ToCheck"
            string verdict = mandatory.Any(c => c.Status == NotSatisfied) ? "Incompatible"
                : mandatory.Any(c => c.Status == ToCheck) ? ToCheck
                : "Compatible";

            return new SolutionDTO(type, group.Id, group.Name, isRequested, verdict, list, exchange);
        }

        // vérifications d'horaire : conflits, puis chaque critère extrait par l'IA
        private async Task<List<SolutionCheckDTO>> CheckSchedule(int studentId, Group group, RequestAnalysisDTO? analysis)
        {
            var checks = new List<SolutionCheckDTO>();
            var change = await scheduleService.CheckChange(studentId, group.Id);

            // un conflit trouvé est certain, même si une partie des horaires manque.
            // Par contre, ne rien trouver ne prouve rien s'il manque des horaires.
            if (change.ConflictsAfter <= change.ConflictsBefore && !change.ScheduleKnown)
            {
                checks.Add(new SolutionCheckDTO("Conflits d'horaire", true, ToCheck,
                    "Il manque l'horaire Hyperplanning d'un des groupes de l'étudiant"));
            }
            else
            {
                checks.Add(new SolutionCheckDTO("Conflits d'horaire", true,
                    change.ConflictsAfter > change.ConflictsBefore ? NotSatisfied : Satisfied,
                    $"{change.ConflictsBefore} conflits à venir avant le changement, {change.ConflictsAfter} après"));
            }

            if (analysis is null) return checks;

            // Le programme ne sait vérifier que les plages horaires et les cours.
            // S'il y a plus de contraintes impératives que de critères, au moins une reste à lire par le coordinateur.
            int verifiable = analysis.AvoidSlots.Count(s => s.Mandatory) + analysis.Activities.Count(a => a.Mandatory);
            if (analysis.Constraints.Count > verifiable)
            {
                checks.Add(new SolutionCheckDTO("Contraintes impératives du motif", true, ToCheck,
                    "Non vérifiable par le programme : " + string.Join(", ", analysis.Constraints)));
            }

            var sessions = await scheduleService.GetSessionsWithGroup(studentId, group.Id);

            foreach (var slot in analysis.AvoidSlots)
                checks.Add(CheckSlot(slot, sessions, change.ScheduleKnown));

            foreach (var activity in analysis.Activities)
                checks.Add(CheckActivity(activity, sessions, change.ScheduleKnown));

            return checks;
        }

        // "éviter le mercredi après-midi" : y a-t-il une séance ce jour-là qui touche cette plage horaire ?
        private static SolutionCheckDTO CheckSlot(AvoidSlotDTO slot, List<CourseSession> sessions, bool scheduleKnown)
        {
            string label = $"Éviter le {slot.Day} de {slot.From} à {slot.To}";

            var day = AnalysisParser.Days[slot.Day];
            var from = AnalysisParser.ParseHour(slot.From).ToTimeSpan();
            var to = AnalysisParser.ParseHour(slot.To).ToTimeSpan();

            int count = sessions.Count(s => s.Start.DayOfWeek == day && s.Start.TimeOfDay < to && s.End.TimeOfDay > from);

            if (count == 0 && !scheduleKnown)
                return new SolutionCheckDTO(label, slot.Mandatory, ToCheck, "Il manque une partie des horaires");

            return new SolutionCheckDTO(label, slot.Mandatory,
                count == 0 ? Satisfied : NotSatisfied,
                $"{count} séances à venir dans cette plage");
        }

        // "je dois pouvoir suivre ce cours" : il doit être dans l'horaire et ne chevaucher aucun autre cours
        private static SolutionCheckDTO CheckActivity(ActivityCriterionDTO activity, List<CourseSession> sessions, bool scheduleKnown)
        {
            string label = $"Pouvoir suivre {activity.Name}";

            var courses = sessions.Where(s => SameCourse(s.Subject, activity.Name)).ToList();

            // pas trouvé ne veut pas dire impossible : l'étudiant a peut-être écrit le nom autrement
            if (courses.Count == 0)
                return new SolutionCheckDTO(label, activity.Mandatory, ToCheck, "Cours introuvable dans l'horaire à venir");

            int count = ConflictFinder.Find(sessions).Count(c => courses.Contains(c.First) || courses.Contains(c.Second));

            if (count == 0 && !scheduleKnown)
                return new SolutionCheckDTO(label, activity.Mandatory, ToCheck, "Il manque une partie des horaires");

            return new SolutionCheckDTO(label, activity.Mandatory,
                count == 0 ? Satisfied : NotSatisfied,
                $"{courses.Count} séances à venir, {count} conflits");
        }

        // compare sans tenir compte des majuscules ni des accents
        private static bool SameCourse(string subject, string name)
        {
            name = Regex.Replace(name, @"^\s*cours\s+(de la |de l['’]|des |de |du |d['’])?", "", RegexOptions.IgnoreCase);
            return CultureInfo.InvariantCulture.CompareInfo
                .IndexOf(subject, name, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
        }
    }
}
