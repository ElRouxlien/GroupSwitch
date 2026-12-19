namespace GroupSwitch.Business.Dtos
{
    // Les DTO sont les objets échangés avec le frontend en JSON.
    // On ne renvoie pas directement les classes EF : ça évite les boucles (Student -> Assignment -> Student ...)
    // et ça limite les données renvoyées au strict nécessaire.

    // ----- étudiants -----
    public record StudentDTO(int Id, string Matricule, string FirstName, string LastName, string? Email,
                             List<AssignmentDTO> Assignments, List<CategoryDTO> Categories);

    public record StudentInputDTO(string Matricule, string FirstName, string LastName, string? Email);

    // ----- blocs et groupes -----
    public record StudyBlockDTO(int Id, string Name, string? ScheduleName, DateTime? ScheduleUpdatedAt, List<GroupDTO> Groups);

    public record StudyBlockInputDTO(string Name, string? ScheduleName = null);

    // StudentCount = nombre d'étudiants actuellement dans le groupe (pas de données personnelles)
    public record GroupDTO(int Id, string Name, string? ScheduleName, int Capacity, int StudentCount, int StudyBlockId);

    // ScheduleName : nom du bloc (la promotion) ou du groupe dans Hyperplanning
    public record GroupInputDTO(string Name, int Capacity, string? ScheduleName = null);

    // ----- affectations -----
    public record AssignmentDTO(int Id, int StudentId, int GroupId, string GroupName, int StudyBlockId, string StudyBlockName);

    public record AssignDTO(int StudentId, int GroupId);

    // ----- catégories virtuelles -----
    public record CategoryDTO(int Id, string Name);

    public record CategoryInputDTO(string Name);

    // ----- demandes de changement -----
    public record ChangeRequestDTO(int Id, int StudentId, string StudentName, int StudyBlockId, string StudyBlockName,
                                   int CurrentGroupId, string CurrentGroupName,
                                   int RequestedGroupId, string RequestedGroupName,
                                   string Reason, string Status, DateTime CreatedAt);

    // l'étudiant n'envoie que le groupe souhaité et le motif : son identité vient du token, pas du body
    public record ChangeRequestInputDTO(int RequestedGroupId, string Reason);

    // ----- échange en chaîne -----
    // un déplacement de la proposition : l'étudiant passe du groupe From (avant) au groupe To (après)
    public record ExchangeMoveDTO(int RequestId, int StudentId, string StudentName,
                                  int FromGroupId, string FromGroupName,
                                  int ToGroupId, string ToGroupName);

    // une proposition = un cycle de demandes dans un même bloc
    public record ExchangeProposalDTO(int StudyBlockId, string StudyBlockName, List<ExchangeMoveDTO> Moves);

    // le coordinateur valide une proposition en renvoyant les id des demandes qui la composent
    public record ApplyExchangeDTO(List<int> RequestIds);

    // ----- comptes -----
    public record UserLoginDTO(string Username, string Password);

    public record UserInputDTO(string Username, string Password, string Role, int? StudentId);

    public record UserDTO(int Id, string Username, string Role, int? StudentId);
}

namespace GroupSwitch.Business.Dtos
{
    // ----- import CSV -----
    // une ligne refusée : son numéro dans le fichier et la raison
    public record ImportErrorDTO(int Line, string Message);

    public record ImportReportDTO(int ImportedCount, List<ImportErrorDTO> Errors);

    // ----- export -----
    public record ExportFileDTO(string FileName, byte[] Content);

    // ----- répartition initiale -----
    // EligibleCategoryId : catégorie des étudiants concernés par le bloc (ex : B2)
    // ExcludedCategoryIds : catégories à ne pas répartir (ex : dispense externe)
    // Seed : facultatif, la même valeur redonne la même répartition
    public record DistributionInputDTO(int EligibleCategoryId, List<int>? ExcludedCategoryIds, int? Seed);

    public record UnplacedStudentDTO(int StudentId, string StudentName);

    public record DistributionResultDTO(int Seed, List<AssignmentDTO> Assignments, List<UnplacedStudentDTO> Unplaced);

    // ----- analyse IA du motif -----
    // Constraints, Preferences, ... sont des textes à lire par le coordinateur.
    // Activities et AvoidSlots sont les critères utilisables par le programme dans la recherche de solutions.
    public record RequestAnalysisDTO(string Summary, List<string> Constraints, List<string> Preferences,
                                     List<ActivityCriterionDTO> Activities, List<AvoidSlotDTO> AvoidSlots,
                                     List<string> PointsToCheck, List<string> MissingInformation);

    // un cours que l'étudiant veut pouvoir suivre. Mandatory : true = contrainte impérative, false = préférence
    public record ActivityCriterionDTO(string Name, bool Mandatory);

    // un moment de la semaine à éviter (ex : mercredi de 12:00 à 18:00)
    public record AvoidSlotDTO(string Day, string From, string To, bool Mandatory);

    // Analysis est null si l'IA n'a pas répondu correctement, dans ce cas Error explique pourquoi
    public record AnalysisResultDTO(RequestAnalysisDTO? Analysis, string? Error);

    // ----- horaires -----
    public record SessionDTO(int Id, string StudyBlockName, string Subject, string? GroupName, string Teacher, string Room,
                             DateTime Start, DateTime End);

    // 2 séances qui se chevauchent
    public record ConflictDTO(SessionDTO First, SessionDTO Second);

    public record ScheduleRefreshDTO(int SessionCount, DateTime UpdatedAt);

    // Effet d'un changement de groupe sur l'horaire complet de l'étudiant (tous ses blocs).
    // ScheduleKnown = false si l'horaire d'un des blocs de l'étudiant n'a pas été récupéré,
    // ou si un de ses groupes n'est pas retrouvé dans Hyperplanning
    public record ChangeCheckDTO(bool ScheduleKnown, int ConflictsBefore, int ConflictsAfter, List<ConflictDTO> NewConflicts);

    // ----- recherche de solutions -----
    // une vérification faite par le backend. Status : Satisfied, NotSatisfied ou ToCheck
    public record SolutionCheckDTO(string Label, bool Mandatory, string Status, string Detail);

    // Type : Direct (place libre) ou Exchange (échange avec d'autres étudiants)
    // Verdict : Compatible, ToCheck ou Incompatible
    public record SolutionDTO(string Type, int GroupId, string GroupName, bool IsRequestedGroup, string Verdict,
                              List<SolutionCheckDTO> Checks, List<ExchangeMoveDTO> Exchange);
}
