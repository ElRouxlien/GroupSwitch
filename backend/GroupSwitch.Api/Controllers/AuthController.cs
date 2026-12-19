using GroupSwitch.Business.Dtos;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace GroupSwitch.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class AuthController : ControllerBase
    {
        private readonly IConfiguration configuration;
        private readonly IUserService userService;

        public AuthController(IConfiguration _configuration, IUserService _userService)
        {
            configuration = _configuration;
            userService = _userService;
        }

        [AllowAnonymous] // le login est le seul endpoint public
        [Route("login")]
        [HttpPost]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(string))]
        [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(string))]
        [ProducesResponseType(StatusCodes.Status401Unauthorized, Type = typeof(string))]
        public async Task<IActionResult> Login([FromBody] UserLoginDTO user)
        {
            if (string.IsNullOrEmpty(user.Username) || string.IsNullOrEmpty(user.Password))
                return BadRequest("Invalid user credentials");

            var loggedInUser = await userService.Get(user);

            // même message si le compte n'existe pas ou si le mot de passe est faux :
            // on ne révèle pas si un compte existe
            if (loggedInUser is null) return Unauthorized("Invalid user credentials");

            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, loggedInUser.Id.ToString()),
                new Claim(ClaimTypes.Name, loggedInUser.Username),
                new Claim(ClaimTypes.Role, loggedInUser.Role),
            };

            // claim privée : l'étudiant lié au compte (uniquement pour le rôle Student)
            if (loggedInUser.StudentId is not null)
            {
                claims.Add(new Claim("StudentId", loggedInUser.StudentId.Value.ToString()));
            }

            var token = new JwtSecurityToken
                (
                    issuer: configuration["Jwt:Issuer"],
                    audience: configuration["Jwt:Audience"],
                    claims: claims,
                    expires: DateTime.UtcNow.AddMinutes(30),
                    notBefore: DateTime.UtcNow,
                    signingCredentials: new SigningCredentials(
                    new SymmetricSecurityKey(Encoding.UTF8.GetBytes(configuration["Jwt:Key"]!)),
                    SecurityAlgorithms.HmacSha256)
                );
            var tokenString = new JwtSecurityTokenHandler().WriteToken(token);
            return Ok(tokenString);
        }

        // gestion des comptes : réservée au coordinateur

        [Authorize(Roles = Roles.Coordinator)]
        [HttpGet("users")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(IEnumerable<UserDTO>))]
        public async Task<IActionResult> ListUsers()
        {
            return Ok(await userService.List());
        }

        [Authorize(Roles = Roles.Coordinator)]
        [HttpPost("users")]
        [ProducesResponseType(StatusCodes.Status201Created, Type = typeof(UserDTO))]
        [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(string))]
        public async Task<IActionResult> CreateUser([FromBody] UserInputDTO newUser)
        {
            try
            {
                var user = await userService.Create(newUser);
                return StatusCode(StatusCodes.Status201Created, user);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
        }
    }
}
