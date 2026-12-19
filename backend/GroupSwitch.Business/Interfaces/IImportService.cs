using GroupSwitch.Business.Dtos;

namespace GroupSwitch.Business.Interfaces
{
    public interface IImportService
    {
        public Task<ImportReportDTO> ImportStudents(Stream file);
        public Task<ImportReportDTO> ImportGroups(Stream file);
        public Task<ImportReportDTO> ImportAssignments(Stream file);
    }
}
