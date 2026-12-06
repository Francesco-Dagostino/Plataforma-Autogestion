using System.ComponentModel.DataAnnotations;
using PlataformaAutogestion.Domain.Enums;

namespace PlataformaAutogestion.Domain.Entities
{
    // Renglón del recibo: copia congelada del concepto al momento de liquidar (no referencia al concepto,
    // para que el recibo no cambie si después se edita la configuración).
    public class ReciboLinea
    {
        public int Id { get; set; }

        public int IdDetailLiquidation { get; set; }

        public int Orden { get; set; }

        public int Codigo { get; set; }

        [Required]
        [MaxLength(150)]
        public string Descripcion { get; set; } = string.Empty;

        public TipoConcepto Tipo { get; set; }

        // Horas, años de antigüedad, etc. (null si no aplica).
        public decimal? Cantidad { get; set; }

        // Importe sobre el que se calculó (valor hora promedio en conceptos por hora).
        public decimal? Base { get; set; }

        public decimal? Porcentaje { get; set; }

        public decimal Importe { get; set; }

        public ReciboLinea() { }
    }
}
