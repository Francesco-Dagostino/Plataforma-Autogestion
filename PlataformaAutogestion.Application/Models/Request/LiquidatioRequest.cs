using System.ComponentModel.DataAnnotations;

namespace PlataformaAutogestion.Application.Models.Request
{
    public class LiquidationRequest
    {
        [Required]
        [Range(1, 12)]
        public int Month { get; set; } = DateTime.Today.Month;

        [Required]
        [Range(2000, 2100)]
        public int Year { get; set; } = DateTime.Today.Year;

        // Fecha de pago de los haberes (obligatoria al cerrar; se guarda en cada recibo).
        public DateTime? FechaPago { get; set; }

        // Último depósito de aportes (se imprime en el recibo). Opcionales al simular, obligatorios al cerrar.
        public DateTime? FechaUltimoDeposito { get; set; }

        [RegularExpression(@"^\d{4}-(0[1-9]|1[0-2])$", ErrorMessage = "El período del último depósito debe tener el formato aaaa-mm.")]
        public string? PeriodoUltimoDeposito { get; set; }

        [MaxLength(100)]
        public string? BancoUltimoDeposito { get; set; }
    }

    // Aguinaldo (SAC) de un semestre: 1 = enero a junio, 2 = julio a diciembre. Los datos del recibo son los mismos que en la mensual.
    public class SacRequest
    {
        [Required]
        [Range(2000, 2100)]
        public int Anio { get; set; } = DateTime.Today.Year;

        [Required]
        [Range(1, 2, ErrorMessage = "El semestre tiene que ser 1 o 2.")]
        public int Semestre { get; set; } = 1;

        // Obligatoria al cerrar; se guarda en cada recibo.
        public DateTime? FechaPago { get; set; }

        public DateTime? FechaUltimoDeposito { get; set; }

        [RegularExpression(@"^\d{4}-(0[1-9]|1[0-2])$", ErrorMessage = "El período del último depósito debe tener el formato aaaa-mm.")]
        public string? PeriodoUltimoDeposito { get; set; }

        [MaxLength(100)]
        public string? BancoUltimoDeposito { get; set; }
    }
}
