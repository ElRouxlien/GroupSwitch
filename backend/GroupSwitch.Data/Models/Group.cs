using System.ComponentModel.DataAnnotations;

namespace GroupSwitch.Data.Models
{
    // Groupe pédagogique : groupe d'un bloc d'études, avec une capacité maximale
    public class Group
    {
        public int Id { get; set; }

        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        public int Capacity { get; set; } // capacité maximale

        // nom du groupe dans Hyperplanning (ex : "1"), null s'il n'est pas configuré
        [MaxLength(100)]
        public string? ScheduleName { get; set; }

        public StudyBlock? StudyBlock { get; set; } // Ref C# (propriété de navigation)

        public int StudyBlockId { get; set; } // FK

        public List<Assignment> Assignments { get; set; } = new();
    }
}
