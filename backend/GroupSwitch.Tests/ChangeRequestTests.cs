using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.Models;

namespace GroupSwitch.Tests
{
    public class ChangeRequestTests : IDisposable
    {
        private readonly TestApp app = new();
        public void Dispose() => app.Dispose();

        [Fact]
        public async Task Accept_ChangesOnlyTheConcernedAssignment()
        {
            var b2 = await app.AddBlock("B2");
            var g1 = await app.AddGroup(b2, "1", 10);
            var g2 = await app.AddGroup(b2, "2", 10);
            var b3 = await app.AddGroup(await app.AddBlock("B3"), "1", 10);
            var alice = await app.AddStudent("Alice", g1, b3);
            var request = await app.AddRequest(alice, g2);

            await app.Use((IChangeRequestService s) => s.Accept(request));

            Assert.Equal(new List<int> { g2, b3 }, await app.GroupsOf(alice));
            Assert.Equal(RequestStatus.Accepted, await app.StatusOf(request));
        }

        [Fact]
        public async Task Accept_FullGroup_IsRefusedAndStaysPending()
        {
            var b2 = await app.AddBlock("B2");
            var g1 = await app.AddGroup(b2, "1", 10);
            var g2 = await app.AddGroup(b2, "2", 1);
            await app.AddStudent("Bob", g2);
            var alice = await app.AddStudent("Alice", g1);
            var request = await app.AddRequest(alice, g2);

            await Assert.ThrowsAsync<ArgumentException>(() => app.Use((IChangeRequestService s) => s.Accept(request)));

            Assert.Equal(new List<int> { g1 }, await app.GroupsOf(alice));
            Assert.Equal(RequestStatus.Pending, await app.StatusOf(request));
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public async Task Create_WithoutReason_IsRefused(string reason)
        {
            var b2 = await app.AddBlock("B2");
            var alice = await app.AddStudent("Alice", await app.AddGroup(b2, "1", 10));
            var g2 = await app.AddGroup(b2, "2", 10);

            await Assert.ThrowsAsync<ArgumentException>(() => app.AddRequest(alice, g2, reason));
        }

        [Fact]
        public async Task Create_GroupOfAnotherBlock_IsRefused()
        {
            var alice = await app.AddStudent("Alice", await app.AddGroup(await app.AddBlock("B1"), "1", 10));
            var b2g1 = await app.AddGroup(await app.AddBlock("B2"), "1", 10);

            await Assert.ThrowsAsync<ArgumentException>(() => app.AddRequest(alice, b2g1));
        }

        [Fact]
        public async Task Create_SecondPendingRequestInSameBlock_IsRefused()
        {
            var b2 = await app.AddBlock("B2");
            var alice = await app.AddStudent("Alice", await app.AddGroup(b2, "1", 10));
            var g2 = await app.AddGroup(b2, "2", 10);
            await app.AddRequest(alice, g2);

            await Assert.ThrowsAsync<ArgumentException>(() => app.AddRequest(alice, g2));
        }
    }
}
