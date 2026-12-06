using PlataformaAutogestion.Domain.Entities;
using PlataformaAutogestion.Domain.Enums;

namespace PlataformaAutogestion.Application.Services
{
    public class ReciboCalculado
    {
        public decimal TotalHoras { get; set; }
        public decimal Bruto { get; set; }               // total remunerativo
        public decimal TotalNoRemunerativo { get; set; }
        public decimal TotalDescuentos { get; set; }
        public decimal TotalContribuciones { get; set; }
        public decimal Neto { get; set; }
        public List<ReciboLinea> Lineas { get; set; } = new();
    }

    // Motor de liquidación (Fase 3). Función pura: no accede a la base.
    //
    // Pasos:
    // 1. Horas por tipo con el ValorHoraAplicado congelado de cada jornada (100, 110, 120, 121).
    //    HORAS EXTRA (regla elegida, parametrizable): por jornada, las horas que superan Company.HorasOrdinariasDia son extra.
    //    Día hábil -> concepto 120: cada hora extra se paga a ValorHoraAplicado * (1 + Porcentaje/100) (50% por defecto).
    //    Fin de semana o feriado (Workday.EsFeriado) -> concepto 121: ValorHoraAplicado ya es el valor de feriado (por defecto
    //    el doble del normal, o sea el 100%), así que las horas extra se pagan a ValorHoraAplicado SIN recargo adicional
    //    (el Porcentaje del 121 no se usa; pagarlo encima daría el cuádruple). Si el concepto está inactivo o no existe, esas
    //    horas se pagan como ordinarias.
    //    NO se controla (a confirmar con el contador/convenio): tope semanal de 48 h, regla del sábado después de las 13 h,
    //    ni el máximo de 30 h extra por mes / 200 por año (Decreto 484/00).
    // 2. Antigüedad (130): años completos desde FechaIngreso hasta el fin del período * Porcentaje, sobre las horas (100-121).
    // 3. Otros conceptos remunerativos / no remunerativos (porcentaje de las horas o monto fijo). Bruto = suma de remunerativos.
    // 4. Descuentos sobre el bruto (o remunerativo + no remunerativo), con mínimo y tope de base configurables.
    // 5. Contribuciones patronales (misma mecánica): se informan, no se descuentan.
    // Neto = remunerativo + no remunerativo - descuentos.
    //
    // LICENCIAS PAGAS (Fase 5, fórmula simplificada): por cada licencia Aprobada de Vacaciones (140), Enfermedad (150) o
    // Estudio (160) se pagan los días corridos que caen DENTRO del mes liquidado (si cruza de mes, solo cuentan los de este mes):
    // importe = días x valor diario de cada licencia (Company.HorasOrdinariasDia x ValorHora del cargo, valor congelado al aprobar
    // la licencia). Cantidad = días, Base = valor diario. Son remunerativas, suman al bruto y a la base de aportes y se tratan como horas ordinarias: entran en la
    // base de la antigüedad (130) y de los demás conceptos porcentuales sobre las horas. "Otra" no se paga. Si el concepto está
    // inactivo o no existe, esa licencia no se paga. La ley usa el promedio de lo cobrado (jornalizados) y, para vacaciones, el
    // divisor 25 (art. 155): acá no se hace.
    public static class LiquidationEngine
    {
        private static readonly int[] CodigosSistema =
        {
            ConceptoLiquidacion.CodigoHorasNormales, ConceptoLiquidacion.CodigoHorasFeriado,
            ConceptoLiquidacion.CodigoHorasExtra, ConceptoLiquidacion.CodigoHorasExtraFeriado, ConceptoLiquidacion.CodigoAntiguedad,
            ConceptoLiquidacion.CodigoVacaciones, ConceptoLiquidacion.CodigoLicenciaEnfermedad, ConceptoLiquidacion.CodigoLicenciaEstudio,
            ConceptoLiquidacion.CodigoSac
        };

