using System.ComponentModel.DataAnnotations;
using PlataformaAutogestion.Domain.Enums;

namespace PlataformaAutogestion.Domain.Entities
{
    // Concepto configurable de la liquidación (por empresa): haberes, descuentos y contribuciones patronales.
    // Los códigos 100, 110, 120, 121, 130, 140, 150 y 160 los interpreta el motor (horas, antigüedad y licencias); el resto es genérico.
    public class ConceptoLiquidacion
    {
        public const int CodigoHorasNormales = 100;
        public const int CodigoHorasFeriado = 110;
        public const int CodigoHorasExtra = 120;
        public const int CodigoHorasExtraFeriado = 121;
        public const int CodigoAntiguedad = 130;
        // Licencias pagas (Fase 5): días del período x horas ordinarias por día x valor hora del cargo.
        public const int CodigoVacaciones = 140;
        public const int CodigoLicenciaEnfermedad = 150;
        public const int CodigoLicenciaEstudio = 160;
        // Aguinaldo (Fase 6): 50% de la mejor remuneración mensual del semestre. Solo lo usa la liquidación de SAC.
        public const int CodigoSac = 180;

        public int Id { get; set; }

        [Required]
        public int IdCompany { get; set; }

        public Company Company { get; set; } = null!;

        // Único dentro de la empresa.
        [Range(1, 9999)]
        public int Codigo { get; set; }

        [Required]
        [MaxLength(150)]
        public string Descripcion { get; set; } = string.Empty;

        public TipoConcepto Tipo { get; set; }

        // Porcentaje (0-100). En 120/121 es el recargo sobre el valor hora; en 130 es el % por año de antigüedad.
        [Range(typeof(decimal), "0", "100")]
        public decimal? Porcentaje { get; set; }

        // Alternativa al porcentaje: importe fijo por empleado.
        [Range(typeof(decimal), "0", "999999999")]
        public decimal? MontoFijo { get; set; }

        public BaseCalculo BaseCalculo { get; set; }

        // Mínimo y tope de la base imponible (solo descuentos y contribuciones). Null = sin límite.
        public decimal? BaseMinima { get; set; }
        public decimal? BaseMaxima { get; set; }

        public bool IsActive { get; set; } = true;

        public ConceptoLiquidacion() { }
    }
}
