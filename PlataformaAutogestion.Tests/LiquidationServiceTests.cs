using PlataformaAutogestion.Application.Models.Request;
using PlataformaAutogestion.Application.Models.Requests;
using PlataformaAutogestion.Application.Services;
using PlataformaAutogestion.Domain.Entities;
using PlataformaAutogestion.Domain.Enums;
using PlataformaAutogestion.Domain.Exceptions;
using PlataformaAutogestion.Domain.Interfaces;
using Xunit;
using static PlataformaAutogestion.Domain.Enums.QuestionState;

namespace PlataformaAutogestion.Tests
{
    public class FakeLiquidationRepo : FakeRepo<Liquidation>, ILiquidationRepository
    {
        public Task<List<Liquidation>> GetAllByCompanyAsync(int companyId) => Task.FromResult(Items.Where(l => l.IdCompany == companyId).ToList());
        // Períodos (mes, año) de mensuales que ya están cerradas (además de las que haya en Items).
        public HashSet<(int Month, int Year)> Cerrados { get; } = new();

        private static bool EsDelPeriodo(Liquidation l, int companyId, int month, int year, TipoLiquidacion tipo) =>
            l.IdCompany == companyId && l.Tipo == tipo && l.LiquidationDate.Month == month && l.LiquidationDate.Year == year;

        public Task<bool> ExistsLiquidationForPeriodAsync(int companyId, int month, int year, TipoLiquidacion tipo = TipoLiquidacion.Mensual) =>
            Task.FromResult((tipo == TipoLiquidacion.Mensual && Cerrados.Contains((month, year))) || Items.Any(l => EsDelPeriodo(l, companyId, month, year, tipo)));

        public Task<Liquidation?> GetByPeriodAsync(int companyId, int month, int year, TipoLiquidacion tipo = TipoLiquidacion.Mensual) =>
            Task.FromResult(Items.FirstOrDefault(l => l.IsClosed && EsDelPeriodo(l, companyId, month, year, tipo)));

        public Task<List<Liquidation>> GetMensualesCerradasEnRangoAsync(int companyId, DateTime desdeUtc, DateTime hastaUtc) =>
            Task.FromResult(Items.Where(l => l.IdCompany == companyId && l.Tipo == TipoLiquidacion.Mensual && l.IsClosed && l.LiquidationDate >= desdeUtc && l.LiquidationDate <= hastaUtc).ToList());

        public Task<Liquidation?> GetByIdWithDetailsAsync(int id) => GetByIdAsync(id);
        public Task<Liquidation?> GetByIdWithDetailsForCompanyAsync(int id, int companyId) => GetByIdAsync(id);
        public bool Conformidad { get; set; }
        public Task<bool> HasConformidadAsync(int liquidationId) => Task.FromResult(Conformidad);
        public Task DeleteWithDetailsAsync(Liquidation liquidation) => DeleteAsync(liquidation);
    }

    public class LiquidationServiceTests
    {
        private static LiquidationService Build(FakeConceptoRepo conceptos, FakeWorkdayRepo workdays, FakeLiquidationRepo liquidations, decimal valorHora = 1000m,
            FakeLicenciaRepo? licencias = null, bool conJornada = true)
        {
            var companies = new FakeCompanyRepo();
            companies.Items.Add(new Company { Id = 1, Name = "A", HorasOrdinariasDia = 8, DailyHoursLimit = 12 });
            var users = new FakeUserRepo();
            users.Items.Add(new User { Id = 7, Name = "Ema", IdCompany = 1, FechaIngreso = new DateTime(2026, 6, 1) });
            if (conJornada) workdays.Items.Add(new Workday
            {
                Id = "w", IdUser = 7, IdCompany = 1, HoursWorked = 8, ValorHoraAplicado = valorHora,
                DateEntry = new DateTime(2026, 10, 5), Estado = StatusDay.Aprobada
            });
            return new LiquidationService(liquidations, workdays, companies, users, conceptos, licencias ?? new FakeLicenciaRepo());
        }

        // Pedido de cierre con los datos del último depósito de aportes, que son obligatorios.
        private static LiquidationRequest CierreRequest() => new()
        {
            Month = 10, Year = 2026, FechaPago = new DateTime(2026, 11, 4),
            FechaUltimoDeposito = new DateTime(2026, 10, 10), PeriodoUltimoDeposito = "2026-09", BancoUltimoDeposito = "Banco Nación"
        };

        private static FakeConceptoRepo Conceptos()
        {
            var repo = new FakeConceptoRepo();
            foreach (var c in ConceptoDefaults.For(1)) repo.AddAsync(c).Wait();
            return repo;
        }