        public static ReciboCalculado Calcular(IEnumerable<Workday> jornadas, User user, Company company,
            IEnumerable<ConceptoLiquidacion> conceptos, DateTime finDePeriodo, IEnumerable<Licencia>? licencias = null)
        {
            var porCodigo = conceptos.GroupBy(c => c.Codigo).ToDictionary(g => g.Key, g => g.First());
            ConceptoLiquidacion? Activo(int codigo) =>
                porCodigo.TryGetValue(codigo, out var c) && c.IsActive ? c : null;
            string Descripcion(int codigo, string porDefecto) =>
                porCodigo.TryGetValue(codigo, out var c) ? c.Descripcion : porDefecto;

            var recibo = new ReciboCalculado();
            var orden = 0;

            void Agregar(int codigo, string desc, TipoConcepto tipo, decimal? cantidad, decimal? baseImporte, decimal? pct, decimal importe)
            {
                recibo.Lineas.Add(new ReciboLinea
                {
                    Orden = ++orden, Codigo = codigo, Descripcion = desc, Tipo = tipo,
                    Cantidad = cantidad, Base = baseImporte, Porcentaje = pct, Importe = Redondear(importe)
                });
            }

            // 1) Horas
            var recargoHabil = Activo(ConceptoLiquidacion.CodigoHorasExtra);
            var recargoFeriado = Activo(ConceptoLiquidacion.CodigoHorasExtraFeriado);
            var limite = company.HorasOrdinariasDia;
            var lista = jornadas.ToList();
            recibo.TotalHoras = lista.Sum(j => j.HoursWorked);

            // Horas extra de una jornada: solo si el concepto de recargo correspondiente está activo.
            decimal Extra(Workday j) =>
                (j.EsFeriado ? recargoFeriado : recargoHabil) != null ? Math.Max(0, j.HoursWorked - limite) : 0;

            var grupos = new (int Codigo, string Defecto, ConceptoLiquidacion? Recargo, bool Feriado, bool EsExtra)[]
            {
                (ConceptoLiquidacion.CodigoHorasNormales, "Horas normales", null, false, false),
                (ConceptoLiquidacion.CodigoHorasFeriado, "Horas feriado / fin de semana", null, true, false),
                (ConceptoLiquidacion.CodigoHorasExtra, "Horas extra 50%", recargoHabil, false, true),
                (ConceptoLiquidacion.CodigoHorasExtraFeriado, "Horas extra 100%", recargoFeriado, true, true),
            };

            decimal remuneracionHoras = 0;
            foreach (var g in grupos)
            {
                decimal horas = 0, importe = 0;
                // El recargo solo rige en día hábil; en feriado el valor hora ya incluye el 100%.
                var pct = g.Feriado ? 0m : g.Recargo?.Porcentaje ?? 0m;
                foreach (var j in lista.Where(j => j.EsFeriado == g.Feriado))
                {
                    var extra = Extra(j);
                    var h = g.EsExtra ? extra : j.HoursWorked - extra;
                    if (h <= 0) continue;
                    horas += h;
                    importe += h * j.ValorHoraAplicado * (g.EsExtra ? 1 + pct / 100m : 1m);
                }
                if (horas <= 0) continue;
                Agregar(g.Codigo, Descripcion(g.Codigo, g.Defecto), TipoConcepto.Remunerativo, horas, Redondear(importe / horas),
                    g.EsExtra && !g.Feriado ? pct : null, importe);
                remuneracionHoras += Redondear(importe);
            }

            // 1b) Licencias pagas: solo los días que caen dentro del mes liquidado.
            var inicioDePeriodo = new DateTime(finDePeriodo.Year, finDePeriodo.Month, 1);
            var licenciasAprobadas = (licencias ?? Enumerable.Empty<Licencia>()).Where(l => l.Estado == EstadoLicencia.Aprobada).ToList();
            var pagas = new (int Codigo, TipoLicencia Tipo, string Defecto)[]
            {
                (ConceptoLiquidacion.CodigoVacaciones, TipoLicencia.Vacaciones, "Vacaciones"),
                (ConceptoLiquidacion.CodigoLicenciaEnfermedad, TipoLicencia.Enfermedad, "Licencia por enfermedad"),
                (ConceptoLiquidacion.CodigoLicenciaEstudio, TipoLicencia.Estudio, "Licencia por estudio"),
            };
            foreach (var p in pagas)
            {
                if (Activo(p.Codigo) == null) continue;
                decimal dias = 0, importe = 0;
                // Cada licencia trae congelado el valor de su día (se fija al aprobarla).
                foreach (var l in licenciasAprobadas.Where(l => l.Tipo == p.Tipo))
                {
                    var d = VacacionesRules.DiasEnComun(l.Desde, l.Hasta, inicioDePeriodo, finDePeriodo);
                    dias += d;
                    importe += d * l.ValorDiarioAplicado;
                }
                if (dias <= 0) continue;
                Agregar(p.Codigo, Descripcion(p.Codigo, p.Defecto), TipoConcepto.Remunerativo, dias, Redondear(importe / dias), null, importe);
                remuneracionHoras += Redondear(importe);
            }

            // 2) Antigüedad
            // Siempre es un porcentaje por año sobre las horas (la validación del ABM exige BaseCalculo = RemuneracionHoras).
            var antiguedad = Activo(ConceptoLiquidacion.CodigoAntiguedad);
            if (antiguedad is { BaseCalculo: BaseCalculo.RemuneracionHoras, Porcentaje: > 0 } && user.FechaIngreso.HasValue)
            {
                var anios = AniosCompletos(user.FechaIngreso.Value, finDePeriodo);
                if (anios > 0)
                    Agregar(antiguedad.Codigo, antiguedad.Descripcion, TipoConcepto.Remunerativo, anios, remuneracionHoras,
                        antiguedad.Porcentaje, remuneracionHoras * anios * antiguedad.Porcentaje.Value / 100m);
            }

            // 3) Otros haberes (remunerativos y no remunerativos)
            foreach (var c in porCodigo.Values
                         .Where(c => c.IsActive && !CodigosSistema.Contains(c.Codigo) && (c.Tipo == TipoConcepto.Remunerativo || c.Tipo == TipoConcepto.NoRemunerativo))
                         .OrderBy(c => c.Codigo))
            {
                var (importe, baseUsada) = ImporteDe(c, remuneracionHoras);
                if (importe is null) continue;
                Agregar(c.Codigo, c.Descripcion, c.Tipo, null, baseUsada, c.Porcentaje, importe.Value);
            }

            recibo.Bruto = recibo.Lineas.Where(l => l.Tipo == TipoConcepto.Remunerativo).Sum(l => l.Importe);
            recibo.TotalNoRemunerativo = recibo.Lineas.Where(l => l.Tipo == TipoConcepto.NoRemunerativo).Sum(l => l.Importe);

            // 4) Descuentos y 5) contribuciones patronales
            AplicarAportes(recibo, porCodigo, Agregar);
            return recibo;
        }

