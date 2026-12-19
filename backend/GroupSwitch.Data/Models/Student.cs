using System.ComponentModel.DataAnnotations;

namespace GroupSwitch.Data.Models
{
    // Etudiant : personne inscrite dans la formation
    public class Student
    {
        public int Id { get; set; } // clé primaire (convention EF)

        // identifiant stable de l'école, il servira de référence dans les fichiers CSV
        [MaxLength(20)]
        public string Matricule { get; set; } = string.Empty;

        [MaxLength(50)]
        public string FirstName { get; set; } = string.Empty;

        [MaxLength(50)]
        public string LastName { get; set; } = string.Empty;

        [MaxLength(200)]
        public string? Email { get; set; } // facultatif

        // un étudiant possède plusieurs affectations (une par bloc qu'il suit)
        public List<Assignment> Assignments { get; set; } = new();

        // many to many : EF crée la table intermédiaire tout seul
        public List<VirtualCategory> Categories { get; set; } = new();
    }
}
