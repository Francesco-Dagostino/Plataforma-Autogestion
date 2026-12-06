using PlataformaAutogestion.Application.Services;
using PlataformaAutogestion.Domain.Entities;
using Xunit;

namespace PlataformaAutogestion.Tests
{
    public class HolidayPayRuleTests
    {
        private static readonly HashSet<DateTime> Holidays = new() { new DateTime(2026, 10, 12) };

        [Fact]
        public void DiaHabilUsaValorHoraNormal()
        {
            var cargo = new Cargo { ValorHora = 1000m };
            var (rate, esFeriado) = HolidayPayRule.HourlyRateFor(new DateTime(2026, 10, 13), cargo, Holidays);
            Assert.Equal(1000m, rate);
            Assert.False(esFeriado);
        }

        [Fact]
        public void FinDeSemanaSinValorPropioPagaElDoble()
        {
            var cargo = new Cargo { ValorHora = 1000m };
            var (rate, esFeriado) = HolidayPayRule.HourlyRateFor(new DateTime(2026, 10, 17), cargo, Holidays); // sabado
            Assert.Equal(2000m, rate);
            Assert.True(esFeriado);
        }

        [Fact]
        public void FeriadoUsaValorDeFeriadoDelCargo()
        {
            var cargo = new Cargo { ValorHora = 1000m, ValorHoraFeriado = 1700m };
            var (rate, esFeriado) = HolidayPayRule.HourlyRateFor(new DateTime(2026, 10, 12), cargo, Holidays);
            Assert.Equal(1700m, rate);
            Assert.True(esFeriado);
        }
    }
}