        // Descuentos y contribuciones patronales sobre el bruto ya calculado, con los mínimos y topes de base de cada concepto.
        // Los comparten la liquidación mensual y la del SAC. Deja listos los totales y el neto.
        // factorBase escala el mínimo y el tope de base (1 en la mensual). omitirFijos deja afuera los conceptos de monto fijo.
        private static void AplicarAportes(ReciboCalculado recibo, Dictionary<int, ConceptoLiquidacion> porCodigo,
            Action<int, string, TipoConcepto, decimal?, decimal?, decimal?, decimal> agregar, decimal factorBase = 1m, bool omitirFijos = false)
        {
            foreach (var tipo in new[] { TipoConcepto.Descuento, TipoConcepto.ContribucionPatronal })
            {
                foreach (var c in porCodigo.Values.Where(c => c.IsActive && c.Tipo == tipo).OrderBy(c => c.Codigo))
                {
                    if (omitirFijos && c.BaseCalculo == BaseCalculo.Fijo) continue;

                    var baseImponible = c.BaseCalculo == BaseCalculo.TotalHaberes ? recibo.Bruto + recibo.TotalNoRemunerativo : recibo.Bruto;
                    if (c.BaseMinima.HasValue && baseImponible < c.BaseMinima.Value * factorBase) baseImponible = c.BaseMinima.Value * factorBase;
                    if (c.BaseMaxima.HasValue && baseImponible > c.BaseMaxima.Value * factorBase) baseImponible = c.BaseMaxima.Value * factorBase;

                    var (importe, baseUsada) = ImporteDe(c, baseImponible);
                    if (importe is null) continue;
                    agregar(c.Codigo, c.Descripcion, c.Tipo, null, baseUsada, c.Porcentaje, importe.Value);
                }
            }

            recibo.TotalDescuentos = recibo.Lineas.Where(l => l.Tipo == TipoConcepto.Descuento).Sum(l => l.Importe);
            recibo.TotalContribuciones = recibo.Lineas.Where(l => l.Tipo == TipoConcepto.ContribucionPatronal).Sum(l => l.Importe);
            recibo.Neto = recibo.Bruto + recibo.TotalNoRemunerativo - recibo.TotalDescuentos;
        }

