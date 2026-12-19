using GroupSwitch.Business.Dtos;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GroupSwitch.Api.Controllers
{
    // Import des fichiers CSV : réservé au coordinateur
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = Roles.Coordinator)]
    [RequestSizeLimit(5_000_000)] // 5 Mo maximum
    public class ImportsController : ControllerBase
    {
        private readonly IImportService importService;

        public ImportsController(IImportService _importService)
        {
            importService = _importService;
        }

        [HttpPost("students")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(ImportReportDTO))]
        [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(string))]
        public async Task<IActionResult> ImportStudents(IFormFile file)
        {
            return await Import(file, importService.ImportStudents);
        }

        [HttpPost("groups")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(ImportReportDTO))]
        [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(string))]
        public async Task<IActionResult> ImportGroups(IFormFile file)
        {
            return await Import(file, importService.ImportGroups);
        }

        [HttpPost("assignments")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(ImportReportDTO))]
        [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(string))]
        public async Task<IActionResult> ImportAssignments(IFormFile file)
        {
            return await Import(file, importService.ImportAssignments);
        }

        // les 3 endpoints ne diffèrent que par la méthode du service à appeler => on la passe en paramètre (Func)
        private async Task<IActionResult> Import(IFormFile file, Func<Stream, Task<ImportReportDTO>> import)
        {
            try
            {
                using var stream = file.OpenReadStream();
                return Ok(await import(stream)); // les lignes refusées sont dans le rapport
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message); // fichier entier inutilisable (mauvais en-tête ou encodage)
            }
        }
    }
}
