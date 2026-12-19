using GroupSwitch.Business.Interfaces;
using System.Text;
using UglyToad.PdfPig;

namespace GroupSwitch.Tests
{
    public class ExportTests : IAsyncLifetime
    {
        private readonly TestApp app = new();
        private int b2, g1, g2, b3;

        public async Task InitializeAsync()
        {
            b2 = await app.AddBlock("B2");
            g1 = await app.AddGroup(b2, "Groupe 1", 100);
            g2 = await app.AddGroup(b2, "Groupe 2", 20); // reste vide
            b3 = await app.AddBlock("B3");

            await app.AddStudent("Zoé", g1);
            await app.AddStudent("Jean-François", g1);
            await app.AddStudent("Étranger", await app.AddGroup(b3, "Groupe 1", 20)); // pas dans le B2
        }

        public Task DisposeAsync()
        {
            app.Dispose();
            return Task.CompletedTask;
        }

        private async Task<string> Csv(int? groupId) =>
            Encoding.UTF8.GetString((await app.Use((IExportService s) => s.ExportCsv(b2, groupId)))!.Content);

        // relit le PDF généré
        private async Task<(string Text, List<string> Pages)> Pdf(int? groupId)
        {
            var file = await app.Use((IExportService s) => s.ExportPdf(b2, groupId));
            using var pdf = PdfDocument.Open(file!.Content);
            var pages = pdf.GetPages().Select(p => string.Join(" ", p.GetWords().Select(w => w.Text))).ToList();
            return (string.Join("\n", pages), pages);
        }

        [Fact]
        public async Task Csv_OneGroup_ContainsItsStudentsSorted()
        {
            var lines = (await Csv(g1)).Trim().Split("\r\n");

            Assert.Equal(3, lines.Length); // en-tête + 2 étudiants
            Assert.Equal("B2;Groupe 1;100;2;M-Jean-François;Test;Jean-François", lines[1]);
            Assert.Equal("B2;Groupe 1;100;2;M-Zoé;Test;Zoé", lines[2]);
        }

        [Fact]
        public async Task Csv_Block_ContainsEmptyGroups_ButNoOtherBlock()
        {
            var csv = await Csv(null);

            Assert.StartsWith("\uFEFF", csv); // BOM pour Excel
            Assert.Contains("B2;Groupe 2;20;0;;;", csv);
            Assert.DoesNotContain("Étranger", csv);
        }

        [Theory]
        [InlineData("=1+1", "'=1+1")]
        [InlineData("a;b", "\"a;b\"")]
        [InlineData("dit \"Max\"", "\"dit \"\"Max\"\"\"")]
        public void Csv_SpecialValues_AreEscaped(string value, string expected)
        {
            Assert.Equal(expected + "\r\n", Business.Services.Csv.WriteLine(value));
        }

        [Fact]
        public async Task Pdf_OneGroup_ContainsItsStudents()
        {
            var (text, _) = await Pdf(g1);

            Assert.Contains("Bloc B2 - Groupe 1", text);
            Assert.Contains("Jean-François", text);
            Assert.Contains("Zoé", text);
            Assert.DoesNotContain("Groupe 2", text);
        }

        [Fact]
        public async Task Pdf_Block_ContainsEmptyGroups_ButNoOtherBlock()
        {
            var (text, _) = await Pdf(null);

            Assert.Contains("Groupe 1 : 2 étudiant(s)", text);
            Assert.Contains("Groupe 2 : 0 étudiant(s)", text);
            Assert.DoesNotContain("Étranger", text);
        }

        [Fact]
        public async Task Pdf_LongGroup_RepeatsTheHeaderOnEachPage()
        {
            for (int i = 0; i < 60; i++) await app.AddStudent("Etudiant" + i, g1);

            var (_, pages) = await Pdf(g1);

            Assert.True(pages.Count > 1);
            Assert.All(pages, page => Assert.Contains("Matricule", page));
        }
    }
}
