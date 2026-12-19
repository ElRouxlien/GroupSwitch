using GroupSwitch.Business.Dtos;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GroupSwitch.Api.Controllers
{
    // Echanges en chaîne : réservé au coordinateur
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = Roles.Coordinator)]
    public class ExchangesController : ControllerBase
    {
        private readonly IExchangeService exchangeService;

        public ExchangesController(IExchangeService _exchangeService)
        {
            exchangeService = _exchangeService;
        }

        // propose des cycles d'échange pour un bloc (rien n'est modifié en DB)
        // Si le coordinateur refuse une proposition, il ne l'applique simplement pas :
        // les demandes restent en attente.
        [HttpGet("block/{blockId}")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(IEnumerable<ExchangeProposalDTO>))]
        public async Task<IActionResult> FindProposals(int blockId)
        {
            return Ok(await exchangeService.FindProposals(blockId));
        }

        // valide une proposition : tous les changements sont appliqués, ou aucun
        [HttpPost("apply")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(IEnumerable<ChangeRequestDTO>))]
        [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(string))]
        public async Task<IActionResult> Apply([FromBody] ApplyExchangeDTO exchange)
        {
            try
            {
                var requests = await exchangeService.Apply(exchange.RequestIds);
                return Ok(requests);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
        }
    }
}
