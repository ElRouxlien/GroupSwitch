using GroupSwitch.Business.Dtos;

namespace GroupSwitch.Business.Interfaces
{
    public interface ICategoryService
    {
        public Task<List<CategoryDTO>> List();
        public Task<CategoryDTO> Create(CategoryInputDTO newCategory);
        public Task<bool> Delete(int id);
    }
}
