using GroupSwitch.Business.Dtos;
using GroupSwitch.Business.Interfaces;
using System.Text;

namespace GroupSwitch.Tests
{
    public class ImportDistributionTests : IDisposable
    {
        private readonly TestApp app = new();
        public void Dispose() => app.Dispose();

        private Task<ImportReportDTO> Import(Func<IImportService, Stream, Task<ImportReportDTO>> import, string csv) =>
            app.Use((IImportService s) => import(s, new MemoryStream(Encoding.UTF8.GetBytes(csv))));

        private async Task<int> AddCategory(string name) =>
            (await app.Use((ICategoryService s) => s.Create(new CategoryInputDTO(name)))).Id;

        [Fact]
        public async Task ImportStudents_ReportsBadLines_AndImportsTheOthers()
        {
            await AddCategory("B2");

            var report = await Import((s, file) => s.ImportStudents(file), """
                Matricule;Nom;Prenom;Email;Categories
                E1;Dupont;Émilie;;B2
                E1;Doublon;Max;;
                E2;pas assez de colonnes
                E3;Petit;Léa;;CategorieInconnue
                E4;Garcia;Hugo;;
                """);

            Assert.Equal(2, report.ImportedCount);
            Assert.Equal(new[] { 3, 4, 5 }, report.Errors.Select(e => e.Line));
        }

        [Fact]
        public async Task ImportAssignments_CanPutOneStudentInSeveralBlocks()
        {
            var alice = await app.AddStudent("Alice");
            await Import((s, file) => s.ImportGroups(file),
                "Bloc;Groupe;Capacite;PromotionHyperplanning;GroupeHyperplanning\nB2;G1;10;IODA B2;1\nB3;G1;10;;");

            var report = await Import((s, file) => s.ImportAssignments(file),
                "Matricule;Bloc;Groupe\nM-Alice;B2;G1\nM-Alice;B3;G1\nM-Alice;B9;G1");

            Assert.Equal(2, report.ImportedCount);
            Assert.Single(report.Errors);
            Assert.Equal(2, (await app.GroupsOf(alice)).Count);
        }

        [Fact]
        public async Task Distribute_RespectsCapacity_BalancesCategories_AndSkipsExemptions()
        {
            var b2 = await app.AddBlock("B2");
            var g1 = await app.AddGroup(b2, "1", 5);
            var g2 = await app.AddGroup(b2, "2", 5);
            var eligible = await AddCategory("B2");
            var light = await AddCategory("Allègement");
            var exempt = await AddCategory("Dispense");

            // 11 étudiants concernés (dont 4 en allègement) pour 10 places, 1 dispensé, 1 pas concerné
            var lightStudents = new List<int>();
            for (int i = 0; i < 11; i++)
            {
                var id = await app.AddStudent("E" + i);
                if (i < 4) lightStudents.Add(id);
                await app.Use((IStudentService s) => s.SetCategories(id, i < 4 ? new() { eligible, light } : new() { eligible }));
            }
            var exempted = await app.AddStudent("Dispensé");
            await app.Use((IStudentService s) => s.SetCategories(exempted, new() { eligible, exempt }));
            var notConcerned = await app.AddStudent("Autre");

            var result = await app.Use((IDistributionService s) => s.Distribute(b2, new DistributionInputDTO(eligible, new() { exempt }, 42)));

            Assert.Equal(5, result!.Assignments.Count(a => a.GroupId == g1));
            Assert.Equal(5, result.Assignments.Count(a => a.GroupId == g2));
            Assert.Single(result.Unplaced);
            Assert.Equal(2, result.Assignments.Count(a => a.GroupId == g1 && lightStudents.Contains(a.StudentId)));
            Assert.Empty(await app.GroupsOf(exempted));
            Assert.Empty(await app.GroupsOf(notConcerned));
        }

        [Fact]
        public async Task Distribute_SameSeed_GivesSameResult()
        {
            var eligible = await AddCategory("B2");
            for (int i = 0; i < 10; i++)
            {
                var id = await app.AddStudent("E" + i);
                await app.Use((IStudentService s) => s.SetCategories(id, new() { eligible }));
            }

            // 2 blocs identiques répartis avec le même seed
            var results = new List<List<string>>();
            foreach (var name in new[] { "X", "Y" })
            {
                var block = await app.AddBlock(name);
                await app.AddGroup(block, "1", 5);
                await app.AddGroup(block, "2", 5);
                var result = await app.Use((IDistributionService s) => s.Distribute(block, new DistributionInputDTO(eligible, null, 7)));
                results.Add(result!.Assignments.Select(a => a.StudentId + "-" + a.GroupName).ToList());
            }

            Assert.Equal(results[0], results[1]);
        }
    }
}
