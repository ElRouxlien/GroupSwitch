using System.ComponentModel.DataAnnotations;

namespace GroupSwitch.Data.Models
{
    // les 2 rôles de l'application, utilisés dans [Authorize(Roles = ...)]
    public static class Roles
    {
        public const string Coordinator = "Coordinator";
        public const string Student = "Student";
    }

    // Compte utilisateur (pour la connexion)
    public class User
    {
        public int Id { get; set; }

        [MaxLength(50)]
        public string Username { get; set; } = string.Empty;

        // on ne stocke JAMAIS le mot de passe en clair, seulement son hachage
        public string PasswordHash { get; set; } = string.Empty;

        [MaxLength(20)]
        public string Role { get; set; } = string.Empty;

        // un compte "Student" est lié à un étudiant, un compte "Coordinator" ne l'est pas
        public Student? Student { get; set; } // Ref C#

        public int? StudentId { get; set; } // FK facultative
    }
}
