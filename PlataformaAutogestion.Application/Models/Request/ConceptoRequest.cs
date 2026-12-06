using System.ComponentModel.DataAnnotations;
using PlataformaAutogestion.Domain.Enums;

namespace PlataformaAutogestion.Application.Models.Request
{
    public class ConceptoRequest
    {
        // Solo se usa al crear; no se puede cambiar después.
        [Range(1, 9999)]
        public int Codigo { get; set; }

        [Required]
        [MaxLength(150)]
        public string Descripcion { get; set; } = string.Empty;

        [EnumDataType(typeof(TipoConcepto), ErrorMessage = "Tipo de concepto inválido.")]
        public TipoConcepto Tipo { get; set; }

        [Range(0, 100)]
        public decimal? Porcentaje { get; set; }

        [Range(0, 999999999)]
        public decimal? MontoFijo { get; set; }

        [EnumDataType(typeof(BaseCalculo), ErrorMessage = "Base de cálculo inválida.")]
        public BaseCalculo BaseCalculo { get; set; }

        [Range(0, 999999999)]
        public decimal? BaseMinima { get; set; }

        [Range(0, 999999999)]
        public decimal? BaseMaxima { get; set; }
    }
}
