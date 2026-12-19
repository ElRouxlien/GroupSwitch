using GroupSwitch.Business.Dtos;

namespace GroupSwitch.Business.Interfaces
{
    public interface IExchangeService
    {
        // cherche des cycles d'échange parmi les demandes en attente d'un bloc
        public Task<List<ExchangeProposalDTO>> FindProposals(int blockId);

        // applique tous les changements d'un cycle, ou aucun
        public Task<List<ChangeRequestDTO>> Apply(List<int> requestIds);
    }
}
