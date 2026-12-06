using System.ComponentModel.DataAnnotations;

namespace PlataformaAutogestion.Domain.Entities
{
    public class DetailLiquidation
    {
        public int Id { get; set; }

        [Required]
        [Range(typeof(decimal), "0", "999999")]
        public decimal TotalHours { get; set; }

        [Required]
        [Range(typeof(decimal), "0", "999999999")]
        public decimal Amount { get; set; }

        // Recibo: totales del período. Amount = Neto (lo que se paga; lo usan el lote bancario y los recibos).
        [MaxLength(7)]
        public string? Periodo { get; set; } // "yyyy-MM"

        // Total de conceptos remunerativos.
        public decimal Bruto { get; set; }

        public decimal TotalNoRemunerativo { get; set; }

        public decimal TotalDescuentos { get; set; }

        public decimal Neto { get; set; }

        // Contribuciones patronales: se informan en el recibo pero no se descuentan.
        public decimal TotalContribuciones { get; set; }

        public DateTime? FechaPago { get; set; }

        // Cuándo el empleado dio su conformidad digital (Fase 4); null = todavía no.
        public DateTime? ConformidadEmpleado { get; set; }

        public List<ReciboLinea> Lineas { get; set; } = new();

        [Required]
        public int IdLiquidation { get; set; }

        public Liquidation Liquidation { get; set; } = null!;

        [Required]
        public int IdCompany { get; set; }

        public Company Company { get; set; } = null!;

        [Required]
        public int IdUser { get; set; }

        public User User { get; set; } = null!;

        public DetailLiquidation() { }
    }
}