using GroupSwitch.Business.Dtos;

namespace GroupSwitch.Business.Interfaces
{
    public interface IUserService
    {
        // retourne null si le login ou le mot de passe est incorrect
        public Task<UserDTO?> Get(UserLoginDTO userLogin);
        public Task<List<UserDTO>> List();
        public Task<UserDTO> Create(UserInputDTO newUser);

        // crée le premier compte coordinateur s'il n'y en a pas encore
        public Task CreateFirstCoordinator(string? username, string? password);
    }
}
