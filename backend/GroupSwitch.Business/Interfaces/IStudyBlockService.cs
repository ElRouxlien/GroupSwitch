using GroupSwitch.Business.Dtos;

namespace GroupSwitch.Business.Interfaces
{
    public interface IStudyBlockService
    {
        public Task<List<StudyBlockDTO>> List();
        public Task<StudyBlockDTO?> Get(int id);
        public Task<StudyBlockDTO> Create(StudyBlockInputDTO newBlock);
        public Task<StudyBlockDTO?> Update(int id, StudyBlockInputDTO newBlock);

        // les groupes d'un bloc
        public Task<GroupDTO?> CreateGroup(int blockId, GroupInputDTO newGroup);
        public Task<GroupDTO?> UpdateGroup(int groupId, GroupInputDTO newGroup);
    }
}
