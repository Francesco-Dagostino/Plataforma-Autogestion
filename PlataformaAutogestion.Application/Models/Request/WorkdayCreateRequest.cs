using System.ComponentModel.DataAnnotations;

namespace PlataformaAutogestion.Application.Models.Request
{
    public class WorkdayCreateRequest
    {
        [Required]
        [Range(typeof(decimal), "0", "24", ErrorMessage = "Las horas trabajadas deben estar entre 0 y 24.")]
        public decimal HoursWorked { get; set; } = 0;

        [Required]
        public DateTime DateEntry { get; set; } = DateTime.Today;

        // La carga manual es una solicitud de corrección: tiene que explicar por qué no se fichó.
        [Required(ErrorMessage = "El motivo de la corrección es obligatorio.")]
        [StringLength(250, MinimumLength = 3, ErrorMessage = "El motivo debe tener entre 3 y 250 caracteres.")]
        public string MotivoCorreccion { get; set; } = string.Empty;
    }
}