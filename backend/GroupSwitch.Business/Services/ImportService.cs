using GroupSwitch.Business.Dtos;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.DataAccess;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Business.Services
{
    // Import des 3 fichiers CSV : étudiants, groupes, affectations (dans cet ordre).
    // Ils sont liés par des identifiants stables : le matricule, le nom du bloc et le nom du groupe.
    // On réutilise les autres services => les mêmes règles métier s'appliquent qu'en encodant à la main.
    public class ImportService : IImportService
    {
        private readonly GroupSwitchContext context;
        private readonly IStudentService studentService;
        private readonly IStudyBlockService blockService;
        private readonly IAssignmentService assignmentService;

        public ImportService(GroupSwitchContext _context, IStudentService _studentService,
                             IStudyBlockService _blockService, IAssignmentService _assignmentService)
        {
            context = _context;
            studentService = _studentService;
            blockService = _blockService;
            assignmentService = _assignmentService;
        }

        // Matricule;Nom;Prenom;Email;Categories   (plusieurs catégories séparées par |)
        public async Task<ImportReportDTO> ImportStudents(Stream file)
        {
            var categories = await context.VirtualCategories.AsNoTracking().ToListAsync();

            return await Import(file, "Matricule;Nom;Prenom;Email;Categories", async values =>
            {
                // on vérifie les catégories AVANT de créer l'étudiant, sinon il serait importé à moitié
                var categoryIds = new List<int>();
                foreach (var name in values[4].Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    var category = categories.FirstOrDefault(c => SameName(c.Name, name));
                    if (category is null)
                        throw new ArgumentException($"Catégorie inconnue : {name}");
                    categoryIds.Add(category.Id);
                }

                var email = values[3] == "" ? null : values[3];
                var student = await studentService.Create(new StudentInputDTO(values[0], values[2], values[1], email));

                if (categoryIds.Count > 0)
                    await studentService.SetCategories(student.Id, categoryIds);
            });
        }

        // Bloc;Groupe;Capacite;PromotionHyperplanning;GroupeHyperplanning
        // Le bloc est créé s'il n'existe pas encore. Les 2 dernières valeurs sont facultatives.
        public async Task<ImportReportDTO> ImportGroups(Stream file)
        {
            return await Import(file, "Bloc;Groupe;Capacite;PromotionHyperplanning;GroupeHyperplanning", async values =>
            {
                if (values[0] == "" || values[1] == "")
                    throw new ArgumentException("Le bloc et le groupe sont obligatoires");

                if (!int.TryParse(values[2], out int capacity) || capacity < 1)
                    throw new ArgumentException($"Capacité invalide : {values[2]}");

                var block = (await blockService.List()).FirstOrDefault(b => SameName(b.Name, values[0]));

                if (block is null)
                    block = await blockService.Create(new StudyBlockInputDTO(values[0], values[3]));

                if (block.Groups.Any(g => SameName(g.Name, values[1])))
                    throw new ArgumentException($"Doublon : le groupe {values[1]} existe déjà dans le bloc {values[0]}");

                await blockService.CreateGroup(block.Id, new GroupInputDTO(values[1], capacity, values[4]));
            });
        }

        // Matricule;Bloc;Groupe
        public async Task<ImportReportDTO> ImportAssignments(Stream file)
        {
            var blocks = await blockService.List();

            return await Import(file, "Matricule;Bloc;Groupe", async values =>
            {
                var student = await context.Students.AsNoTracking().FirstOrDefaultAsync(s => s.Matricule == values[0]);
                if (student is null)
                    throw new ArgumentException($"Matricule inconnu : {values[0]}");

                var block = blocks.FirstOrDefault(b => SameName(b.Name, values[1]));
                if (block is null)
                    throw new ArgumentException($"Bloc inconnu : {values[1]}");

                var group = block.Groups.FirstOrDefault(g => SameName(g.Name, values[2]));
                if (group is null)
                    throw new ArgumentException($"Groupe inconnu dans le bloc {values[1]} : {values[2]}");

                // Assign change de groupe un étudiant déjà affecté. Un import ne doit pas déplacer
                // quelqu'un sans prévenir => on le signale comme doublon
                if (await context.Assignments.AnyAsync(a => a.StudentId == student.Id && a.Group!.StudyBlockId == block.Id))
                    throw new ArgumentException($"Doublon : {values[0]} a déjà un groupe dans le bloc {values[1]}");

                await assignmentService.Assign(student.Id, group.Id);
            });
        }

        // Partie commune aux 3 imports : lit le fichier et exécute importLine pour chaque ligne.
        // Une ligne refusée est ajoutée au rapport et on continue avec la suivante.
        private async Task<ImportReportDTO> Import(Stream file, string header, Func<List<string>, Task> importLine)
        {
            using var reader = new StreamReader(file); // UTF-8 par défaut, avec ou sans BOM
            var text = await reader.ReadToEndAsync();

            // \uFFFD = caractère mis par .NET quand les octets ne sont pas de l'UTF-8 valide
            if (text.Contains('\uFFFD'))
                throw new ArgumentException("Le fichier doit être encodé en UTF-8");

            var lines = text.Split('\n');

            if (!SameName(lines[0].Trim(), header))
                throw new ArgumentException($"La première ligne doit être : {header}");

            int columnCount = header.Split(Csv.Separator).Length;
            int importedCount = 0;
            var errors = new List<ImportErrorDTO>();

            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;

                int lineNumber = i + 1; // dans un tableur la première ligne est la 1
                var values = Csv.ReadLine(lines[i]);

                if (values is null || values.Count != columnCount)
                {
                    errors.Add(new ImportErrorDTO(lineNumber, $"Ligne invalide : {columnCount} colonnes attendues"));
                    continue;
                }

                try
                {
                    await importLine(values);
                    importedCount++;
                }
                catch (ArgumentException ex)
                {
                    errors.Add(new ImportErrorDTO(lineNumber, ex.Message));
                }
            }

            return new ImportReportDTO(importedCount, errors);
        }

        private static bool SameName(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);
    }
}
