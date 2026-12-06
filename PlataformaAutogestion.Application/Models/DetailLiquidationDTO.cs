using PlataformaAutogestion.Application.Services;
using PlataformaAutogestion.Domain.Entities;
using PlataformaAutogestion.Domain.Enums;
using System.ComponentModel.DataAnnotations;

namespace PlataformaAutogestion.Application.Models
{
    public class DetailLiquidationDTO
    {
        public int Id { get; set; }

        [Required]
        [Range(typeof(decimal), "0", "999999")]
        public decimal TotalHours { get; set; }

        [Required]
        [Range(typeof(decimal), "0", "999999999")]
        public decimal Amount { get; set; }

        [Required]
        public int IdLiquidation { get; set; }

        public DateTime LiquidationDate { get; set; }
        public TipoLiquidacion Tipo { get; set; }
        // "Octubre 2026" o "1er semestre 2026".
        public string PeriodoLegible { get; set; } = string.Empty;

        [Required]
        public int IdUser { get; set; }

        [Required]
        public int IdCompany { get; set; }

        // Recibo oficial: totales del período, fecha de pago, conformidad y renglones.
        public string? Periodo { get; set; }
        public decimal Bruto { get; set; }
        public decimal TotalNoRemunerativo { get; set; }
        public decimal TotalDescuentos { get; set; }
        public decimal Neto { get; set; }
        public decimal TotalContribuciones { get; set; }
        public DateTime? FechaPago { get; set; }
        public DateTime? ConformidadEmpleado { get; set; }
        public List<ReciboLineaDTO> Lineas { get; set; } = new();

        public static DetailLiquidationDTO FromEntity(DetailLiquidation entity)
        {
            return new DetailLiquidationDTO
            {
                Id = entity.Id,
                TotalHours = entity.TotalHours,
                Amount = entity.Amount,
                IdLiquidation = entity.IdLiquidation,
                LiquidationDate = entity.Liquidation.LiquidationDate,
                Tipo = entity.Liquidation.Tipo,
                PeriodoLegible = PeriodoFormato.Para(entity.Liquidation.Tipo, entity.Periodo, entity.Liquidation.LiquidationDate),
                IdUser = entity.IdUser,
                IdCompany = entity.IdCompany,
                Periodo = entity.Periodo,
                Bruto = entity.Bruto,
                TotalNoRemunerativo = entity.TotalNoRemunerativo,
                TotalDescuentos = entity.TotalDescuentos,
                Neto = entity.Neto,
                TotalContribuciones = entity.TotalContribuciones,
                FechaPago = entity.FechaPago,
                ConformidadEmpleado = entity.ConformidadEmpleado,
                Lineas = entity.Lineas.OrderBy(l => l.Orden).Select(ReciboLineaDTO.FromEntity).ToList()
            };
        }
    }
}
