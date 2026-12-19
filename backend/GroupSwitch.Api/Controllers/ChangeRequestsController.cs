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
    public class ChangeRequestsController : ControllerBase
    {
        private readonly IChangeRequestService requestService;
        private readonly IAnalysisService analysisService;
        private readonly ISolutionService solutionService;

        public ChangeRequestsController(IChangeRequestService _requestService, IAnalysisService _analysisService,
                                        ISolutionService _solutionService)
        {
            requestService = _requestService;
            analysisService = _analysisService;
            solutionService = _solutionService;
        }

        // ----- côté étudiant : uniquement SES demandes -----

        [Authorize(Roles = Roles.Student)]
        [HttpGet("mine")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(IEnumerable<ChangeRequestDTO>))]
        public async Task<IActionResult> ListMine()
        {
            return Ok(await requestService.ListByStudent(GetStudentId()));
        }

        [Authorize(Roles = Roles.Student)]
        [HttpPost]
        [ProducesResponseType(StatusCodes.Status201Created, Type = typeof(ChangeRequestDTO))]
        [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(string))]
        public async Task<IActionResult> Create([FromBody] ChangeRequestInputDTO newRequest)
        {
            try
            {
                // l'étudiant ne peut créer une demande que pour lui-même : son id vient du token
                var request = await requestService.Create(GetStudentId(), newRequest);
                return StatusCode(StatusCodes.Status201Created, request);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        // ----- côté coordinateur -----

        [Authorize(Roles = Roles.Coordinator)]
        [HttpGet]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(IEnumerable<ChangeRequestDTO>))]
        public async Task<IActionResult> List()
        {
            return Ok(await requestService.List());
        }

        [Authorize(Roles = Roles.Coordinator)]
        [HttpPost("{id}/accept")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(ChangeRequestDTO))]
        [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(string))]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Accept(int id)
        {
            try
            {
                var request = await requestService.Accept(id);
                if (request is null) return NotFound("Request not found");
                return Ok(request);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [Authorize(Roles = Roles.Coordinator)]
        [HttpPost("{id}/refuse")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(ChangeRequestDTO))]
        [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(string))]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Refuse(int id)
        {
            try
            {
                var request = await requestService.Refuse(id);
                if (request is null) return NotFound("Request not found");
                return Ok(request);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        // demande à l'IA d'analyser le motif (aide à la lecture, aucune décision n'est prise)
        [Authorize(Roles = Roles.Coordinator)]
        [HttpPost("{id}/analysis")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(RequestAnalysisDTO))]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status503ServiceUnavailable, Type = typeof(string))]
        public async Task<IActionResult> Analyze(int id)
        {
            var result = await analysisService.Analyze(id);
            if (result is null) return NotFound("Request not found");
            if (result.Analysis is null) return StatusCode(StatusCodes.Status503ServiceUnavailable, result.Error);
            return Ok(result.Analysis);
        }

        // dernière analyse enregistrée
        [Authorize(Roles = Roles.Coordinator)]
        [HttpGet("{id}/analysis")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(RequestAnalysisDTO))]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetAnalysis(int id)
        {
            var analysis = await analysisService.Get(id);
            if (analysis is null) return NotFound("Analysis not found");
            return Ok(analysis);
        }

        // solutions candidates, vérifiées par le backend (capacités, horaires, critères du motif)
        [Authorize(Roles = Roles.Coordinator)]
        [HttpGet("{id}/solutions")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(IEnumerable<SolutionDTO>))]
        [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(string))]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> FindSolutions(int id)
        {
            try
            {
                var solutions = await solutionService.FindSolutions(id);
                if (solutions is null) return NotFound("Request not found");
                return Ok(solutions);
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
