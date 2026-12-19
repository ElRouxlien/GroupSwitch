using GroupSwitch.Business.Interfaces;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;

namespace GroupSwitch.Tests
{
    public class SignalRTests : IAsyncLifetime
    {
        private readonly TestApp app = new();
        private int g1, g2, alice, bob;

        public async Task InitializeAsync()
        {
            var b2 = await app.AddBlock("B2");
            g1 = await app.AddGroup(b2, "1", 10);
            g2 = await app.AddGroup(b2, "2", 1);
            alice = await app.AddStudent("Alice", g1);
            bob = await app.AddStudent("Bob", g1);
        }

        public Task DisposeAsync()
        {
            app.Dispose();
            return Task.CompletedTask;
        }

        // se connecte au Hub et compte les événements reçus
        private async Task<Func<int>> Connect(string? token)
        {
            int count = 0;
            var connection = new HubConnectionBuilder()
                .WithUrl("http://localhost/hubs/requests", options =>
                {
                    options.HttpMessageHandlerFactory = _ => app.Server.CreateHandler(); // API en mémoire
                    options.Transports = HttpTransportType.LongPolling;
                    options.AccessTokenProvider = () => Task.FromResult(token);
                })
                .Build();

            connection.On<object>("RequestChanged", _ => Interlocked.Increment(ref count));
            await connection.StartAsync();

            return () => count;
        }

        // attend qu'un événement arrive (5 secondes maximum)
        private static async Task WaitFor(Func<int> count, int expected)
        {
            for (int i = 0; i < 50 && count() < expected; i++) await Task.Delay(100);
            Assert.Equal(expected, count());
        }

        [Fact]
        public async Task Event_IsSentOnlyToCoordinatorsAndTheConcernedStudent()
        {
            var coordinator = await Connect(await app.Login("coordinateur"));
            var aliceEvents = await Connect(await app.StudentToken(alice));
            var bobEvents = await Connect(await app.StudentToken(bob));

            var request = await app.AddRequest(alice, g2);
            await app.Use((IChangeRequestService s) => s.Accept(request));

            await WaitFor(coordinator, 2); // création + acceptation
            await WaitFor(aliceEvents, 2);

            // Bob est bien connecté (il reçoit sa propre demande) mais n'a rien reçu de celle d'Alice
            await app.AddRequest(bob, g2);
            await WaitFor(bobEvents, 1);
            await WaitFor(coordinator, 3);
            Assert.Equal(2, aliceEvents());
        }

        [Fact]
        public async Task FailedOperation_SendsNoEvent()
        {
            await app.AddStudent("Carlo", g2); // le groupe 2 est complet
            var request = await app.AddRequest(alice, g2);
            var coordinator = await Connect(await app.Login("coordinateur"));

            await Assert.ThrowsAsync<ArgumentException>(() => app.Use((IChangeRequestService s) => s.Accept(request)));
            await app.Use((IChangeRequestService s) => s.Refuse(request));

            await WaitFor(coordinator, 1); // uniquement le refus
        }

        [Fact]
        public async Task Connection_WithoutValidToken_IsRefused()
        {
            await Assert.ThrowsAnyAsync<HttpRequestException>(() => Connect(null));
            await Assert.ThrowsAnyAsync<HttpRequestException>(() => Connect("pas.un.token"));
        }
    }
}
