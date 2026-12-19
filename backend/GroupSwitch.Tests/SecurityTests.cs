using GroupSwitch.Business.Dtos;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;

namespace GroupSwitch.Tests
{
    public class SecurityTests : IAsyncLifetime
    {
        private readonly TestApp app = new();
        private int b2, g1, g2, alice, bob;

        public async Task InitializeAsync()
        {
            b2 = await app.AddBlock("B2");
            g1 = await app.AddGroup(b2, "1", 10);
            g2 = await app.AddGroup(b2, "2", 10);
            alice = await app.AddStudent("Alice", g1);
            bob = await app.AddStudent("Bob", g1);
        }

        public Task DisposeAsync()
        {
            app.Dispose();
            return Task.CompletedTask;
        }

        // endpoints réservés au coordinateur, appelés directement sans passer par le frontend
        public static TheoryData<string, string> CoordinatorEndpoints => new()
        {
            { "GET", "api/students" },
            { "POST", "api/students" },
            { "DELETE", "api/students/1" },
            { "GET", "api/categories" },
            { "GET", "api/auth/users" },
            { "POST", "api/auth/users" },
            { "POST", "api/studyblocks" },
            { "POST", "api/assignments" },
            { "POST", "api/imports/students" },
            { "GET", "api/exports/block/1/csv" },
            { "GET", "api/exports/block/1/pdf" },
            { "POST", "api/distributions/block/1" },
            { "GET", "api/changerequests" },
            { "POST", "api/changerequests/1/accept" },
            { "POST", "api/changerequests/1/refuse" },
            { "POST", "api/changerequests/1/analysis" },
            { "GET", "api/changerequests/1/solutions" },
            { "GET", "api/exchanges/block/1" },
            { "POST", "api/exchanges/apply" },
            { "POST", "api/schedules/block/1/refresh" },
            { "GET", "api/schedules/student/1" }
        };

        [Theory]
        [MemberData(nameof(CoordinatorEndpoints))]
        public async Task CoordinatorEndpoint_IsRefused_WithoutTokenAndForStudents(string method, string url)
        {
            var anonymous = await app.CreateClient().SendAsync(new HttpRequestMessage(new HttpMethod(method), url));
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

            var student = app.ClientWithToken(await app.StudentToken(alice));
            var response = await student.SendAsync(new HttpRequestMessage(new HttpMethod(method), url));
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        [Fact]
        public async Task Student_SeesOnlyHisOwnRequests()
        {
            await app.AddRequest(alice, g2, "motif privé d'Alice");
            var bobClient = app.ClientWithToken(await app.StudentToken(bob));

            var requests = await bobClient.GetFromJsonAsync<List<ChangeRequestDTO>>("api/changerequests/mine");

            Assert.Empty(requests!);
        }

        [Fact]
        public async Task Student_CannotCreateRequestForSomeoneElse()
        {
            var bobClient = app.ClientWithToken(await app.StudentToken(bob));

            // Bob ajoute l'id d'Alice dans le body : il est ignoré, seul le token compte
            var response = await bobClient.PostAsJsonAsync("api/changerequests", new { studentId = alice, requestedGroupId = g2, reason = "x" });

            response.EnsureSuccessStatusCode();
            Assert.Equal(bob, await app.Db(db => db.ChangeRequests.Select(r => r.StudentId).SingleAsync()));
        }

        [Fact]
        public async Task Student_CannotBecomeCoordinator()
        {
            var client = app.ClientWithToken(await app.StudentToken(alice));

            var response = await client.PostAsJsonAsync("api/auth/users", new UserInputDTO("pirate", TestApp.Password, Roles.Coordinator, null));
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

            // un rôle ajouté dans le body du login ne change rien au token
            var login = await app.CreateClient().PostAsJsonAsync("api/auth/login",
                new { username = "etudiant" + alice, password = TestApp.Password, role = Roles.Coordinator });
            var token = await login.Content.ReadAsStringAsync();
            Assert.Equal(HttpStatusCode.Forbidden, (await app.ClientWithToken(token).GetAsync("api/students")).StatusCode);
        }

        // fabrique un token avec le rôle Coordinator
        private static string CreateToken(string key = TestApp.JwtKey, string issuer = "https://localhost:7259/",
                                          string audience = "https://localhost:7259/", int minutes = 30)
        {
            var token = new JwtSecurityToken(issuer, audience,
                new[] { new Claim(ClaimTypes.Role, Roles.Coordinator) },
                notBefore: DateTime.UtcNow.AddHours(-1),
                expires: DateTime.UtcNow.AddMinutes(minutes),
                signingCredentials: new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256));
            return new JwtSecurityTokenHandler().WriteToken(token);
        }

        [Fact]
        public async Task Jwt_InvalidOrExpired_IsRefused()
        {
            var badTokens = new[]
            {
                "pas.un.token",
                CreateToken(key: "une-autre-cle-de-signature-0123456789-abc"), // mauvaise signature
                CreateToken(issuer: "https://pirate/"),
                CreateToken(audience: "https://pirate/"),
                CreateToken(minutes: -1) // expiré
            };

            foreach (var token in badTokens)
                Assert.Equal(HttpStatusCode.Unauthorized, (await app.ClientWithToken(token).GetAsync("api/students")).StatusCode);

            // le même token, mais correct, est accepté : c'est donc bien l'erreur qui fait refuser les autres
            Assert.Equal(HttpStatusCode.OK, (await app.ClientWithToken(CreateToken()).GetAsync("api/students")).StatusCode);
        }

        [Fact]
        public async Task Login_SameAnswer_ForUnknownAccountAndWrongPassword()
        {
            var client = app.CreateClient();
            var unknown = await client.PostAsJsonAsync("api/auth/login", new UserLoginDTO("inconnu", "mauvais"));
            var wrong = await client.PostAsJsonAsync("api/auth/login", new UserLoginDTO("coordinateur", "mauvais"));

            Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
            Assert.Equal(unknown.StatusCode, wrong.StatusCode);
            Assert.Equal(await unknown.Content.ReadAsStringAsync(), await wrong.Content.ReadAsStringAsync());
        }

        [Fact]
        public async Task Password_IsStoredHashed()
        {
            await app.StudentToken(alice);

            var hashes = await app.Db(db => db.Users.Select(u => u.PasswordHash).ToListAsync());

            Assert.All(hashes, hash => Assert.DoesNotContain(TestApp.Password, hash));
        }

        [Fact]
        public async Task Coordinator_CanExport()
        {
            var client = await app.CoordinatorClient();

            var response = await client.GetAsync($"api/exports/block/{b2}/pdf");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("application/pdf", response.Content.Headers.ContentType!.MediaType);
        }
    }
}
