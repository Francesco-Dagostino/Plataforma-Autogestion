using PlataformaAutogestion.Domain.Entities;
using PlataformaAutogestion.Domain.Enums;

namespace PlataformaAutogestion.Application.Models
{
    // Renglón del recibo tal como se muestra al empleado y al admin (sin ids internos de la base).
    public class ReciboLineaDTO
    {
        public int Orden { get; set; }
        public int Codigo { get; set; }
        public string Descripcion { get; set; } = string.Empty;
        public TipoConcepto Tipo { get; set; }
        public decimal? Cantidad { get; set; }
        public decimal? Base { get; set; }
        public decimal? Porcentaje { get; set; }
        public decimal Importe { get; set; }

        public static ReciboLineaDTO FromEntity(ReciboLinea l) => new()
        {
            Orden = l.Orden, Codigo = l.Codigo, Descripcion = l.Descripcion, Tipo = l.Tipo,
            Cantidad = l.Cantidad, Base = l.Base, Porcentaje = l.Porcentaje, Importe = l.Importe
        };
    }
}
