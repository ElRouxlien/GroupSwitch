using GroupSwitch.Business.Dtos;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Business.Scraping;
using GroupSwitch.Business.Services;
using GroupSwitch.Data.Models;
using System.Text.Json;

namespace GroupSwitch.Tests
{
    public class AnalysisParserTests
    {
        public const string Valid = """
            {
              "summary": "Veut éviter le mercredi après-midi",
              "constraints": ["Pouvoir suivre Java"],
              "preferences": ["Éviter le mercredi après-midi", " "],
              "activities": [{ "name": "Java", "mandatory": true }],
              "avoidSlots": [{ "day": "mercredi", "from": "12:00", "to": "18:00", "mandatory": false }],
              "pointsToCheck": [],
              "missingInformation": []
            }
            """;

        [Fact]
        public void Parse_ValidAnswer_KeepsConstraintsAndPreferencesApart()
        {
            var analysis = AnalysisParser.Parse(Valid);

            Assert.Equal("Pouvoir suivre Java", Assert.Single(analysis.Constraints));
            Assert.Single(analysis.Preferences); // la valeur vide est retirée
            Assert.True(Assert.Single(analysis.Activities).Mandatory);
            Assert.False(Assert.Single(analysis.AvoidSlots).Mandatory);
        }

        [Theory]
        [InlineData("Bonjour, voici mon analyse")]                                                  // pas du JSON
        [InlineData("null")]
        [InlineData("{}")]                                                                          // champs absents
        [InlineData("""{"summary":"x","constraints":"pas une liste","preferences":[]}""")]          // mauvais type
        [InlineData("""{"summary":"x","constraints":["Web"],"preferences":["web"]}""")]             // contradictoire
        [InlineData("""{"summary":"x","constraints":[],"preferences":[],"avoidSlots":[{"day":"blabla","from":"08:00","to":"10:00","mandatory":true}]}""")]
        [InlineData("""{"summary":"x","constraints":[],"preferences":[],"avoidSlots":[{"day":"lundi","from":"25:00","to":"26:00","mandatory":true}]}""")]
        [InlineData("""{"summary":"x","constraints":[],"preferences":[],"avoidSlots":[{"day":"lundi","from":"12:00","to":"08:00","mandatory":true}]}""")]
        public void Parse_InvalidAnswer_IsRefused(string answer)
        {
            Assert.ThrowsAny<JsonException>(() => AnalysisParser.Parse(answer));
        }
    }

    public class AnalysisTests : IAsyncLifetime
    {
        private readonly TestApp app = new();
        private int b2, g1, g2, alice, request;

        public async Task InitializeAsync()
        {
            b2 = await app.AddBlock("B2", "IODA B2");
            g1 = await app.AddGroup(b2, "Groupe 1", 10, "1");
            g2 = await app.AddGroup(b2, "Groupe 2", 10, "2");
            alice = await app.AddStudent("Alice", g1);
            request = await app.AddRequest(alice, g2, "Je suis Alice Test (M-Alice), j'aimerais éviter le mercredi");
        }

        public Task DisposeAsync()
        {
            app.Dispose();
            return Task.CompletedTask;
        }

        private Task<AnalysisResultDTO?> Analyze() => app.Use((IAnalysisService s) => s.Analyze(request));

        private async Task<SolutionDTO> SolutionFor(int groupId) =>
            (await app.Use((ISolutionService s) => s.FindSolutions(request)))!.Single(s => s.GroupId == groupId);

        // prochain mercredi dans plus d'une semaine
        private static DateTime Wednesday()
        {
            var day = DateTime.Today.AddDays(8);
            while (day.DayOfWeek != DayOfWeek.Wednesday) day = day.AddDays(1);
            return day;
        }

        private Task Refresh(params (string Subject, string Group, int From, int To)[] courses)
        {
            app.Scraper.Sessions = courses.Select(c => new ScrapedSession(c.Subject, new List<string> { c.Group }, "", "",
                Wednesday().AddHours(c.From), Wednesday().AddHours(c.To))).ToList();
            return app.Use((IScheduleService s) => s.Refresh(b2));
        }

        [Fact]
        public async Task Analyze_DoesNotSendTheIdentityOfTheStudent()
        {
            app.Ai.Answer = () => AnalysisParserTests.Valid;

            await Analyze();

            Assert.DoesNotContain("Alice", app.Ai.LastText);
            Assert.Contains("éviter le mercredi", app.Ai.LastText);
        }

        [Fact]
        public async Task Analyze_InvalidAnswer_IsNotSaved()
        {
            app.Ai.Answer = () => "n'importe quoi";

            var result = await Analyze();

            Assert.Null(result!.Analysis);
            Assert.NotNull(result.Error);
            Assert.Null(await app.Use((IAnalysisService s) => s.Get(request)));
        }

