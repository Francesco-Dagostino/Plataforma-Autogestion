using PlataformaAutogestion.Domain.Enums;

namespace PlataformaAutogestion.Application.Services
{
    // Etiquetas legibles del período de un recibo (la mensual y el aguinaldo comparten la fecha de junio y diciembre).
    public static class PeriodoFormato
    {
        private static readonly string[] Meses =
            { "Enero", "Febrero", "Marzo", "Abril", "Mayo", "Junio", "Julio", "Agosto", "Septiembre", "Octubre", "Noviembre", "Diciembre" };

        public static string NombreMes(int mes) => Meses[mes - 1].ToLowerInvariant();

        // "1er semestre 2026" / "2do semestre 2026".
        public static string Semestre(int anio, int semestre) => $"{(semestre == 1 ? "1er" : "2do")} semestre {anio}";

        // Semestre al que pertenece una fecha (1 = enero a junio).
        public static int SemestreDe(DateTime fecha) => fecha.Month <= 6 ? 1 : 2;

        // Mensual: "Octubre 2026" (sale del período "yyyy-MM" y, si el recibo es viejo y no lo guardó, de la fecha de la liquidación).
        // SAC: "1er semestre 2026".
        public static string Para(TipoLiquidacion tipo, string? periodo, DateTime fechaLiquidacion)
        {
            if (tipo == TipoLiquidacion.Sac)
                return Semestre(fechaLiquidacion.Year, SemestreDe(fechaLiquidacion));

            if (!string.IsNullOrWhiteSpace(periodo) && periodo.Length == 7 && periodo[4] == '-'
                && int.TryParse(periodo[..4], out var anio) && int.TryParse(periodo[5..], out var mes) && mes is >= 1 and <= 12)
                return $"{Meses[mes - 1]} {anio}";

            return $"{Meses[fechaLiquidacion.Month - 1]} {fechaLiquidacion.Year}";
        }
    }
}
