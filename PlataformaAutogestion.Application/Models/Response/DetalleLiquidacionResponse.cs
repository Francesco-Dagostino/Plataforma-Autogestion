using System;
using System.Collections.Generic;
using System.Text;

using PlataformaAutogestion.Application.Models;

namespace PlataformaAutogestion.Application.Models.Response
{
    public class DetalleLiquidacionResponse
    {
        public int IdUser { get; set; }
        public string NombreEmpleado { get; set; }
        public decimal TotalHoras { get; set; }
        // Monto = neto a pagar.
        public decimal Monto { get; set; }
        public decimal Bruto { get; set; }
        public decimal TotalNoRemunerativo { get; set; }
        public decimal TotalDescuentos { get; set; }
        public decimal TotalContribuciones { get; set; }
        // Id del recibo (DetailLiquidation) para descargar el PDF.
        public int IdDetalle { get; set; }
        // Conformidad digital del empleado (null = todavía no la dio).
        public DateTime? ConformidadEmpleado { get; set; }
        public List<ReciboLineaDTO> Lineas { get; set; } = new();
    }
}
