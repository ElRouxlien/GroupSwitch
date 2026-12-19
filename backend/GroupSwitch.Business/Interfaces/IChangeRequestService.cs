using GroupSwitch.Business.Dtos;

namespace GroupSwitch.Business.Interfaces
{
    public interface IChangeRequestService
    {
        public Task<List<ChangeRequestDTO>> List();
        public Task<List<ChangeRequestDTO>> ListByStudent(int studentId);
        public Task<ChangeRequestDTO> Create(int studentId, ChangeRequestInputDTO newRequest);
        public Task<ChangeRequestDTO?> Accept(int id);
        public Task<ChangeRequestDTO?> Refuse(int id);
    }
}
