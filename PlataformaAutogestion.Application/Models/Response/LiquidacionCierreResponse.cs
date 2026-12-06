using PlataformaAutogestion.Domain.Enums;

namespace PlataformaAutogestion.Application.Models.Response
{
    public class LiquidacionCierreResponse
    {
        public int LiquidationId { get; set; }
        public TipoLiquidacion Tipo { get; set; }
        // Etiqueta legible del período ("Octubre 2026" o "1er semestre 2026").
        public string? PeriodoLegible { get; set; }
        // Avisos de la vista previa (por ejemplo, empleados sin fecha de ingreso en el SAC).
        public List<string> Advertencias { get; set; } = new();
        // false = vista previa de una simulación (no se guardó nada).
        public bool IsClosed { get; set; }
        public DateTime? FechaUltimoDeposito { get; set; }
        public string? PeriodoUltimoDeposito { get; set; }
        public string? BancoUltimoDeposito { get; set; }
        public DateTime LiquidationDate { get; set; }
        public decimal Total { get; set; }
        public List<DetalleLiquidacionResponse> Detalles { get; set; } = new();
    }
}