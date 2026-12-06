using PlataformaAutogestion.Application.Services;
using PlataformaAutogestion.Domain.Entities;

namespace PlataformaAutogestion.Application.Models
{
    public class CargoDTO
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string? Categoria { get; set; }
        public decimal ValorHora { get; set; }

        // Valor guardado (null si se usa el doble) y valor que realmente se paga en feriados.
        public decimal? ValorHoraFeriado { get; set; }
        public decimal ValorHoraFeriadoEfectivo { get; set; }
        public bool IsActive { get; set; }

        public static CargoDTO FromEntity(Cargo c) => new CargoDTO
        {
            Id = c.Id,
            Nombre = c.Nombre,
            Categoria = c.Categoria,
            ValorHora = c.ValorHora,
            ValorHoraFeriado = c.ValorHoraFeriado,
            ValorHoraFeriadoEfectivo = HolidayPayRule.HolidayRate(c),
            IsActive = c.IsActive
        };
    }
}
