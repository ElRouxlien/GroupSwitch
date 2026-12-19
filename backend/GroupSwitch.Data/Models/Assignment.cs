namespace GroupSwitch.Data.Models
{
    // Affectation : association entre un étudiant et un groupe d'un bloc d'études
    // C'est la "table intermédiaire" entre Student et Group, comme BrickAvailability au cours
    public class Assignment
    {
        public int Id { get; set; }

        public Student? Student { get; set; } // Ref C#

        public int StudentId { get; set; } // FK

        public Group? Group { get; set; } // Ref C#

        public int GroupId { get; set; } // FK
    }
}
