using GroupSwitch.Business.Dtos;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.DataAccess;
using GroupSwitch.Data.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Business.Services
{
    public class UserService : IUserService
    {
        private readonly GroupSwitchContext context;

        // PasswordHasher : classe fournie par ASP.NET pour hacher un mot de passe (avec un sel aléatoire)
        // et pour vérifier un mot de passe par rapport à son hachage
        private readonly PasswordHasher<User> hasher = new();

        public UserService(GroupSwitchContext _context)
        {
            context = _context;
        }

        public async Task<UserDTO?> Get(UserLoginDTO userLogin)
        {
            var user = await context.Users.FirstOrDefaultAsync(u => u.Username == userLogin.Username);

            // même réponse (null) si le compte n'existe pas ou si le mot de passe est faux
            if (user is null) return null;

            var result = hasher.VerifyHashedPassword(user, user.PasswordHash, userLogin.Password);

            if (result == PasswordVerificationResult.Failed) return null;

            return Mapper.ToDTO(user);
        }

        public async Task<List<UserDTO>> List()
        {
            var users = await context.Users
                .AsNoTracking()
                .OrderBy(u => u.Username)
                .ToListAsync();

            // le DTO ne contient pas le hachage du mot de passe
            return users.Select(u => Mapper.ToDTO(u)).ToList();
        }

        public async Task<UserDTO> Create(UserInputDTO newUser)
        {
            if (string.IsNullOrWhiteSpace(newUser.Username))
                throw new ArgumentException("Le nom d'utilisateur est obligatoire");

            if (string.IsNullOrEmpty(newUser.Password) || newUser.Password.Length < 8)
                throw new ArgumentException("Le mot de passe doit faire au moins 8 caractères");

            if (newUser.Role != Roles.Coordinator && newUser.Role != Roles.Student)
                throw new ArgumentException("Le rôle doit être Coordinator ou Student");

            if (await context.Users.AnyAsync(u => u.Username == newUser.Username))
                throw new ArgumentException("Ce nom d'utilisateur existe déjà");

            // un compte Student doit être lié à un étudiant existant
            if (newUser.Role == Roles.Student)
            {
                if (newUser.StudentId is null || !await context.Students.AnyAsync(s => s.Id == newUser.StudentId))
                    throw new ArgumentException("Un compte Student doit être lié à un étudiant existant");

                if (await context.Users.AnyAsync(u => u.StudentId == newUser.StudentId))
                    throw new ArgumentException("Cet étudiant a déjà un compte");
            }

            var user = new User
            {
                Username = newUser.Username,
                Role = newUser.Role,
                StudentId = newUser.Role == Roles.Student ? newUser.StudentId : null
            };
            user.PasswordHash = hasher.HashPassword(user, newUser.Password);

            context.Users.Add(user);
            await context.SaveChangesAsync();

            return Mapper.ToDTO(user);
        }

        public async Task CreateFirstCoordinator(string? username, string? password)
        {
            // s'il y a déjà un coordinateur on ne fait rien
            if (await context.Users.AnyAsync(u => u.Role == Roles.Coordinator)) return;

            // rien n'est configuré dans les secrets => on ne crée pas de compte
            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password)) return;

            await Create(new UserInputDTO(username, password, Roles.Coordinator, null));
        }
    }
}
