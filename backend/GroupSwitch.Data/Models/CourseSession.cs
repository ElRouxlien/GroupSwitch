using System.ComponentModel.DataAnnotations;

namespace GroupSwitch.Data.Models
{
    // Une séance de cours récupérée depuis Hyperplanning (une date précise, pas une série).
    // Si une séance concerne 2 groupes, il y a 2 lignes : une par groupe.
    public class CourseSession
    {
        public int Id { get; set; }

        public StudyBlock? StudyBlock { get; set; } // Ref C#

        public int StudyBlockId { get; set; } // FK

        [MaxLength(200)]
        public string Subject { get; set; } = string.Empty; // matière

        // nom du groupe dans Hyperplanning, null si la séance concerne tout le bloc
        [MaxLength(100)]
        public string? GroupName { get; set; }

        [MaxLength(200)]
        public string Teacher { get; set; } = string.Empty;

        [MaxLength(200)]
        public string Room { get; set; } = string.Empty;

        // heure locale de l'école, comme affichée dans Hyperplanning
        public DateTime Start { get; set; }

        public DateTime End { get; set; }
    }
}
