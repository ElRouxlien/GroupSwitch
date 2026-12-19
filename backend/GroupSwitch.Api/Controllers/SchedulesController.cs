using GroupSwitch.Business.Dtos;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Business.Scraping;
using GroupSwitch.Data.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GroupSwitch.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class SchedulesController : ControllerBase
    {
        private readonly IScheduleService scheduleService;

        public SchedulesController(IScheduleService _scheduleService)
        {
            scheduleService = _scheduleService;
        }

        // ----- côté étudiant : uniquement SON horaire -----

        [Authorize(Roles = Roles.Student)]
        [HttpGet("mine")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(IEnumerable<SessionDTO>))]
        public async Task<IActionResult> ListMine()
        {
            return Ok(await scheduleService.ListByStudent(GetStudentId()));
        }

        [Authorize(Roles = Roles.Student)]
        [HttpGet("mine/conflicts")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(IEnumerable<ConflictDTO>))]
        public async Task<IActionResult> FindMyConflicts()
        {
            return Ok(await scheduleService.FindConflicts(GetStudentId()));
        }

        // ----- côté coordinateur -----

        // lance la récupération réelle depuis Hyperplanning (quelques secondes)
        [Authorize(Roles = Roles.Coordinator)]
        [HttpPost("block/{blockId}/refresh")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(ScheduleRefreshDTO))]
        [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(string))]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status503ServiceUnavailable, Type = typeof(string))]
        public async Task<IActionResult> Refresh(int blockId)
        {
            try
            {
                var result = await scheduleService.Refresh(blockId);
                if (result is null) return NotFound("Block not found");
                return Ok(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (ScheduleUnavailableException ex)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, ex.Message); // les anciens horaires sont gardés
            }
        }

        [Authorize(Roles = Roles.Coordinator)]
        [HttpGet("block/{blockId}")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(IEnumerable<SessionDTO>))]
        public async Task<IActionResult> ListByBlock(int blockId)
        {
            return Ok(await scheduleService.ListByBlock(blockId));
        }

        [Authorize(Roles = Roles.Coordinator)]
        [HttpGet("student/{studentId}")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(IEnumerable<SessionDTO>))]
        public async Task<IActionResult> ListByStudent(int studentId)
        {
            return Ok(await scheduleService.ListByStudent(studentId));
        }

        [Authorize(Roles = Roles.Coordinator)]
        [HttpGet("student/{studentId}/conflicts")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(IEnumerable<ConflictDTO>))]
        public async Task<IActionResult> FindConflicts(int studentId)
        {
            return Ok(await scheduleService.FindConflicts(studentId));
        }

        // effet d'un changement de groupe sur les conflits de l'étudiant, sans rien modifier
        [Authorize(Roles = Roles.Coordinator)]
        [HttpGet("student/{studentId}/check/{groupId}")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(ChangeCheckDTO))]
        [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(string))]
        public async Task<IActionResult> CheckChange(int studentId, int groupId)
        {
            try
            {
                return Ok(await scheduleService.CheckChange(studentId, groupId));
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        // récupère l'id de l'étudiant connecté dans la claim "StudentId" du token
        private int GetStudentId()
        {
            return int.Parse(User.Claims.First(c => c.Type == "StudentId").Value);
        }
    }
}
