using System.ComponentModel.DataAnnotations;

namespace PlataformaAutogestion.Application.Models.Requests
{
    public class CompanyProfileRequest
    {
        [Required]
        [MaxLength(150)]
        public string Name { get; set; } = string.Empty;

        [Required]
        [Range(10000000000L, 99999999999L, ErrorMessage = "El CUIT debe tener 11 dígitos")]
        public long Cuit { get; set; }

        [MaxLength(200)]
        public string? Domicilio { get; set; }

        [MaxLength(150)]
        public string? ActividadPrincipal { get; set; }

        [MaxLength(150)]
        public string? ConvenioColectivo { get; set; }

        [MaxLength(100)]
        public string? TipoEmpleador { get; set; }

        [MaxLength(200)]
        public string? LugarDePago { get; set; }

        // Horas ordinarias por día; lo que excede cada jornada se liquida como hora extra.
        [Range(1, 24)]
        public decimal? HorasOrdinariasDia { get; set; }
    }
}
