using GroupSwitch.Business.Dtos;

namespace GroupSwitch.Business.Interfaces
{
    public interface ISolutionService
    {
        // solutions candidates pour une demande, null si la demande n'existe pas
        public Task<List<SolutionDTO>?> FindSolutions(int requestId);
    }
}
