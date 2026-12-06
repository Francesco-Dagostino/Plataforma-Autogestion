using PlataformaAutogestion.Domain.Entities;
using System.ComponentModel.DataAnnotations;
using static PlataformaAutogestion.Domain.Enums.QuestionState;

namespace PlataformaAutogestion.Application.Models
{
    public class WorkdayDTO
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

        public string? MotivoRechazo { get; set; }

        [Required]
        public StatusDay Estado { get; set; }

        [Required]
        public int IdUser { get; set; }

        [Required]
        [MaxLength(100)]
        public string UserName { get; set; } = string.Empty;

        [Required]
        public int IdCompany { get; set; }

        public DateTime? HoraEntrada { get; set; }

        public DateTime? HoraSalida { get; set; }

        public OrigenJornada Origen { get; set; }

        public string? MotivoCorreccion { get; set; }

        public static WorkdayDTO FromEntity(Workday w) => new WorkdayDTO
        {
            Id = w.Id,
            HoursWorked = w.HoursWorked,
            DateEntry = w.DateEntry,
            DateApproval = w.DateApproval,
            MotivoRechazo = w.MotivoRechazo,
            Estado = w.Estado,
            IdUser = w.IdUser,
            UserName = w.Usuario?.Name ?? string.Empty,
            IdCompany = w.IdCompany,
            HoraEntrada = w.HoraEntrada,
            HoraSalida = w.HoraSalida,
            Origen = w.Origen,
            MotivoCorreccion = w.MotivoCorreccion
        };
    }
}