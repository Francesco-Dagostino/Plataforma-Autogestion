using System.ComponentModel.DataAnnotations;

namespace PlataformaAutogestion.Application.Models.Request
{
    public class CargoRequest
    {
        [Required]
        [MaxLength(100)]
        public string Nombre { get; set; } = string.Empty;

        [MaxLength(100)]
        public string? Categoria { get; set; }

        [Required]
        [Range(0.01, 999999)]
        public decimal ValorHora { get; set; }

        // Vacío (null) = se paga el doble del valor hora en feriados y fines de semana.
        [Range(0.01, 999999)]
        public decimal? ValorHoraFeriado { get; set; }
    }
}
