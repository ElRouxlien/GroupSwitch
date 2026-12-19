using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.Models;

namespace GroupSwitch.Tests
{
    // Exemple de l'énoncé : Patrick A->B, Bob B->C, Carlo C->A, et tous les groupes sont complets
    public class ExchangeTests : IAsyncLifetime
    {
        private readonly TestApp app = new();
        private int block, a, b, c, patrick, bob, carlo;
        private List<int> requests = new();

        public async Task InitializeAsync()
        {
            block = await app.AddBlock("B1");
            a = await app.AddGroup(block, "A", 1);
            b = await app.AddGroup(block, "B", 1);
            c = await app.AddGroup(block, "C", 1);
            patrick = await app.AddStudent("Patrick", a);
            bob = await app.AddStudent("Bob", b);
            carlo = await app.AddStudent("Carlo", c);
            requests = new List<int>
            {
                await app.AddRequest(patrick, b),
                await app.AddRequest(bob, c),
                await app.AddRequest(carlo, a)
            };
        }

        public Task DisposeAsync()
        {
            app.Dispose();
            return Task.CompletedTask;
        }

        [Fact]
        public async Task FindProposals_FindsTheCycleOfThree()
        {
            var proposals = await app.Use((IExchangeService s) => s.FindProposals(block));

            var proposal = Assert.Single(proposals);
            Assert.Equal(requests, proposal.Moves.Select(m => m.RequestId).OrderBy(id => id));
        }

        [Fact]
        public async Task FindProposals_ChangesNothing()
        {
            await app.Use((IExchangeService s) => s.FindProposals(block));

            Assert.Equal(new List<int> { a }, await app.GroupsOf(patrick));
            Assert.Equal(RequestStatus.Pending, await app.StatusOf(requests[0]));
        }

        [Fact]
        public async Task Apply_MovesEverybody_AndKeepsOtherBlocks()
        {
            var b2 = await app.AddGroup(await app.AddBlock("B2"), "1", 10);
            await app.Use((IAssignmentService s) => s.Assign(patrick, b2));

            await app.Use((IExchangeService s) => s.Apply(requests));

            Assert.Equal(new List<int> { b, b2 }, await app.GroupsOf(patrick));
            Assert.Equal(new List<int> { c }, await app.GroupsOf(bob));
            Assert.Equal(new List<int> { a }, await app.GroupsOf(carlo));
        }

        [Fact]
        public async Task Apply_WhenOneMoveFails_ChangesNothing()
        {
            // Carlo perd son affectation : l'échange échoue au 3e étudiant, après les 2 premiers
            await app.Db(async db =>
            {
                db.Assignments.RemoveRange(db.Assignments.Where(x => x.StudentId == carlo));
                return await db.SaveChangesAsync();
            });

            await Assert.ThrowsAsync<ArgumentException>(() => app.Use((IExchangeService s) => s.Apply(requests)));

            Assert.Equal(new List<int> { a }, await app.GroupsOf(patrick));
            Assert.Equal(new List<int> { b }, await app.GroupsOf(bob));
            foreach (var request in requests)
                Assert.Equal(RequestStatus.Pending, await app.StatusOf(request));
        }

        [Fact]
        public async Task Apply_IncompleteCycleOrDuplicate_IsRefused()
        {
            await Assert.ThrowsAsync<ArgumentException>(() =>
                app.Use((IExchangeService s) => s.Apply(requests.Take(2).ToList())));

            await Assert.ThrowsAsync<ArgumentException>(() =>
                app.Use((IExchangeService s) => s.Apply(requests.Append(requests[0]).ToList())));
        }
    }
}
