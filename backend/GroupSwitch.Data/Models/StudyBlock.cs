using System.ComponentModel.DataAnnotations;

namespace GroupSwitch.Data.Models
{
    // Bloc d'études (B1, B2, B3, ...)
    public class StudyBlock
    {
        public int Id { get; set; }

        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        // nom de la promotion dans Hyperplanning (ex : "IODA B2"), null si elle n'est pas configurée
        [MaxLength(100)]
        public string? ScheduleName { get; set; }

        // date de la dernière récupération des horaires, null si elle n'a jamais été faite
        public DateTime? ScheduleUpdatedAt { get; set; }

        // séances récupérées depuis Hyperplanning
        public List<CourseSession> Sessions { get; set; } = new();

        // un bloc contient plusieurs groupes
        public List<Group> Groups { get; set; } = new();
    }
}
