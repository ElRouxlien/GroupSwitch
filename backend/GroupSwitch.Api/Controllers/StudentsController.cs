using GroupSwitch.Business.Dtos;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GroupSwitch.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = Roles.Coordinator)] // tout le contrôleur est réservé au coordinateur
    public class StudentsController : ControllerBase
    {
        private readonly IStudentService studentService;

        public StudentsController(IStudentService _studentService)
        {
            studentService = _studentService;
        }

        [HttpGet]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(IEnumerable<StudentDTO>))]
        public async Task<IActionResult> List()
        {
            return Ok(await studentService.List());
        }

        [HttpGet("{id}", Name = nameof(GetStudent))]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(StudentDTO))]
        public async Task<IActionResult> GetStudent(int id)
        {
            var student = await studentService.Get(id);
            if (student is null) return NotFound("Student not found");
            return Ok(student);
        }

        [HttpPost]
        [ProducesResponseType(StatusCodes.Status201Created, Type = typeof(StudentDTO))]
        [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(string))]
        public async Task<IActionResult> Create([FromBody] StudentInputDTO newStudent)
        {
            try
            {
                var student = await studentService.Create(newStudent);
                return CreatedAtAction(nameof(GetStudent), new { id = student.Id }, student); // 201
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message); // 400
            }
        }

        [HttpPut("{id}")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(StudentDTO))]
        [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(string))]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Update(int id, [FromBody] StudentInputDTO newStudent)
        {
            try
            {
                var updatedStudent = await studentService.Update(id, newStudent);
                if (updatedStudent is null) return NotFound("Student not found");
                return Ok(updatedStudent);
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
            var result = await studentService.Delete(id);
            if (!result) return NotFound("Student not found"); // 404
            return NoContent(); // 204
        }

        // remplace les catégories virtuelles d'un étudiant
        [HttpPut("{id}/categories")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(StudentDTO))]
        [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(string))]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> SetCategories(int id, [FromBody] List<int> categoryIds)
        {
            try
            {
                var student = await studentService.SetCategories(id, categoryIds);
                if (student is null) return NotFound("Student not found");
                return Ok(student);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
        }
    }
}
