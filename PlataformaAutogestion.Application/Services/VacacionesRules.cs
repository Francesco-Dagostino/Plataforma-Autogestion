using PlataformaAutogestion.Application.Models;

namespace PlataformaAutogestion.Application.Services
{
    // Reglas de vacaciones (art. 150 y 153 LCT). Lógica pura: no accede a la base.
    //
    // Días corridos que corresponden en el año, según la antigüedad al 31/12 contada desde la fecha de ingreso:
    //   menos de 5 años: 14 | de 5 a menos de 10: 21 | de 10 a menos de 20: 28 | 20 o más: 35.
    // Si ingresó en el año y al 31/12 no llega a 6 meses de antigüedad, corresponde 1 día cada 20 días trabajados (art. 153).
    // SIMPLIFICACIÓN: se cuenta 1 día cada 20 jornadas aprobadas del año (la ley habla de días hábiles trabajados).
    public static class VacacionesRules
    {
        public static int DiasPorAntiguedad(int anios) => anios < 5 ? 14 : anios < 10 ? 21 : anios < 20 ? 28 : 35;

        public static int AniosAl31Dic(DateTime ingreso, int anio) => LiquidationEngine.AniosCompletos(ingreso.Date, new DateTime(anio, 12, 31));

        // true si al 31/12 del año no tiene 6 meses de antigüedad.
        public static bool EsProporcional(DateTime ingreso, int anio) => ingreso.Date.AddMonths(6) > new DateTime(anio, 12, 31);

        public static int Corresponden(DateTime? ingreso, int anio, int jornadasAprobadasEnElAnio)
        {
            if (!ingreso.HasValue || ingreso.Value.Date.Year > anio) return 0;
            if (EsProporcional(ingreso.Value, anio)) return Math.Max(0, jornadasAprobadasEnElAnio) / 20;
            return DiasPorAntiguedad(AniosAl31Dic(ingreso.Value, anio));
        }

        public static SaldoVacacionesDTO Calcular(DateTime? ingreso, int anio, int jornadasAprobadasEnElAnio, int tomados, int pendientes)
        {
            var saldo = new SaldoVacacionesDTO { Anio = anio, Tomados = tomados, Pendientes = pendientes };

            if (!ingreso.HasValue)
            {
                saldo.Mensaje = "El empleado no tiene fecha de ingreso cargada: no se puede calcular el saldo de vacaciones.";
            }
            else if (ingreso.Value.Date.Year > anio)
            {
                saldo.Mensaje = $"El empleado ingresó el {ingreso.Value:dd/MM/yyyy}: todavía no le corresponden vacaciones en {anio}.";
            }
            else
            {
                saldo.AniosAntiguedad = AniosAl31Dic(ingreso.Value, anio);
                saldo.Proporcional = EsProporcional(ingreso.Value, anio);
                saldo.Corresponden = Corresponden(ingreso, anio, jornadasAprobadasEnElAnio);
                if (saldo.Proporcional)
                    saldo.Mensaje = $"Ingresó el {ingreso.Value:dd/MM/yyyy} y al 31/12 no llega a 6 meses de antigüedad: corresponde 1 día cada 20 jornadas aprobadas del año ({jornadasAprobadasEnElAnio} hasta hoy).";
            }

            saldo.Disponibles = Math.Max(0, saldo.Corresponden - tomados - pendientes);
            return saldo;
        }

        // Días corridos en común entre dos rangos de fechas inclusivos (0 si no se tocan).
        public static int DiasEnComun(DateTime desde1, DateTime hasta1, DateTime desde2, DateTime hasta2)
        {
            var desde = desde1.Date > desde2.Date ? desde1.Date : desde2.Date;
            var hasta = hasta1.Date < hasta2.Date ? hasta1.Date : hasta2.Date;
            return hasta >= desde ? (hasta - desde).Days + 1 : 0;
        }
    }
}
