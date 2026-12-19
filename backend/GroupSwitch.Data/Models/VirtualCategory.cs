using System.ComponentModel.DataAnnotations;

namespace GroupSwitch.Data.Models
{
    // Catégorie virtuelle : caractéristique administrative d'un étudiant (B1, B2, dispenses externes, allègement, ...)
    // Elle ne remplace pas les affectations réelles et n'est visible que par le coordinateur
    public class VirtualCategory
    {
        public int Id { get; set; }

        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        public List<Student> Students { get; set; } = new();
    }
}
