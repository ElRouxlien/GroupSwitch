using GroupSwitch.Business.Dtos;

namespace GroupSwitch.Business.Interfaces
{
    public interface IDistributionService
    {
        public Task<DistributionResultDTO?> Distribute(int blockId, DistributionInputDTO input);
    }
}
