using System.ComponentModel.DataAnnotations;

namespace GroupSwitch.Data.Models
{
    // en DB l'enum sera stocké sous la forme d'un entier
    public enum RequestStatus
    {
        Pending,   // en attente
        Accepted,  // acceptée
        Refused    // refusée
    }

    // Demande de changement : elle concerne UNE affectation précise (donc un seul bloc)
    public class ChangeRequest
    {
        public int Id { get; set; }

        public Student? Student { get; set; } // Ref C#

        public int StudentId { get; set; } // FK

        // groupe actuel de l'étudiant dans le bloc concerné
        public Group? CurrentGroup { get; set; } // Ref C#

        public int CurrentGroupId { get; set; } // FK

        // groupe souhaité (doit être dans le même bloc que le groupe actuel)
        public Group? RequestedGroup { get; set; } // Ref C#

        public int RequestedGroupId { get; set; } // FK

        [MaxLength(1000)]
        public string Reason { get; set; } = string.Empty; // motif libre obligatoire

        public RequestStatus Status { get; set; } = RequestStatus.Pending;

        public DateTime CreatedAt { get; set; }

        // dernière analyse du motif par l'IA (déjà validée), null si elle n'a pas été faite
        public string? AnalysisJson { get; set; }
    }
}
