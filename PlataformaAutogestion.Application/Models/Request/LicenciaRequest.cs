using System.ComponentModel.DataAnnotations;
using PlataformaAutogestion.Domain.Enums;

namespace PlataformaAutogestion.Application.Models.Request
{
    public class LicenciaRequest
    {
        [Required]
        [EnumDataType(typeof(TipoLicencia), ErrorMessage = "Tipo de licencia inválido.")]
        public TipoLicencia Tipo { get; set; }

        [Required]
        public DateTime Desde { get; set; }

        [Required]
        public DateTime Hasta { get; set; }

        [MaxLength(250)]
        public string? Motivo { get; set; }
    }

    public class RejectLicenciaRequest
    {
        [Required(ErrorMessage = "El motivo de rechazo es obligatorio.")]
        [StringLength(250, MinimumLength = 3, ErrorMessage = "El motivo debe tener entre 3 y 250 caracteres.")]
        public string MotivoRechazo { get; set; } = string.Empty;
    }
}
