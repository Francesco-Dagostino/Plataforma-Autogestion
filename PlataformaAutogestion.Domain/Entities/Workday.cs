using System.ComponentModel.DataAnnotations;
using static PlataformaAutogestion.Domain.Enums.QuestionState;

namespace PlataformaAutogestion.Domain.Entities
{
    public class Workday
    {
        [Required]
        [MaxLength(50)]
        public string Id { get; set; } = string.Empty;

        [Required]
        [Range(typeof(decimal), "0", "24", ErrorMessage = "Las horas trabajadas deben estar entre 0 y 24.")]
        public decimal HoursWorked { get; set; } = 0;

        [Required]
        public DateTime DateEntry { get; set; }

        public DateTime? DateApproval { get; set; }

        [MaxLength(250)]
        public string? MotivoRechazo { get; set; }

        [Required]
        public StatusDay Estado { get; set; }

        // Valor hora del cargo del empleado, congelado al cargar la jornada: no cambia si después cambia el cargo.
        public decimal ValorHoraAplicado { get; set; }

        // true si la jornada cayó en fin de semana o feriado (por eso se aplicó el valor hora de feriado).
        public bool EsFeriado { get; set; }

        [Required]
        public int IdCompany { get; set; }

        public Company Company { get; set; } = null!;

        [Required]
        public int IdUser { get; set; }

        public User Usuario { get; set; } = null!;

        public Workday() { }
    }
}