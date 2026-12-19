using GroupSwitch.Business.Dtos;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.DataAccess;
using GroupSwitch.Data.Models;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System.Globalization;
using System.Text;

namespace GroupSwitch.Business.Services
{
    public class ExportService : IExportService
    {
        private readonly GroupSwitchContext context;

        public ExportService(GroupSwitchContext _context)
        {
            context = _context;
        }

        public async Task<ExportFileDTO?> ExportCsv(int blockId, int? groupId)
        {
            var block = await GetBlock(blockId, groupId);

            if (block is null) return null;

            var csv = new StringBuilder();
            csv.Append(Csv.WriteLine("Bloc", "Groupe", "Capacite", "Effectif", "Matricule", "Nom", "Prenom"));

            foreach (var group in block.Groups)
            {
                string capacity = group.Capacity.ToString();
                string count = group.Assignments.Count.ToString();

                // un groupe vide apparaît quand même, avec un effectif nul
                if (group.Assignments.Count == 0)
                    csv.Append(Csv.WriteLine(block.Name, group.Name, capacity, count, "", "", ""));

                foreach (var s in SortStudents(group))
                    csv.Append(Csv.WriteLine(block.Name, group.Name, capacity, count, s.Matricule, s.LastName, s.FirstName));
            }

            // le BOM au début du fichier indique à Excel que c'est de l'UTF-8 (sinon les accents sont abîmés)
            var content = Encoding.UTF8.GetPreamble()
                .Concat(Encoding.UTF8.GetBytes(csv.ToString()))
                .ToArray();

            return new ExportFileDTO(FileName(block, groupId, "csv"), content);
        }

        // PDF avec la bibliothèque QuestPDF : on décrit le document avec des lambdas, elle gère les pages
        public async Task<ExportFileDTO?> ExportPdf(int blockId, int? groupId)
        {
            var block = await GetBlock(blockId, groupId);

            if (block is null) return null;

            string title = groupId is null ? $"Bloc {block.Name}" : $"Bloc {block.Name} - {block.Groups[0].Name}";

            var document = Document.Create(container => container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(40);
                page.DefaultTextStyle(text => text.FontSize(11));

                // l'en-tête et le pied de page sont répétés sur chaque page
                page.Header().PaddingBottom(15).Column(column =>
                {
                    column.Item().Text(title).FontSize(18).Bold();
                    column.Item().Text($"Liste générée le {DateTime.Now:dd/MM/yyyy à HH:mm}").FontColor(Colors.Grey.Darken1);
                });

                page.Content().Column(column =>
                {
                    column.Spacing(20);

                    if (block.Groups.Count == 0)
                        column.Item().Text("Ce bloc n'a pas encore de groupe.");

                    foreach (var group in block.Groups)
                        column.Item().Element(element => AddGroup(element, group));
                });

                page.Footer().AlignCenter().Text(text =>
                {
                    text.Span("Page ");
                    text.CurrentPageNumber();
                    text.Span(" / ");
                    text.TotalPages();
                });
            }));

            return new ExportFileDTO(FileName(block, groupId, "pdf"), document.GeneratePdf());
        }

        // un tableau par groupe
        private static void AddGroup(IContainer container, Group group)
        {
            var students = SortStudents(group);

            container.Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.ConstantColumn(35);
                    columns.RelativeColumn(2);
                    columns.RelativeColumn(3);
                    columns.RelativeColumn(3);
                });

                // Header : répété automatiquement si le tableau continue sur la page suivante
                table.Header(header =>
                {
                    header.Cell().ColumnSpan(4).PaddingBottom(5)
                        .Text($"{group.Name} : {students.Count} étudiant(s) / {group.Capacity} places").FontSize(13).Bold();

                    foreach (var name in new[] { "N°", "Matricule", "Nom", "Prénom" })
                        header.Cell().Background(Colors.Grey.Lighten2).Padding(4).Text(name).Bold();
                });

                if (students.Count == 0)
                    table.Cell().ColumnSpan(4).Padding(4).Text("Aucun étudiant dans ce groupe").Italic();

                for (int i = 0; i < students.Count; i++)
                {
                    var values = new[] { (i + 1).ToString(), students[i].Matricule, students[i].LastName, students[i].FirstName };

                    // ShowEntire : une ligne n'est jamais coupée entre 2 pages
                    foreach (var value in values)
                        table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten1).ShowEntire().Padding(4).Text(value);
                }
            });
        }

        // Le bloc avec ses groupes triés (ou seulement le groupe demandé) et leurs étudiants.
        // On part du bloc => les affectations des autres blocs ne peuvent pas apparaître
        private async Task<StudyBlock?> GetBlock(int blockId, int? groupId)
        {
            var block = await context.StudyBlocks
                .Include(b => b.Groups)
                    .ThenInclude(g => g.Assignments)
                        .ThenInclude(a => a.Student)
                .AsNoTracking()
                .FirstOrDefaultAsync(b => b.Id == blockId);

            if (block is null) return null;

            block.Groups = block.Groups
                .Where(g => groupId is null || g.Id == groupId)
                .OrderBy(g => g.Name)
                .ToList();

            if (groupId is not null && block.Groups.Count == 0) return null;

            return block;
        }

        private static List<Student> SortStudents(Group group)
        {
            // tri français : É est classé avec E et pas après Z
            var comparer = StringComparer.Create(new CultureInfo("fr-BE"), true);

            return group.Assignments
                .Select(a => a.Student!)
                .OrderBy(s => s.LastName, comparer)
                .ThenBy(s => s.FirstName, comparer)
                .ToList();
        }

        private static string FileName(StudyBlock block, int? groupId, string extension)
        {
            var name = groupId is null ? block.Name : $"{block.Name}_{block.Groups[0].Name}";
            return $"groupes_{CleanFileName(name)}_{DateTime.Now:yyyy-MM-dd}.{extension}";
        }

        // on ne garde que les lettres et les chiffres, le reste devient un _
        private static string CleanFileName(string name)
        {
            return new string(name.Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray());
        }
    }
}