        [Fact]
        public async Task CerrarMesGuardaElReciboConRenglonesYNetoIgualAlBrutoMenos17()
        {
            var liquidations = new FakeLiquidationRepo();
            var service = Build(Conceptos(), new FakeWorkdayRepo(), liquidations);

            var liquidation = await service.CerrarMesAsync(1, CierreRequest());

            var detail = Assert.Single(liquidation.detailLiquidations);
            Assert.Equal(8000m, detail.Bruto);
            Assert.Equal(1360m, detail.TotalDescuentos);
            Assert.Equal(6640m, detail.Neto);
            Assert.Equal(detail.Neto, detail.Amount);
            Assert.Equal(6640m, liquidation.Total);
            Assert.Equal("2026-10", detail.Periodo);
            Assert.NotEmpty(detail.Lineas);
            Assert.Single(liquidations.Items);
            Assert.Equal("2026-09", liquidation.PeriodoUltimoDeposito);
            Assert.Equal("Banco Nación", liquidation.BancoUltimoDeposito);
        }

        [Fact]
        public async Task CerrarSinDatosDelUltimoDepositoFalla()
        {
            var liquidations = new FakeLiquidationRepo();
            var service = Build(Conceptos(), new FakeWorkdayRepo(), liquidations);

            // Sin fecha ni período.
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.CerrarMesAsync(1, new LiquidationRequest { Month = 10, Year = 2026 }));
            // Con fecha pero sin período.
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.CerrarMesAsync(1, new LiquidationRequest { Month = 10, Year = 2026, FechaUltimoDeposito = new DateTime(2026, 10, 10) }));
            Assert.Empty(liquidations.Items);
        }

        [Fact]
        public async Task CerrarSinFechaDePagoFalla()
        {
            var liquidations = new FakeLiquidationRepo();
            var service = Build(Conceptos(), new FakeWorkdayRepo(), liquidations);
            var request = CierreRequest();
            request.FechaPago = null;

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.CerrarMesAsync(1, request));
            Assert.Empty(liquidations.Items);
        }

        [Fact]
        public async Task NoSePuedeAnularUnaLiquidacionConConformidades()
        {
            var liquidations = new FakeLiquidationRepo { Conformidad = true };
            var service = Build(Conceptos(), new FakeWorkdayRepo(), liquidations);
            var liq = await service.CerrarMesAsync(1, CierreRequest());

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => service.DeleteCierreMesAsync(1, liq.Id));
            Assert.Contains("conformidad", ex.Message);
            Assert.Single(liquidations.Items);
        }

        [Fact]
        public async Task SimularNoGuardaYDevuelveElNombreDelEmpleadoYLosRenglones()
        {
            var liquidations = new FakeLiquidationRepo();
            var service = Build(Conceptos(), new FakeWorkdayRepo(), liquidations);

            // La simulación no exige los datos del depósito.
            var resumen = await service.SimularLiquidacionResumenAsync(1, new LiquidationRequest { Month = 10, Year = 2026 });

            Assert.False(resumen.IsClosed);
            var detalle = Assert.Single(resumen.Detalles);
            Assert.Equal("Ema", detalle.NombreEmpleado);
            Assert.Equal(6640m, detalle.Monto);
            Assert.NotEmpty(detalle.Lineas);
            Assert.Empty(liquidations.Items);
        }

        [Fact]
        public async Task RechazaElCierreSiAlgunNetoDaNegativoNombrandoAlEmpleado()
        {
            var conceptos = Conceptos();
            // Descuento fijo mayor que el bruto: neto negativo.
            await conceptos.AddAsync(new ConceptoLiquidacion
            {
                IdCompany = 1, Codigo = 240, Descripcion = "Embargo", Tipo = TipoConcepto.Descuento,
                BaseCalculo = BaseCalculo.Fijo, MontoFijo = 50000m, IsActive = true
            });
            var liquidations = new FakeLiquidationRepo();
            var service = Build(conceptos, new FakeWorkdayRepo(), liquidations);

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.CerrarMesAsync(1, CierreRequest()));

            Assert.Contains("Ema", ex.Message);
            Assert.Empty(liquidations.Items);
        }

        private static Licencia Lic(TipoLicencia tipo, DateTime desde, DateTime hasta, EstadoLicencia estado = EstadoLicencia.Aprobada) => new()
        {
            Id = 1, IdCompany = 1, IdUser = 7, Tipo = tipo, Desde = desde, Hasta = hasta, Dias = (hasta - desde).Days + 1, Estado = estado,
            ValorDiarioAplicado = 8000m
        };

        [Fact]
        public async Task UnEmpleadoSoloConVacacionesSeLiquidaConDiasPorHorasPorValorHora()
        {
            var licencias = new FakeLicenciaRepo();
            licencias.Items.Add(Lic(TipoLicencia.Vacaciones, new DateTime(2026, 10, 12), new DateTime(2026, 10, 16)));
            var service = Build(Conceptos(), new FakeWorkdayRepo(), new FakeLiquidationRepo(), licencias: licencias, conJornada: false);

            var resumen = await service.SimularLiquidacionResumenAsync(1, new LiquidationRequest { Month = 10, Year = 2026 });

            var detalle = Assert.Single(resumen.Detalles);
            var linea = Assert.Single(detalle.Lineas, l => l.Codigo == 140);
            Assert.Equal(5m, linea.Cantidad);          // 5 días
            Assert.Equal(8000m, linea.Base);           // valor diario = 8 h x 1000
            Assert.Equal(40000m, linea.Importe);
            Assert.Equal(40000m, detalle.Bruto);
            Assert.Equal(6800m, detalle.TotalDescuentos); // 17% del bruto, sin sindicato
            Assert.Equal(33200m, detalle.Monto);
        }

        [Fact]
        public async Task SiNoHayJornadasNiLicenciasPagasSeMantieneElError()
        {
            var licencias = new FakeLicenciaRepo();
            // "Otra" no se paga: no alcanza para liquidar.
            licencias.Items.Add(Lic(TipoLicencia.Otra, new DateTime(2026, 10, 12), new DateTime(2026, 10, 16)));
            var service = Build(Conceptos(), new FakeWorkdayRepo(), new FakeLiquidationRepo(), licencias: licencias, conJornada: false);

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.SimularLiquidacionResumenAsync(1, new LiquidationRequest { Month = 10, Year = 2026 }));
            Assert.Contains("No hay jornadas aprobadas", ex.Message);
        }

        [Fact]
        public async Task UnaLicenciaPagaSinValorDiarioNoSeLiquida()
        {
            var licencias = new FakeLicenciaRepo();
            var sinValor = Lic(TipoLicencia.Enfermedad, new DateTime(2026, 10, 12), new DateTime(2026, 10, 13));
            sinValor.ValorDiarioAplicado = 0;
            licencias.Items.Add(sinValor);
            var service = Build(Conceptos(), new FakeWorkdayRepo(), new FakeLiquidationRepo(), licencias: licencias, conJornada: false);

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.SimularLiquidacionResumenAsync(1, new LiquidationRequest { Month = 10, Year = 2026 }));
            Assert.Contains("valor diario", ex.Message);
        }

        [Fact]
        public async Task SiHayUnaJornadaAprobadaEnUnDiaDeLicenciaAprobadaNoSeLiquida()
        {
            var licencias = new FakeLicenciaRepo();
            // La jornada de Ema es del 05/10: la licencia la pisa.
            licencias.Items.Add(Lic(TipoLicencia.Estudio, new DateTime(2026, 10, 4), new DateTime(2026, 10, 6)));
            var service = Build(Conceptos(), new FakeWorkdayRepo(), new FakeLiquidationRepo(), licencias: licencias);

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.SimularLiquidacionResumenAsync(1, new LiquidationRequest { Month = 10, Year = 2026 }));
            Assert.Contains("Ema", ex.Message);
            Assert.Contains("05/10/2026", ex.Message);
        }

        [Fact]
        public async Task NoSePuedeCerrarElMesConLicenciasPendientesPeroSiSimular()
        {
            var licencias = new FakeLicenciaRepo();
            licencias.Items.Add(Lic(TipoLicencia.Vacaciones, new DateTime(2026, 10, 26), new DateTime(2026, 11, 3), EstadoLicencia.Pendiente));
            var liquidations = new FakeLiquidationRepo();
            var service = Build(Conceptos(), new FakeWorkdayRepo(), liquidations, licencias: licencias);

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => service.CerrarMesAsync(1, CierreRequest()));
            Assert.Contains("pendientes", ex.Message);
            Assert.Contains("Ema", ex.Message);
            Assert.Empty(liquidations.Items);

            // La simulación no se traba, y resuelta la licencia el cierre sale.
            await service.SimularLiquidacionResumenAsync(1, new LiquidationRequest { Month = 10, Year = 2026 });
            licencias.Items[0].Estado = EstadoLicencia.Rechazada;
            await service.CerrarMesAsync(1, CierreRequest());
            Assert.Single(liquidations.Items);
        }
    }

    public class CompanyHorasOrdinariasTests
    {
        private static (CompanyService, FakeCompanyRepo) Build()
        {
            var companies = new FakeCompanyRepo();
            companies.Items.Add(new Company { Id = 1, Name = "A", DailyHoursLimit = 10, HorasOrdinariasDia = 8 });
            return (new CompanyService(companies, new FakeRateHistoryRepo(), new FakeConceptoRepo()), companies);
        }

        private static CompanyProfileRequest Req(decimal? horas) => new() { Name = "A", Cuit = 30711000001, HorasOrdinariasDia = horas };

        [Fact]
        public async Task HorasOrdinariasDebenEstarEntre1Y24YNoSuperarElTopeDeCarga()
        {
            var (service, companies) = Build();
            await Assert.ThrowsAsync<OperationNotAllowedException>(() => service.UpdateProfileAsync(1, Req(0.5m)));
            await Assert.ThrowsAsync<OperationNotAllowedException>(() => service.UpdateProfileAsync(1, Req(25)));
            await Assert.ThrowsAsync<OperationNotAllowedException>(() => service.UpdateProfileAsync(1, Req(11)));   // tope diario = 10

            await service.UpdateProfileAsync(1, Req(9));
            Assert.Equal(9m, companies.Items[0].HorasOrdinariasDia);
        }

        [Fact]
        public async Task ElTopeDeCargaNoPuedeQuedarPorDebajoDeLasHorasOrdinarias()
        {
            var (service, _) = Build();
            await Assert.ThrowsAsync<OperationNotAllowedException>(() => service.UpdateDailyLimitAsync(1, new CompanyDailyLimitRequest { DailyHoursLimit = 7 }));
        }
    }
}
