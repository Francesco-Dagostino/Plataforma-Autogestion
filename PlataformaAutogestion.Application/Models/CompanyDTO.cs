using PlataformaAutogestion.Domain.Entities;
using System.ComponentModel.DataAnnotations;

namespace PlataformaAutogestion.Application.Models
{
    public class CompanyDTO
    {
        public int Id { get; set; }

        [Required]
        [MaxLength(150)]
        public string Name { get; set; } = string.Empty;

        [Required]
        [Range(10000000000L, 99999999999L, ErrorMessage = "El CUIT debe tener 11 dígitos")]
        public long Cuit { get; set; }

        [Required]
        public DateTime DateHigh { get; set; }

        public bool IsActive { get; set; }

        public bool HistoryAccessEnabled { get; set; }

        public decimal DailyHoursLimit { get; set; }

        public decimal HorasOrdinariasDia { get; set; }

        // Datos legales del empleador (recibo de sueldo).
        public string? Domicilio { get; set; }
        public string? ActividadPrincipal { get; set; }
        public string? ConvenioColectivo { get; set; }
        public string? TipoEmpleador { get; set; }
        public string? LugarDePago { get; set; }

        public static CompanyDTO FromEntity(Company company)
        {
            return new CompanyDTO
            {
                Id = company.Id,
                Name = company.Name,
                Cuit = company.Cuit,
                DateHigh = company.DateHigh,
                IsActive = company.IsActive,
                HistoryAccessEnabled = company.HistoryAccessEnabled,
                DailyHoursLimit = company.DailyHoursLimit,
                HorasOrdinariasDia = company.HorasOrdinariasDia,
                Domicilio = company.Domicilio,
                ActividadPrincipal = company.ActividadPrincipal,
                ConvenioColectivo = company.ConvenioColectivo,
                TipoEmpleador = company.TipoEmpleador,
                LugarDePago = company.LugarDePago
            };
        }
    }
}
