using GroupSwitch.Business.Dtos;

namespace GroupSwitch.Business.Interfaces
{
    public interface IAssignmentService
    {
        public Task<List<AssignmentDTO>> ListByStudent(int studentId);
        public Task<AssignmentDTO> Assign(int studentId, int groupId);
        public Task<bool> Delete(int id);
    }
}
