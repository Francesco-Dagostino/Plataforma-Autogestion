using PlataformaAutogestion.Application.Interfaces;
using PlataformaAutogestion.Domain.Entities;

namespace PlataformaAutogestion.Application.Services
{
    // Regla de pago: las horas trabajadas en fin de semana o feriado usan el valor hora de feriado del cargo.
    // Si el cargo no definió uno, se paga el doble del valor hora normal.
    // El valor se calcula una sola vez, al cargar la jornada, y queda congelado en Workday.ValorHoraAplicado.
    // Los "puentes turísticos" son días no laborables optativos, no feriados, así que se pagan normal.
    public static class HolidayPayRule
    {
        public const decimal DefaultMultiplier = 2m;
        private const string BridgeType = "puente";

        // Trae los feriados de los años involucrados (la API se cachea por año). Si la API falla lanza excepción: no se asume "sin feriados".
        public static async Task<HashSet<DateTime>> LoadHolidaysAsync(IHolidayService holidayService, IEnumerable<DateTime> dates)
        {
            var holidays = new HashSet<DateTime>();

            foreach (var year in dates.Select(d => d.Year).Distinct())
            {
                foreach (var holiday in await holidayService.GetHolidaysStrictAsync(year))
                {
                    if (!string.Equals(holiday.Type, BridgeType, StringComparison.OrdinalIgnoreCase))
                        holidays.Add(holiday.Date.Date);
                }
            }

            return holidays;
        }

        public static bool IsHolidayPayDay(DateTime date, HashSet<DateTime> holidays) =>
            date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday || holidays.Contains(date.Date);

        // Valor hora que el cargo paga en feriados y fines de semana.
        public static decimal HolidayRate(Cargo cargo) =>
            cargo.ValorHoraFeriado ?? cargo.ValorHora * DefaultMultiplier;

        // Valor hora que corresponde a una jornada de esa fecha para ese cargo, y si cayó en feriado o fin de semana.
        public static (decimal Rate, bool EsFeriado) HourlyRateFor(DateTime date, Cargo cargo, HashSet<DateTime> holidays)
        {
            var esFeriado = IsHolidayPayDay(date, holidays);
            return (esFeriado ? HolidayRate(cargo) : cargo.ValorHora, esFeriado);
        }
    }
}