        // SAC (Ley 23.041, Decreto 1078/84): 50% de la mayor remuneración mensual (bruto remunerativo) del semestre.
        // SIMPLIFICACIÓN del proporcional: si el empleado ingresó durante el semestre, se multiplica por los días corridos desde el
        // ingreso hasta el fin del semestre sobre los días corridos del semestre (la ley cuenta los días trabajados). Sin fecha de
        // ingreso se toma el semestre completo. Cantidad = días computados, Base = mejor remuneración, Porcentaje = 50 si es
        // completo o el 50% proporcionado (50 x días / días del semestre). El SAC es remunerativo y lleva los mismos descuentos y
        // contribuciones activos de la empresa sobre su propio importe; no lleva antigüedad, horas ni licencias.
        // Tope y mínimo del SAC: los mensuales x 50%, proporcionales a los días computados. Los conceptos de MONTO FIJO se omiten
        // (son importes mensuales: aplicarlos al aguinaldo restaría un mes entero sobre medio sueldo).
        // finComputado: para los dados de baja (sin fecha de egreso), el último día liquidado del empleado en el semestre; los días
        // se cuentan hasta ahí en lugar de hasta el fin del semestre (aproximación del SAC proporcional de la liquidación final).
        public static ReciboCalculado CalcularSac(User user, DateTime inicioSemestre, DateTime finSemestre, decimal mejorBruto,
            IEnumerable<ConceptoLiquidacion> conceptos, DateTime? finComputado = null)
        {
            var porCodigo = conceptos.GroupBy(c => c.Codigo).ToDictionary(g => g.Key, g => g.First());
            if (!porCodigo.TryGetValue(ConceptoLiquidacion.CodigoSac, out var concepto) || !concepto.IsActive)
                throw new InvalidOperationException("El concepto SAC (180) está desactivado: activalo en Conceptos antes de liquidar el aguinaldo.");

            var diasSemestre = (finSemestre.Date - inicioSemestre.Date).Days + 1;
            var desde = user.FechaIngreso.HasValue && user.FechaIngreso.Value.Date > inicioSemestre.Date ? user.FechaIngreso.Value.Date : inicioSemestre.Date;
            var hasta = finComputado.HasValue && finComputado.Value.Date < finSemestre.Date ? finComputado.Value.Date : finSemestre.Date;
            var dias = Math.Max(0, (hasta - desde).Days + 1);
            var porcentaje = dias >= diasSemestre ? 50m : Math.Round(50m * dias / diasSemestre, 4);

            var recibo = new ReciboCalculado();
            var orden = 0;
            void Agregar(int codigo, string desc, TipoConcepto tipo, decimal? cantidad, decimal? baseImporte, decimal? pct, decimal importe) =>
                recibo.Lineas.Add(new ReciboLinea
                {
                    Orden = ++orden, Codigo = codigo, Descripcion = desc, Tipo = tipo,
                    Cantidad = cantidad, Base = baseImporte, Porcentaje = pct, Importe = Redondear(importe)
                });

            Agregar(concepto.Codigo, concepto.Descripcion, TipoConcepto.Remunerativo, dias, mejorBruto, porcentaje,
                mejorBruto * 50m / 100m * dias / diasSemestre);
            recibo.Bruto = recibo.Lineas.Sum(l => l.Importe);
            AplicarAportes(recibo, porCodigo, Agregar, factorBase: 0.5m * dias / diasSemestre, omitirFijos: true);
            return recibo;
        }

        // Importe de un concepto genérico según su BaseCalculo: Fijo -> MontoFijo; cualquier otra base -> Porcentaje sobre la
        // base ya resuelta por quien llama. Lo que no corresponde a la base (porcentaje en un Fijo, monto en uno porcentual)
        // se ignora. Null si el concepto no está configurado.
        private static (decimal? Importe, decimal? Base) ImporteDe(ConceptoLiquidacion c, decimal baseCalculo)
        {
            if (c.BaseCalculo == BaseCalculo.Fijo)
                return c.MontoFijo.HasValue ? (c.MontoFijo.Value, null) : (null, null);
            return c.Porcentaje.HasValue ? (baseCalculo * c.Porcentaje.Value / 100m, baseCalculo) : (null, null);
        }

        // Años cumplidos entre el ingreso y el fin del período.
        public static int AniosCompletos(DateTime ingreso, DateTime hasta)
        {
            var anios = hasta.Year - ingreso.Year;
            if (hasta.Month < ingreso.Month || (hasta.Month == ingreso.Month && hasta.Day < ingreso.Day)) anios--;
            return Math.Max(0, anios);
        }

        private static decimal Redondear(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
    }
}
