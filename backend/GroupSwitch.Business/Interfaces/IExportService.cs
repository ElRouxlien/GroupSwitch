using GroupSwitch.Business.Dtos;

namespace GroupSwitch.Business.Interfaces
{
    public interface IExportService
    {
        // groupId null => tous les groupes du bloc
        public Task<ExportFileDTO?> ExportCsv(int blockId, int? groupId);
        public Task<ExportFileDTO?> ExportPdf(int blockId, int? groupId);
    }
}
