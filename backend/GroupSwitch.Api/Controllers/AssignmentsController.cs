using GroupSwitch.Business.Dtos;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GroupSwitch.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class AssignmentsController : ControllerBase
    {
        private readonly IAssignmentService assignmentService;

        public AssignmentsController(IAssignmentService _assignmentService)
        {
            assignmentService = _assignmentService;
        }

        // les affectations de l'étudiant connecté
        [Authorize(Roles = Roles.Student)]
        [HttpGet("mine")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(IEnumerable<AssignmentDTO>))]
        public async Task<IActionResult> ListMine()
        {
            // l'identité vient du token validé, jamais d'un paramètre envoyé par le frontend
            var studentId = int.Parse(User.Claims.First(c => c.Type == "StudentId").Value);

            return Ok(await assignmentService.ListByStudent(studentId));
        }

        [Authorize(Roles = Roles.Coordinator)]
        [HttpGet("student/{studentId}")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(IEnumerable<AssignmentDTO>))]
        public async Task<IActionResult> ListByStudent(int studentId)
        {
            return Ok(await assignmentService.ListByStudent(studentId));
        }

        // affecte un étudiant à un groupe (ou le change de groupe dans ce bloc)
        [Authorize(Roles = Roles.Coordinator)]
        [HttpPost]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(AssignmentDTO))]
        [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(string))]
        public async Task<IActionResult> Assign([FromBody] AssignDTO assign)
        {
            try
            {
                var assignment = await assignmentService.Assign(assign.StudentId, assign.GroupId);
                return Ok(assignment);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [Authorize(Roles = Roles.Coordinator)]
        [HttpDelete("{id}")]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> Delete(int id)
        {
            var result = await assignmentService.Delete(id);
            if (!result) return NotFound("Assignment not found");
            return NoContent();
        }
    }
}
