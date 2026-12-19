using GroupSwitch.Business.Dtos;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GroupSwitch.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize] // il faut au minimum être authentifié
    public class StudyBlocksController : ControllerBase
    {
        private readonly IStudyBlockService blockService;

        public StudyBlocksController(IStudyBlockService _blockService)
        {
            blockService = _blockService;
        }

        // Lecture : accessible aux 2 rôles.
        // L'étudiant en a besoin pour choisir un groupe (nom, capacité, nombre d'inscrits : aucune donnée personnelle)
        [HttpGet]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(IEnumerable<StudyBlockDTO>))]
        public async Task<IActionResult> List()
        {
            return Ok(await blockService.List());
        }

        [HttpGet("{id}", Name = nameof(GetBlock))]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(StudyBlockDTO))]
        public async Task<IActionResult> GetBlock(int id)
        {
            var block = await blockService.Get(id);
            if (block is null) return NotFound("Block not found");
            return Ok(block);
        }

        // Ecriture : réservée au coordinateur (cet attribut remplace celui du contrôleur pour cette méthode)
        [Authorize(Roles = Roles.Coordinator)]
        [HttpPost]
        [ProducesResponseType(StatusCodes.Status201Created, Type = typeof(StudyBlockDTO))]
        [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(string))]
        public async Task<IActionResult> Create([FromBody] StudyBlockInputDTO newBlock)
        {
            try
            {
                var block = await blockService.Create(newBlock);
                return CreatedAtAction(nameof(GetBlock), new { id = block.Id }, block);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [Authorize(Roles = Roles.Coordinator)]
        [HttpPut("{id}")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(StudyBlockDTO))]
        [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(string))]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Update(int id, [FromBody] StudyBlockInputDTO newBlock)
        {
            try
            {
                var updatedBlock = await blockService.Update(id, newBlock);
                if (updatedBlock is null) return NotFound("Block not found");
                return Ok(updatedBlock);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        // ajoute un groupe dans un bloc : POST api/studyblocks/1/groups
        [Authorize(Roles = Roles.Coordinator)]
        [HttpPost("{id}/groups")]
        [ProducesResponseType(StatusCodes.Status201Created, Type = typeof(GroupDTO))]
        [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(string))]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> CreateGroup(int id, [FromBody] GroupInputDTO newGroup)
        {
            try
            {
                var group = await blockService.CreateGroup(id, newGroup);
                if (group is null) return NotFound("Block not found");
                return StatusCode(StatusCodes.Status201Created, group);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        // modifie un groupe (nom, capacité) : PUT api/studyblocks/groups/3
        [Authorize(Roles = Roles.Coordinator)]
        [HttpPut("groups/{groupId}")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(GroupDTO))]
        [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(string))]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> UpdateGroup(int groupId, [FromBody] GroupInputDTO newGroup)
        {
            try
            {
                var updatedGroup = await blockService.UpdateGroup(groupId, newGroup);
                if (updatedGroup is null) return NotFound("Group not found");
                return Ok(updatedGroup);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
        }
    }
}
