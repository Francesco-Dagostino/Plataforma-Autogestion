using System.ComponentModel.DataAnnotations;
using PlataformaAutogestion.Domain.Enums;

namespace PlataformaAutogestion.Domain.Entities
{
    public class Liquidation
    {
        public int Id { get; set; }

        [Required]
        public DateTime LiquidationDate { get; set; }

        [Required]
        public DateTime ExecutionDate { get; set; }

        [Required]
        [Range(typeof(decimal), "0", "999999999")]
        public decimal Total { get; set; }

        [Required]
        public bool IsClosed { get; set; }

        // Mensual (default, para que las anteriores sigan siendo mensuales) o SAC. El SAC se guarda con LiquidationDate = 30/06 o
        // 31/12, igual fecha que la mensual de ese mes: por eso toda búsqueda por mes y año tiene que filtrar también por Tipo.
        public TipoLiquidacion Tipo { get; set; } = TipoLiquidacion.Mensual;

        // Último depósito de aportes y contribuciones (art. 12 Decreto-Ley 17.250/67): lo informa el admin al cerrar
        // y se imprime en cada recibo del período.
        public DateTime? FechaUltimoDeposito { get; set; }

        [MaxLength(7)]
        public string? PeriodoUltimoDeposito { get; set; } // "yyyy-MM"

        [MaxLength(100)]
        public string? BancoUltimoDeposito { get; set; }

        [Required]
        public int IdCompany { get; set; }

        public Company Company { get; set; } = null!;

        public List<DetailLiquidation> detailLiquidations { get; set; } = new();

        public Liquidation() { }
    }
}