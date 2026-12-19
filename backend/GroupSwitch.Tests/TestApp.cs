using GroupSwitch.Business.Dtos;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Business.Scraping;
using GroupSwitch.Data.DataAccess;
using GroupSwitch.Data.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace GroupSwitch.Tests
{
    // Faux service d'IA : le test choisit la réponse (ou l'erreur). Merci la DI et les interfaces !
    public class FakeAiClient : IAiClient
    {
        public Func<string> Answer { get; set; } = () => "{}";
        public string? LastText { get; private set; }

        public Task<string> Ask(string instructions, string text)
        {
            LastText = text;
            return Task.FromResult(Answer());
        }
    }

    // Faux scraper : pas d'Internet dans les tests
    public class FakeScraper : IScheduleScraper
    {
        public List<ScrapedSession> Sessions { get; set; } = new();

        public Task<List<ScrapedSession>> Scrape(string promotion) => Task.FromResult(Sessions);
    }

    // Démarre la vraie API en mémoire, avec une base SQLite en mémoire.
    // xUnit crée une nouvelle instance de la classe de test pour chaque test => chaque test a sa propre base vide
    public class TestApp : WebApplicationFactory<Program>
    {
        public const string JwtKey = "cle-uniquement-pour-les-tests-0123456789";
        public const string Password = "motdepasse-de-test";

        public FakeAiClient Ai { get; } = new();
        public FakeScraper Scraper { get; } = new();

        private readonly string connectionString = $"Data Source=file:{Guid.NewGuid()}?mode=memory&cache=shared";
        private readonly SqliteConnection connection; // tant qu'elle est ouverte, la base en mémoire existe

        public TestApp()
        {
            connection = new SqliteConnection(connectionString);
            connection.Open();

            // on crée les tables avec les vraies migrations
            var options = new DbContextOptionsBuilder<GroupSwitchContext>().UseSqlite(connectionString).Options;
            using var context = new GroupSwitchContext(options);
            context.Database.Migrate();
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing"); // pas Development => les secrets de la machine ne sont pas lus
            builder.UseSetting("ConnectionStrings:DefaultConnection", connectionString);
            builder.UseSetting("Jwt:Key", JwtKey);
            builder.UseSetting("FirstCoordinator:Username", "coordinateur");
            builder.UseSetting("FirstCoordinator:Password", Password);

            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IAiClient>(Ai);
                services.AddSingleton<IScheduleScraper>(Scraper);
            });
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            connection.Dispose();
        }

        // ----- raccourcis pour préparer les données -----

        // Utilise un service dans un nouveau scope, comme une requête HTTP
        public async Task<TResult> Use<TService, TResult>(Func<TService, Task<TResult>> action) where TService : notnull
        {
            using var scope = Services.CreateScope();
            return await action(scope.ServiceProvider.GetRequiredService<TService>());
        }

        public Task<T> Db<T>(Func<GroupSwitchContext, Task<T>> action) => Use(action);

        public async Task<int> AddBlock(string name, string? scheduleName = null) =>
            (await Use((IStudyBlockService s) => s.Create(new StudyBlockInputDTO(name, scheduleName)))).Id;

        public async Task<int> AddGroup(int blockId, string name, int capacity, string? scheduleName = null) =>
            (await Use((IStudyBlockService s) => s.CreateGroup(blockId, new GroupInputDTO(name, capacity, scheduleName))))!.Id;

        // crée un étudiant et l'affecte à des groupes
        public async Task<int> AddStudent(string name, params int[] groupIds)
        {
            var student = await Use((IStudentService s) => s.Create(new StudentInputDTO("M-" + name, name, "Test", null)));

            foreach (var groupId in groupIds)
                await Use((IAssignmentService s) => s.Assign(student.Id, groupId));

            return student.Id;
        }

        public async Task<int> AddRequest(int studentId, int groupId, string reason = "motif") =>
            (await Use((IChangeRequestService s) => s.Create(studentId, new ChangeRequestInputDTO(groupId, reason)))).Id;

        // les groupes d'un étudiant
        public Task<List<int>> GroupsOf(int studentId) =>
            Db(db => db.Assignments.Where(a => a.StudentId == studentId).Select(a => a.GroupId).OrderBy(id => id).ToListAsync());

        public Task<RequestStatus> StatusOf(int requestId) =>
            Db(db => db.ChangeRequests.Where(r => r.Id == requestId).Select(r => r.Status).FirstAsync());

        // ----- connexions HTTP -----

        public async Task<string> Login(string username, string password = Password)
        {
            var response = await CreateClient().PostAsJsonAsync("api/auth/login", new UserLoginDTO(username, password));
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsStringAsync();
        }

        public HttpClient ClientWithToken(string token)
        {
            var client = CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return client;
        }

        public async Task<HttpClient> CoordinatorClient() => ClientWithToken(await Login("coordinateur"));

        public async Task<string> StudentToken(int studentId)
        {
            await Use((IUserService s) => s.Create(new UserInputDTO("etudiant" + studentId, Password, Roles.Student, studentId)));
            return await Login("etudiant" + studentId);
        }
    }
}
