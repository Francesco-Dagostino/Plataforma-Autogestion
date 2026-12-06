using PlataformaAutogestion.Domain.Entities;
using PlataformaAutogestion.Domain.Enums;

namespace PlataformaAutogestion.Application.Models
{
    public class ConceptoDTO
    {
        public int Id { get; set; }
        public int Codigo { get; set; }
        public string Descripcion { get; set; } = string.Empty;
        public TipoConcepto Tipo { get; set; }
        public decimal? Porcentaje { get; set; }
        public decimal? MontoFijo { get; set; }
        public BaseCalculo BaseCalculo { get; set; }
        public decimal? BaseMinima { get; set; }
        public decimal? BaseMaxima { get; set; }
        public bool IsActive { get; set; }

        public static ConceptoDTO FromEntity(ConceptoLiquidacion c) => new()
        {
            Id = c.Id, Codigo = c.Codigo, Descripcion = c.Descripcion, Tipo = c.Tipo, Porcentaje = c.Porcentaje,
            MontoFijo = c.MontoFijo, BaseCalculo = c.BaseCalculo, BaseMinima = c.BaseMinima, BaseMaxima = c.BaseMaxima, IsActive = c.IsActive
        };
    }
}
