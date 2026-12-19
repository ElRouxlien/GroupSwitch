using GroupSwitch.Business.Dtos;
using GroupSwitch.Data.Models;

namespace GroupSwitch.Business.Interfaces
{
    public interface IScheduleService
    {
        // récupère les horaires d'un bloc depuis Hyperplanning et remplace les anciens
        public Task<ScheduleRefreshDTO?> Refresh(int blockId);

        public Task<List<SessionDTO>> ListByBlock(int blockId);
        public Task<List<SessionDTO>> ListByStudent(int studentId);
        public Task<List<ConflictDTO>> FindConflicts(int studentId);

        // conflits à venir avant et après un changement de groupe
        public Task<ChangeCheckDTO> CheckChange(int studentId, int newGroupId);

        // séances à venir de l'étudiant s'il était dans newGroup (à la place de son groupe actuel du bloc)
        public Task<List<CourseSession>> GetSessionsWithGroup(int studentId, int newGroupId);
    }
}
