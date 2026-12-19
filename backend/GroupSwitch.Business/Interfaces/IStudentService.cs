using GroupSwitch.Business.Dtos;

namespace GroupSwitch.Business.Interfaces
{
    public interface IStudentService
    {
        public Task<List<StudentDTO>> List();
        public Task<StudentDTO?> Get(int id);
        public Task<StudentDTO> Create(StudentInputDTO newStudent);
        public Task<StudentDTO?> Update(int id, StudentInputDTO newStudent);
        public Task<bool> Delete(int id);
        public Task<StudentDTO?> SetCategories(int id, List<int> categoryIds);
    }
}
