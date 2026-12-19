using GroupSwitch.Business.Interfaces;
using GroupSwitch.Business.Scraping;
using GroupSwitch.Business.Services;
using GroupSwitch.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Tests
{
    public class ConflictFinderTests
    {
        private static CourseSession Session(int id, string start, string end) =>
            new() { Id = id, Start = DateTime.Parse("2030-01-02 " + start), End = DateTime.Parse("2030-01-02 " + end) };

        [Theory]
        [InlineData("08:00", "10:00", "09:00", "11:00", true)]  // chevauchement partiel
        [InlineData("08:00", "12:00", "09:00", "10:00", true)]  // l'une dans l'autre
        [InlineData("08:00", "10:00", "08:00", "10:00", true)]  // identiques
        [InlineData("08:00", "10:00", "10:00", "12:00", false)] // elles se suivent
        [InlineData("08:00", "10:00", "13:00", "15:00", false)]
        public void Overlap_IsDetected(string start1, string end1, string start2, string end2, bool expected)
        {
            var sessions = new List<CourseSession> { Session(1, start1, end1), Session(2, start2, end2) };

            Assert.Equal(expected, ConflictFinder.Find(sessions).Count == 1);
        }

        [Fact]
        public void Find_LongSession_ConflictsWithEachShortOne()
        {
            var sessions = new List<CourseSession>
            {
                Session(1, "08:00", "17:00"), Session(2, "09:00", "10:00"), Session(3, "15:00", "16:00")
            };

            Assert.Equal(2, ConflictFinder.Find(sessions).Count);
        }
    }

    public class HyperplanningParserTests
    {
        // extrait d'une vraie réponse (semaine 4), avec des noms de professeurs inventés
        private readonly string json = File.ReadAllText("Data/hyperplanning-semaine.json");
        private readonly DateTime firstMonday = new(2026, 9, 14);

        [Fact]
        public void ParseWeek_ReadsDatesGroupsAndRooms()
        {
            var sessions = HyperplanningParser.ParseWeek(json, firstMonday);

            Assert.Equal(2, sessions.Count); // le cours annulé n'est pas repris

            Assert.Equal("Analyse I", sessions[0].Subject);
            Assert.Empty(sessions[0].Groups); // cours commun
            Assert.Equal(new DateTime(2026, 10, 5, 8, 0, 0), sessions[0].Start);
            Assert.Equal(new DateTime(2026, 10, 5, 10, 0, 0), sessions[0].End);

            Assert.Equal(new List<string> { "1", "2" }, sessions[1].Groups);
            Assert.Equal(new DateTime(2026, 10, 7, 13, 15, 0), sessions[1].Start); // mercredi
            Assert.Equal("1508", sessions[1].Room);
        }

        [Fact]
        public void ParseFirstMonday_FindsTheDate()
        {
            var parameters = """{"donneesSec":{"donnees":{"General":{"PremierLundi":{"_T":7,"V":"14/09/2026"}}}}}""";

            Assert.Equal(firstMonday, HyperplanningParser.ParseFirstMonday(parameters));
        }

        [Fact]
        public void ParseWeek_InvalidPosition_IsRefused()
        {
            Assert.Throws<FormatException>(() =>
                HyperplanningParser.ParseWeek(json.Replace("\"p\": 0,", "\"p\": 9999,"), firstMonday));
        }
    }

    public class ScheduleTests : IAsyncLifetime
    {
        private readonly TestApp app = new();
        private readonly DateTime day = DateTime.Today.AddDays(30);
        private int b2, g1, g2, b3, alice;

        // Alice est en B2 groupe 1 et en B3. En B3 elle a cours de 8h à 10h.
        // En B2, le groupe 1 a cours de 10h à 12h et le groupe 2 de 9h à 11h.
        public async Task InitializeAsync()
        {
            b2 = await app.AddBlock("B2", "IODA B2");
            g1 = await app.AddGroup(b2, "Groupe 1", 10, "1");
            g2 = await app.AddGroup(b2, "Groupe 2", 10, "2");
            b3 = await app.AddBlock("B3", "IODA B3");
            alice = await app.AddStudent("Alice", g1, await app.AddGroup(b3, "Groupe 1", 10));

            await Refresh(b2, Course("Web", 10, 12, "1"), Course("Web", 9, 11, "2"));
            await Refresh(b3, Course("Réseaux", 8, 10));
        }

        public Task DisposeAsync()
        {
            app.Dispose();
            return Task.CompletedTask;
        }

        private ScrapedSession Course(string subject, int from, int to, params string[] groups) =>
            new(subject, groups.ToList(), "Prof", "1303", day.AddHours(from), day.AddHours(to));

        private Task Refresh(int blockId, params ScrapedSession[] sessions)
        {
            app.Scraper.Sessions = sessions.ToList();
            return app.Use((IScheduleService s) => s.Refresh(blockId));
        }

        [Fact]
        public async Task ListByStudent_ContainsTheCoursesOfAllBlocks()
        {
            var sessions = await app.Use((IScheduleService s) => s.ListByStudent(alice));

            Assert.Equal(new[] { "Réseaux", "Web" }, sessions.Select(s => s.Subject));
            Assert.Equal("1", sessions[1].GroupName); // pas le cours du groupe 2
        }

        [Fact]
        public async Task CheckChange_FindsConflictBetweenTwoBlocks()
        {
            var check = await app.Use((IScheduleService s) => s.CheckChange(alice, g2));

            Assert.True(check.ScheduleKnown);
            Assert.Equal(0, check.ConflictsBefore);
            Assert.Equal(1, check.ConflictsAfter);
            Assert.Equal("Réseaux", Assert.Single(check.NewConflicts).First.Subject);
        }

        [Fact]
        public async Task Accept_ChangeThatAddsConflict_IsRefused()
        {
            var request = await app.AddRequest(alice, g2);

            await Assert.ThrowsAsync<ArgumentException>(() => app.Use((IChangeRequestService s) => s.Accept(request)));

            Assert.Contains(g1, await app.GroupsOf(alice));
        }

        [Fact]
        public async Task Refresh_ReplacesOldSessions_OnlyForThisBlock()
        {
            await Refresh(b2, Course("Java", 13, 15));

            var subjects = await app.Db(db => db.CourseSessions.Select(s => s.Subject).OrderBy(s => s).ToListAsync());
            Assert.Equal(new List<string> { "Java", "Réseaux" }, subjects);
        }

        [Fact]
        public async Task Refresh_EmptyResult_KeepsOldSessions()
        {
            await Assert.ThrowsAsync<ScheduleUnavailableException>(() => Refresh(b2));

            Assert.Equal(2, (await app.Use((IScheduleService s) => s.ListByBlock(b2))).Count);
        }
    }
}
