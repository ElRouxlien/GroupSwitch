using GroupSwitch.Business.Dtos;

namespace GroupSwitch.Business.Interfaces
{
    public interface IAnalysisService
    {
        public Task<AnalysisResultDTO?> Analyze(int requestId);
        public Task<RequestAnalysisDTO?> Get(int requestId);
    }
}
