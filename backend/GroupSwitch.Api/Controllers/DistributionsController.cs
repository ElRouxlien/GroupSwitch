using GroupSwitch.Business.Dtos;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GroupSwitch.Api.Controllers
{
    // Première répartition des étudiants : réservée au coordinateur
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = Roles.Coordinator)]
    public class DistributionsController : ControllerBase
    {
        private readonly IDistributionService distributionService;

        public DistributionsController(IDistributionService _distributionService)
        {
            distributionService = _distributionService;
        }

        [HttpPost("block/{blockId}")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(DistributionResultDTO))]
        [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(string))]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Distribute(int blockId, [FromBody] DistributionInputDTO input)
        {
            try
            {
                var result = await distributionService.Distribute(blockId, input);
                if (result is null) return NotFound("Block not found");
                return Ok(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
        }
    }
}
