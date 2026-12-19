using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GroupSwitch.Api.Controllers
{
    // Export des listes de groupes : réservé au coordinateur
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = Roles.Coordinator)]
    public class ExportsController : ControllerBase
    {
        private readonly IExportService exportService;

        public ExportsController(IExportService _exportService)
        {
            exportService = _exportService;
        }

        // tout le bloc : GET api/exports/block/1/csv
        // un seul groupe : GET api/exports/block/1/csv?groupId=3
        [HttpGet("block/{blockId}/csv")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(FileContentResult))]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> ExportCsv(int blockId, [FromQuery] int? groupId)
        {
            var file = await exportService.ExportCsv(blockId, groupId);
            if (file is null) return NotFound("Block or group not found");
            return File(file.Content, "text/csv; charset=utf-8", file.FileName);
        }

        [HttpGet("block/{blockId}/pdf")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(FileContentResult))]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> ExportPdf(int blockId, [FromQuery] int? groupId)
        {
            var file = await exportService.ExportPdf(blockId, groupId);
            if (file is null) return NotFound("Block or group not found");
            return File(file.Content, "application/pdf", file.FileName);
        }
    }
}
