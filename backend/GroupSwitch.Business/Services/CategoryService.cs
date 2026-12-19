using GroupSwitch.Business.Dtos;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.DataAccess;
using GroupSwitch.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Business.Services
{
    public class CategoryService : ICategoryService
    {
        private readonly GroupSwitchContext context;

        public CategoryService(GroupSwitchContext _context)
        {
            context = _context;
        }

        public async Task<List<CategoryDTO>> List()
        {
            var categories = await context.VirtualCategories
                .AsNoTracking()
                .OrderBy(c => c.Name)
                .ToListAsync();

            return categories.Select(c => Mapper.ToDTO(c)).ToList();
        }

        public async Task<CategoryDTO> Create(CategoryInputDTO newCategory)
        {
            if (string.IsNullOrWhiteSpace(newCategory.Name))
                throw new ArgumentException("Le nom de la catégorie est obligatoire");

            if (await context.VirtualCategories.AnyAsync(c => c.Name == newCategory.Name))
                throw new ArgumentException("Cette catégorie existe déjà");

            var category = new VirtualCategory { Name = newCategory.Name };

            context.VirtualCategories.Add(category);
            await context.SaveChangesAsync();

            return Mapper.ToDTO(category);
        }

        public async Task<bool> Delete(int id)
        {
            var oldCategory = await context.VirtualCategories.FirstOrDefaultAsync(c => c.Id == id);

            if (oldCategory is null) return false;

            context.VirtualCategories.Remove(oldCategory);
            await context.SaveChangesAsync();

            return true;
        }
    }
}
