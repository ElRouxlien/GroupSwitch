using GroupSwitch.Business.Dtos;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GroupSwitch.Api.Controllers
{
    // Les catégories virtuelles sont gérées uniquement par le coordinateur
    // et ne sont jamais visibles par les étudiants
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = Roles.Coordinator)]
    public class CategoriesController : ControllerBase
    {
        private readonly ICategoryService categoryService;

        public CategoriesController(ICategoryService _categoryService)
        {
            categoryService = _categoryService;
        }

        [HttpGet]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(IEnumerable<CategoryDTO>))]
        public async Task<IActionResult> List()
        {
            return Ok(await categoryService.List());
        }

        [HttpPost]
        [ProducesResponseType(StatusCodes.Status201Created, Type = typeof(CategoryDTO))]
        [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(string))]
        public async Task<IActionResult> Create([FromBody] CategoryInputDTO newCategory)
        {
            try
            {
                var category = await categoryService.Create(newCategory);
                return StatusCode(StatusCodes.Status201Created, category);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [HttpDelete("{id}")]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> Delete(int id)
        {
            var result = await categoryService.Delete(id);
            if (!result) return NotFound("Category not found");
            return NoContent();
        }
    }
}
