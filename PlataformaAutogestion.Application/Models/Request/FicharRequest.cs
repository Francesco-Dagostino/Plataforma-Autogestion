using System.ComponentModel.DataAnnotations;

namespace PlataformaAutogestion.Application.Models.Request
{
    public class FicharRequest
    {
        [Required]
        public int IdCompany { get; set; }

        [Required(ErrorMessage = "El código del QR es obligatorio.")]
        [StringLength(10, MinimumLength = 6, ErrorMessage = "El código del QR no es válido.")]
        public string Codigo { get; set; } = string.Empty;
    }

    // Completar una jornada incompleta: hora de salida ("HH:mm", hora de Argentina) y el motivo.
    public class CompletarJornadaRequest
    {
        [Required(ErrorMessage = "La hora de salida es obligatoria.")]
        public string HoraSalida { get; set; } = string.Empty;

        [Required(ErrorMessage = "El motivo es obligatorio.")]
        [StringLength(250, MinimumLength = 3, ErrorMessage = "El motivo debe tener entre 3 y 250 caracteres.")]
        public string MotivoCorreccion { get; set; } = string.Empty;
    }
}