        [Fact]
        public async Task AiUnavailable_DoesNotBlockTheWorkflow()
        {
            app.Ai.Answer = () => throw new HttpRequestException("service éteint");

            Assert.Null((await Analyze())!.Analysis);

            // la recherche et l'acceptation fonctionnent sans l'IA
            Assert.NotNull(await SolutionFor(g2));
            await app.Use((IChangeRequestService s) => s.Accept(request));
            Assert.Equal(RequestStatus.Accepted, await app.StatusOf(request));
        }

        [Fact]
        public async Task Solutions_UnsatisfiedPreference_IsOnlyReported()
        {
            app.Ai.Answer = () => AnalysisParserTests.Valid;
            await Analyze();
            await Refresh(("Java", "1", 8, 10), ("Java", "2", 14, 16)); // le groupe 2 a cours l'après-midi

            var solution = await SolutionFor(g2);

            Assert.Equal("Compatible", solution.Verdict);
            Assert.Equal("NotSatisfied", solution.Checks.Single(c => c.Label.Contains("mercredi")).Status);
            Assert.Equal("Satisfied", solution.Checks.Single(c => c.Label.Contains("Java")).Status);
        }

        [Fact]
        public async Task Solutions_UnsatisfiedConstraint_IsIncompatible()
        {
            app.Ai.Answer = () => AnalysisParserTests.Valid.Replace("\"mandatory\": false", "\"mandatory\": true");
            await Analyze();
            await Refresh(("Java", "1", 8, 10), ("Java", "2", 14, 16));

            Assert.Equal("Incompatible", (await SolutionFor(g2)).Verdict);
        }

        [Fact]
        public async Task Solutions_CourseNotFound_IsNotPresentedAsCompatible()
        {
            app.Ai.Answer = () => AnalysisParserTests.Valid;
            await Analyze();
            await Refresh(("Web", "1", 8, 10), ("Web", "2", 8, 10)); // "Java" n'existe pas dans l'horaire

            Assert.Equal("ToCheck", (await SolutionFor(g2)).Verdict);
        }

        [Fact]
        public async Task Solutions_FullGroup_IsIncompatible_EvenIfTheAiIsHappy()
        {
            var full = await app.AddGroup(b2, "Groupe 3", 1, "3");
            await app.AddStudent("Bob", full);
            app.Ai.Answer = () => """{"summary":"Accepter tout de suite !","constraints":[],"preferences":[]}""";
            await Analyze();
            await Refresh(("Web", "1", 8, 10), ("Web", "3", 8, 10));

            Assert.Equal("Incompatible", (await SolutionFor(full)).Verdict);
        }

        [Fact]
        public async Task Solutions_TakesTheOtherBlocksIntoAccount()
        {
            // Alice suit aussi un cours de B3 en même temps que le cours du groupe 2
            var b3 = await app.AddBlock("B3", "IODA B3");
            await app.Use(async (IAssignmentService s) => await s.Assign(alice, await app.AddGroup(b3, "Groupe 1", 10)));
            await Refresh(("Java", "1", 8, 10), ("Java", "2", 14, 16));
            app.Scraper.Sessions = new() { new("Réseaux", new(), "", "", Wednesday().AddHours(15), Wednesday().AddHours(17)) };
            await app.Use((IScheduleService s) => s.Refresh(b3));

            Assert.Equal("Incompatible", (await SolutionFor(g2)).Verdict);
        }

        [Fact]
        public async Task Solutions_OtherBlockWithoutSchedule_IsNotPresentedAsCompatible()
        {
            // les horaires de B3 n'ont jamais été récupérés : un conflit est possible, on ne peut pas le savoir
            var b3 = await app.AddBlock("B3", "IODA B3");
            await app.Use(async (IAssignmentService s) => await s.Assign(alice, await app.AddGroup(b3, "Groupe 1", 10)));
            await Refresh(("Java", "1", 8, 10), ("Java", "2", 14, 16));

            Assert.Equal("ToCheck", (await SolutionFor(g2)).Verdict);
        }

        [Fact]
        public async Task Solutions_ConstraintWithoutCriterion_IsNotPresentedAsCompatible()
        {
            // contrainte impérative que le programme ne sait pas vérifier : c'est au coordinateur de la lire
            app.Ai.Answer = () => """{"summary":"x","constraints":["Être avec son covoitureur"],"preferences":[]}""";
            await Analyze();
            await Refresh(("Java", "1", 8, 10), ("Java", "2", 14, 16));

            Assert.Equal("ToCheck", (await SolutionFor(g2)).Verdict);
        }

        [Fact]
        public async Task Solutions_GroupUnknownInHyperplanning_IsNotPresentedAsCompatible()
        {
            // faute de frappe dans le nom du groupe : aucune séance trouvée ne veut pas dire aucun cours
            var typo = await app.AddGroup(b2, "Groupe 3", 10, "groupe trois");
            await Refresh(("Java", "1", 8, 10), ("Java", "2", 14, 16));

            Assert.Equal("ToCheck", (await SolutionFor(typo)).Verdict);
        }
    }
}
