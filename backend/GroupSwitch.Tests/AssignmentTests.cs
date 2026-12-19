using GroupSwitch.Business.Interfaces;

namespace GroupSwitch.Tests
{
    public class AssignmentTests : IDisposable
    {
        private readonly TestApp app = new();
        public void Dispose() => app.Dispose();

        [Fact]
        public async Task Assign_FullGroup_IsRefused()
        {
            var b1 = await app.AddBlock("B1");
            var group = await app.AddGroup(b1, "1", capacity: 1);
            await app.AddStudent("Alice", group);
            var bob = await app.AddStudent("Bob");

            await Assert.ThrowsAsync<ArgumentException>(() => app.Use((IAssignmentService s) => s.Assign(bob, group)));

            Assert.Empty(await app.GroupsOf(bob));
        }

        [Fact]
        public async Task Student_CanHaveOneGroupInEachBlock()
        {
            var g1 = await app.AddGroup(await app.AddBlock("B2"), "1", 10);
            var g2 = await app.AddGroup(await app.AddBlock("B3"), "1", 10);

            var alice = await app.AddStudent("Alice", g1, g2);

            Assert.Equal(new List<int> { g1, g2 }, await app.GroupsOf(alice));
        }

        [Fact]
        public async Task Assign_OtherGroupOfSameBlock_ReplacesOnlyThisAssignment()
        {
            var b2 = await app.AddBlock("B2");
            var b2g1 = await app.AddGroup(b2, "1", 10);
            var b2g2 = await app.AddGroup(b2, "2", 10);
            var b3g1 = await app.AddGroup(await app.AddBlock("B3"), "1", 10);
            var alice = await app.AddStudent("Alice", b2g1, b3g1);

            await app.Use((IAssignmentService s) => s.Assign(alice, b2g2));

            Assert.Equal(new List<int> { b2g2, b3g1 }, await app.GroupsOf(alice)); // plus b2g1, toujours b3g1
        }
    }
}
