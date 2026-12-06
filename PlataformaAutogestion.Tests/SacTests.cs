using PlataformaAutogestion.Application.Models.Request;
using PlataformaAutogestion.Application.Services;
using PlataformaAutogestion.Domain.Entities;
using PlataformaAutogestion.Domain.Enums;
using PlataformaAutogestion.Domain.Exceptions;
using Xunit;
using static PlataformaAutogestion.Domain.Enums.QuestionState;

namespace PlataformaAutogestion.Tests
{
    public class SacEngineTests
    {
        private static readonly DateTime Inicio = new(2026, 1, 1);
        private static readonly DateTime Fin = new(2026, 6, 30);   // 181 días corridos

        private static List<ConceptoLiquidacion> Conceptos() => ConceptoDefaults.For(1);

        [Fact]
        public void ElSacEsElCincuentaPorCientoDeLaMejorRemuneracionYLlevaLosAportesSinAntiguedad()
        {
            // Ingresó hace años: en la mensual tendría antigüedad, en el SAC no.
            var r = LiquidationEngine.CalcularSac(new User { FechaIngreso = new DateTime(2015, 3, 1) }, Inicio, Fin, 200000m, Conceptos());

            Assert.Equal(100000m, r.Bruto);                       // 200000 x 50%
            Assert.Equal(17000m, r.TotalDescuentos);              // 11% + 3% + 3% = 17%, sin sindicato
            Assert.Equal(83000m, r.Neto);                         // bruto - 17%
            Assert.Equal(6000m, r.TotalContribuciones);           // 6% de obra social sobre el SAC
            Assert.Equal(new[] { 180, 200, 210, 220, 304 }, r.Lineas.Select(l => l.Codigo).ToArray());
            var sac = r.Lineas.Single(l => l.Codigo == 180);
            Assert.Equal(181m, sac.Cantidad);
            Assert.Equal(200000m, sac.Base);
            Assert.Equal(50m, sac.Porcentaje);
            Assert.Equal(TipoConcepto.Remunerativo, sac.Tipo);
        }

        [Fact]
        public void ElProporcionalPorIngresoEnElSemestreUsaLosDiasCorridos()
        {
            // 01/04 al 30/06 = 91 días de 181: 181000 x 50% x 91/181 = 45500.
            var r = LiquidationEngine.CalcularSac(new User { FechaIngreso = new DateTime(2026, 4, 1) }, Inicio, Fin, 181000m, Conceptos());

            var sac = r.Lineas.Single(l => l.Codigo == 180);
            Assert.Equal(91m, sac.Cantidad);
            Assert.Equal(45500m, sac.Importe);
            Assert.Equal(Math.Round(50m * 91 / 181, 4), sac.Porcentaje);
            Assert.Equal(45500m, r.Bruto);
            Assert.Equal(45500m - 7735m, r.Neto);                  // 17% de 45500 = 7735
        }

        [Fact]
        public void ElBordeDelIngresoElPrimerDiaDelSemestreEsCompletoYUnDiaDespuesNo()
        {
            var primerDia = LiquidationEngine.CalcularSac(new User { FechaIngreso = new DateTime(2026, 1, 1) }, Inicio, Fin, 181000m, Conceptos());
            var antes = LiquidationEngine.CalcularSac(new User { FechaIngreso = new DateTime(2025, 12, 31) }, Inicio, Fin, 181000m, Conceptos());
            var segundoDia = LiquidationEngine.CalcularSac(new User { FechaIngreso = new DateTime(2026, 1, 2) }, Inicio, Fin, 181000m, Conceptos());

            Assert.Equal(90500m, primerDia.Bruto);
            Assert.Equal(181m, primerDia.Lineas[0].Cantidad);
            Assert.Equal(50m, primerDia.Lineas[0].Porcentaje);
            Assert.Equal(90500m, antes.Bruto);
            Assert.Equal(180m, segundoDia.Lineas[0].Cantidad);
            Assert.Equal(90000m, segundoDia.Bruto);                // 90500 x 180/181
        }

        [Fact]
        public void SinFechaDeIngresoSeTomaElSemestreCompleto()
        {
            var r = LiquidationEngine.CalcularSac(new User(), Inicio, Fin, 100000m, Conceptos());
            Assert.Equal(50000m, r.Bruto);
            Assert.Equal(181m, r.Lineas[0].Cantidad);
        }

        [Fact]
        public void ElSegundoSemestreCuentaSusPropiosDias()
        {
            // 01/07 al 31/12 = 184 días.
            var r = LiquidationEngine.CalcularSac(new User { FechaIngreso = new DateTime(2026, 10, 1) }, new DateTime(2026, 7, 1), new DateTime(2026, 12, 31), 184000m, Conceptos());
            Assert.Equal(92m, r.Lineas[0].Cantidad);              // 01/10 al 31/12
            Assert.Equal(46000m, r.Bruto);                         // 92000 x 92/184
        }

        [Fact]
        public void ElTopeDeBaseDelSacEsElMensualPorCincuentaPorCiento()
        {
            var conceptos = Conceptos();
            conceptos.Single(c => c.Codigo == 200).BaseMaxima = 50000m;   // tope mensual del aporte jubilatorio

            var r = LiquidationEngine.CalcularSac(new User(), Inicio, Fin, 200000m, conceptos);

            var jubilacion = r.Lineas.Single(l => l.Codigo == 200);
            Assert.Equal(25000m, jubilacion.Base);                         // 50000 x 50%
            Assert.Equal(2750m, jubilacion.Importe);                       // 11% de 25000
            Assert.Equal(100000m - 2750m - 3000m - 3000m, r.Neto);
        }

        [Fact]
        public void ElMinimoDeBaseDelSacTambienSeEscala()
        {
            var conceptos = Conceptos();
            conceptos.Single(c => c.Codigo == 210).BaseMinima = 400000m;  // mínimo mensual: 200000 en el SAC

            var r = LiquidationEngine.CalcularSac(new User(), Inicio, Fin, 200000m, conceptos);   // SAC = 100000

            var pami = r.Lineas.Single(l => l.Codigo == 210);
            Assert.Equal(200000m, pami.Base);
            Assert.Equal(6000m, pami.Importe);                             // 3% de 200000
        }

        [Fact]
        public void ElTopeDelSacProporcionalSeProporcionaPorLosDiasComputados()
        {
            var conceptos = Conceptos();
            conceptos.Single(c => c.Codigo == 200).BaseMaxima = 50000m;

            // 91 de 181 días: tope = 50000 x 50% x 91/181.
            var r = LiquidationEngine.CalcularSac(new User { FechaIngreso = new DateTime(2026, 4, 1) }, Inicio, Fin, 181000m, conceptos);

            var tope = 50000m * (0.5m * 91 / 181);
            var jubilacion = r.Lineas.Single(l => l.Codigo == 200);
            Assert.Equal(tope, jubilacion.Base);
            Assert.Equal(Math.Round(tope * 0.11m, 2, MidpointRounding.AwayFromZero), jubilacion.Importe);
            Assert.True(tope < r.Bruto);   // el tope de verdad recorta la base (12569 < 45500)
        }

        [Fact]
        public void LosConceptosDeMontoFijoNoSeAplicanAlSac()
        {
            var conceptos = Conceptos();
            conceptos.Add(new ConceptoLiquidacion { IdCompany = 1, Codigo = 240, Descripcion = "Embargo", Tipo = TipoConcepto.Descuento, BaseCalculo = BaseCalculo.Fijo, MontoFijo = 50000m, IsActive = true });
            conceptos.Add(new ConceptoLiquidacion { IdCompany = 1, Codigo = 306, Descripcion = "Fijo patronal", Tipo = TipoConcepto.ContribucionPatronal, BaseCalculo = BaseCalculo.Fijo, MontoFijo = 1000m, IsActive = true });

            var r = LiquidationEngine.CalcularSac(new User(), Inicio, Fin, 200000m, conceptos);

            Assert.DoesNotContain(r.Lineas, l => l.Codigo == 240 || l.Codigo == 306);
            Assert.Equal(100000m - 17000m, r.Neto);
            Assert.Equal(6000m, r.TotalContribuciones);
        }

        [Fact]
        public void UnDadoDeBajaSeComputaSoloHastaElUltimoDiaLiquidado()
        {
            // Liquidado hasta el 28/02: 59 días de 181.
            var r = LiquidationEngine.CalcularSac(new User { FechaIngreso = new DateTime(2020, 1, 1) }, Inicio, Fin, 181000m, Conceptos(), new DateTime(2026, 2, 28));

            Assert.Equal(59m, r.Lineas[0].Cantidad);
            Assert.Equal(Math.Round(181000m * 0.5m * 59 / 181, 2, MidpointRounding.AwayFromZero), r.Bruto);
        }

        [Fact]
        public void SinElConceptoSacActivoNoSeLiquida()
        {
            var conceptos = Conceptos();
            conceptos.Single(c => c.Codigo == 180).IsActive = false;
            var ex = Assert.Throws<InvalidOperationException>(() => LiquidationEngine.CalcularSac(new User(), Inicio, Fin, 100000m, conceptos));
            Assert.Contains("SAC", ex.Message);
        }
    }

    public class SacServiceTests
    {
        private static readonly int Anio = 2026;

        private static Liquidation Mensual(int id, int mes, int idCompany, params (int IdUser, decimal Bruto, decimal Neto)[] recibos) => new()
        {
            Id = id, IdCompany = idCompany, Tipo = TipoLiquidacion.Mensual, IsClosed = true,
            LiquidationDate = DateTime.SpecifyKind(new DateTime(Anio, mes, DateTime.DaysInMonth(Anio, mes)), DateTimeKind.Utc),
            detailLiquidations = recibos.Select(r => new DetailLiquidation { IdUser = r.IdUser, IdCompany = idCompany, Bruto = r.Bruto, Neto = r.Neto, Amount = r.Neto }).ToList()
        };

        private static SacRequest Req(int semestre = 1, bool conDatos = true) => new()
        {
            Anio = Anio, Semestre = semestre,
            FechaPago = conDatos ? new DateTime(2026, 7, 4) : null,
            FechaUltimoDeposito = conDatos ? new DateTime(2026, 6, 12) : null,
            PeriodoUltimoDeposito = conDatos ? "2026-05" : null,
            BancoUltimoDeposito = "Banco Nación"
        };

        private static (LiquidationService Service, FakeLiquidationRepo Liquidations, FakeUserRepo Users) Build(bool conJunio = true, Action<FakeConceptoRepo>? ajustarConceptos = null)
        {
            var liquidations = new FakeLiquidationRepo();
            // Ema: marzo tiene el mayor bruto (120000) aunque su neto no es el mayor; junio es la mensual que habilita el SAC.
            liquidations.Items.Add(Mensual(101, 1, 1, (7, 90000m, 80000m), (8, 60000m, 50000m)));
            liquidations.Items.Add(Mensual(102, 3, 1, (7, 120000m, 60000m)));
            if (conJunio) liquidations.Items.Add(Mensual(103, 6, 1, (7, 100000m, 83000m), (8, 70000m, 58100m)));
            // Otra empresa: nunca entra en las cuentas de la empresa 1.
            liquidations.Items.Add(Mensual(104, 6, 2, (99, 9999999m, 1m)));

            var users = new FakeUserRepo();
            users.Items.Add(new User { Id = 7, Name = "Ema", IdCompany = 1, FechaIngreso = new DateTime(2020, 1, 1) });
            users.Items.Add(new User { Id = 8, Name = "Lu", IdCompany = 1, FechaIngreso = new DateTime(2026, 4, 1) });
            users.Items.Add(new User { Id = 9, Name = "Sin mensual", IdCompany = 1, FechaIngreso = new DateTime(2020, 1, 1) });
            var conceptos = new FakeConceptoRepo();
            foreach (var c in ConceptoDefaults.For(1)) conceptos.AddAsync(c).Wait();
            ajustarConceptos?.Invoke(conceptos);
            var companies = new FakeCompanyRepo();
            companies.Items.Add(new Company { Id = 1, Name = "A", HorasOrdinariasDia = 8 });

            return (new LiquidationService(liquidations, new FakeWorkdayRepo(), companies, users, conceptos, new FakeLicenciaRepo()), liquidations, users);
        }

        [Fact]
        public async Task LaMejorRemuneracionSaleDelBrutoYNoDelNeto()
        {
            var (service, _, _) = Build();

            var vista = await service.SimularSacAsync(1, Req());

            var ema = vista.Detalles.Single(d => d.IdUser == 7);
            Assert.Equal(60000m, ema.Bruto);                      // 120000 (marzo) x 50%
            Assert.Equal(60000m - 10200m, ema.Monto);             // menos 17%
            Assert.Equal(TipoLiquidacion.Sac, vista.Tipo);
            Assert.False(vista.IsClosed);
            Assert.Equal("1er semestre 2026", vista.PeriodoLegible);
        }

        [Fact]
        public async Task SoloEntranLosEmpleadosConUnaMensualCerradaYElProporcionalSeAplica()
        {
            var (service, _, _) = Build();

            var vista = await service.SimularSacAsync(1, Req());

            Assert.DoesNotContain(vista.Detalles, d => d.IdUser == 9);   // sin mensual cerrada en el semestre
            Assert.DoesNotContain(vista.Detalles, d => d.IdUser == 99);  // empleado de otra empresa
            var lu = vista.Detalles.Single(d => d.IdUser == 8);
            // Mejor bruto 70000 (junio), ingresó el 01/04: 70000 x 50% x 91/181.
            Assert.Equal(Math.Round(70000m * 0.5m * 91 / 181, 2), lu.Bruto);
            Assert.Equal(2, vista.Detalles.Count);
        }

        [Fact]
        public async Task LaVistaPreviaAdvierteSiFaltaLaMensualDeJunioOElIngreso()
        {
            var (service, _, users) = Build(conJunio: false);
            users.Items.Single(u => u.Id == 7).FechaIngreso = null;

            var vista = await service.SimularSacAsync(1, Req());

            Assert.Contains(vista.Advertencias, a => a.Contains("junio"));
            Assert.Contains(vista.Advertencias, a => a.Contains("Ema") && a.Contains("fecha de ingreso"));
            // Sin fecha de ingreso se toma el semestre completo.
            Assert.Equal(60000m, vista.Detalles.Single(d => d.IdUser == 7).Bruto);
        }

        [Fact]
        public async Task ParaCerrarElSacHaceFaltaLaMensualDeJunioCerrada()
        {
            var (service, liquidations, _) = Build(conJunio: false);
            var antes = liquidations.Items.Count;

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => service.CerrarSacAsync(1, Req()));
            Assert.Contains("junio", ex.Message);
            Assert.Equal(antes, liquidations.Items.Count);
        }

        [Fact]
        public async Task ParaCerrarSeExigenFechaDePagoYUltimoDeposito()
        {
            var (service, liquidations, _) = Build();
            var antes = liquidations.Items.Count;

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.CerrarSacAsync(1, Req(conDatos: false)));
            Assert.Equal(antes, liquidations.Items.Count);
        }

        [Fact]
        public async Task NoSePuedeCerrarDosVecesElSacDelMismoSemestrePeroSiOtroSemestre()
        {
            var (service, liquidations, _) = Build();

            var sac = await service.CerrarSacAsync(1, Req());
            Assert.Equal(TipoLiquidacion.Sac, sac.Tipo);
            Assert.True(sac.IsClosed);

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => service.CerrarSacAsync(1, Req()));
            Assert.Contains("Ya existe", ex.Message);
            Assert.Single(liquidations.Items, l => l.Tipo == TipoLiquidacion.Sac);

            // El segundo semestre no tiene mensuales: falla por otra razón, no por el SAC del primero.
            var ex2 = await Assert.ThrowsAsync<InvalidOperationException>(() => service.CerrarSacAsync(1, Req(2)));
            Assert.DoesNotContain("Ya existe", ex2.Message);
        }

        [Fact]
        public async Task LaMensualDeJunioYElSacDeJunioConviven()
        {
            var (service, liquidations, _) = Build();

            var sac = await service.CerrarSacAsync(1, Req());

            // La mensual de junio sigue existiendo y cada consulta devuelve la suya.
            Assert.True(await liquidations.ExistsLiquidationForPeriodAsync(1, 6, Anio));
            Assert.True(await liquidations.ExistsLiquidationForPeriodAsync(1, 6, Anio, TipoLiquidacion.Sac));
            Assert.Equal(TipoLiquidacion.Mensual, (await liquidations.GetByPeriodAsync(1, 6, Anio))!.Tipo);
            Assert.Equal(sac.Id, (await liquidations.GetByPeriodAsync(1, 6, Anio, TipoLiquidacion.Sac))!.Id);

            var consulta = await service.GetSacAsync(1, Anio, 1);
            Assert.Equal(sac.Id, consulta.LiquidationId);
            Assert.Equal(TipoLiquidacion.Sac, consulta.Tipo);
            Assert.All(sac.detailLiquidations, d => Assert.Equal("2026-S1", d.Periodo));
            Assert.All(sac.detailLiquidations, d => Assert.Equal(d.Neto, d.Amount));
        }

        private static LiquidationService BuildParaCerrarJunio(FakeLiquidationRepo liquidations)
        {
            var users = new FakeUserRepo();
            users.Items.Add(new User { Id = 7, Name = "Ema", IdCompany = 1, FechaIngreso = new DateTime(2020, 1, 1) });
            var workdays = new FakeWorkdayRepo();
            workdays.Items.Add(new Workday { Id = "w", IdUser = 7, IdCompany = 1, HoursWorked = 8, ValorHoraAplicado = 1000m, DateEntry = new DateTime(Anio, 6, 5), Estado = StatusDay.Aprobada });
            var conceptos = new FakeConceptoRepo();
            foreach (var c in ConceptoDefaults.For(1)) conceptos.AddAsync(c).Wait();
            var companies = new FakeCompanyRepo();
            companies.Items.Add(new Company { Id = 1, Name = "A", HorasOrdinariasDia = 8 });
            return new LiquidationService(liquidations, workdays, companies, users, conceptos, new FakeLicenciaRepo());
        }

        private static LiquidationRequest CierreDeJunio() => new()
        {
            Month = 6, Year = Anio, FechaPago = new DateTime(Anio, 7, 4), FechaUltimoDeposito = new DateTime(Anio, 6, 12), PeriodoUltimoDeposito = "2026-05"
        };

        [Fact]
        public async Task UnSacDelSegundoSemestreNoImpideCerrarLaMensualDeJunioPeroUnoDelPrimeroSi()
        {
            // SAC del 2do semestre (31/12): no tiene que ver con junio.
            var liquidations = new FakeLiquidationRepo();
            liquidations.Items.Add(new Liquidation { Id = 1, IdCompany = 1, Tipo = TipoLiquidacion.Sac, IsClosed = true, LiquidationDate = new DateTime(Anio, 12, 31) });
            var cerrada = await BuildParaCerrarJunio(liquidations).CerrarMesAsync(1, CierreDeJunio());
            Assert.Equal(TipoLiquidacion.Mensual, cerrada.Tipo);
            Assert.Equal(2, liquidations.Items.Count);

            // SAC del 1er semestre (30/06) cerrado: la mensual de junio lo habría alimentado, hay que anularlo antes.
            var otras = new FakeLiquidationRepo();
            otras.Items.Add(new Liquidation { Id = 1, IdCompany = 1, Tipo = TipoLiquidacion.Sac, IsClosed = true, LiquidationDate = new DateTime(Anio, 6, 30) });
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => BuildParaCerrarJunio(otras).CerrarMesAsync(1, CierreDeJunio()));
            Assert.Contains("SAC", ex.Message);
            Assert.Contains("1er semestre 2026", ex.Message);
            Assert.Single(otras.Items);
        }

        [Fact]
        public async Task LaVistaPreviaListaLosMesesDelSemestreSinMensualCerrada()
        {
            var (service, _, _) = Build();   // hay mensuales de enero, marzo y junio

            var vista = await service.SimularSacAsync(1, Req());

            Assert.Contains(vista.Advertencias, a => a == "Meses del semestre sin liquidación mensual cerrada: febrero, abril, mayo.");
        }

        [Fact]
        public async Task UnNetoNegativoDelSacFrenaLaLiquidacionNombrandoAlEmpleado()
        {
            // Mínimo de base enorme en la jubilación: el aporte supera al SAC.
            var (service, liquidations, _) = Build(ajustarConceptos: c => c.Items.Single(x => x.Codigo == 200).BaseMinima = 10_000_000m);
            var antes = liquidations.Items.Count;

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => service.CerrarSacAsync(1, Req()));
            Assert.Contains("negativo", ex.Message);
            Assert.Contains("Ema", ex.Message);
            Assert.Equal(antes, liquidations.Items.Count);
        }

        [Fact]
        public async Task UnEmpleadoDadoDeBajaCobraElSacProporcionalHastaSuUltimoMesLiquidado()
        {
            var (service, liquidations, users) = Build();
            users.Items.Add(new User { Id = 10, Name = "Baja", IdCompany = 1, IsActive = false, FechaIngreso = new DateTime(2020, 1, 1) });
            liquidations.Items.Add(Mensual(105, 1, 1, (10, 80000m, 70000m)));
            liquidations.Items.Add(Mensual(106, 2, 1, (10, 100000m, 83000m)));

            var vista = await service.SimularSacAsync(1, Req());

            var baja = vista.Detalles.Single(d => d.IdUser == 10);
            // 01/01 al 28/02 = 59 días de 181, sobre la mejor remuneración (100000).
            Assert.Equal(59m, baja.Lineas.Single(l => l.Codigo == 180).Cantidad);
            Assert.Equal(Math.Round(100000m * 0.5m * 59 / 181, 2, MidpointRounding.AwayFromZero), baja.Bruto);
            Assert.Contains(vista.Advertencias, a => a.Contains("Baja") && a.Contains("dado de baja") && a.Contains("28/02/2026"));
            // Los activos siguen completos.
            Assert.Equal(60000m, vista.Detalles.Single(d => d.IdUser == 7).Bruto);
        }

        [Fact]
        public async Task NoSePuedeAnularUnaMensualDelSemestreConSacCerradoPeroSiElSac()
        {
            var (service, liquidations, _) = Build();
            var sac = await service.CerrarSacAsync(1, Req());

            // Cualquier mensual del semestre (enero, marzo o junio) alimentó el SAC.
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => service.DeleteCierreMesAsync(1, 101));
            Assert.Contains("SAC", ex.Message);
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.DeleteCierreMesAsync(1, 102));
            Assert.Contains(liquidations.Items, l => l.Id == 101);

            // Anulando primero el SAC, la mensual se puede anular.
            await service.DeleteCierreMesAsync(1, sac.Id);
            await service.DeleteCierreMesAsync(1, 101);
            Assert.DoesNotContain(liquidations.Items, l => l.Id == 101 || l.Id == sac.Id);
        }

        [Fact]
        public async Task UnSacSeAnulaConLaMismaReglaDeConformidades()
        {
            var (service, liquidations, _) = Build();
            var sac = await service.CerrarSacAsync(1, Req());
            liquidations.Conformidad = true;

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => service.DeleteCierreMesAsync(1, sac.Id));
            Assert.Contains("conformidad", ex.Message);
        }

        [Fact]
        public async Task ElSacDeOtraEmpresaNoSeVeNiSeAnula()
        {
            var (service, liquidations, _) = Build();
            liquidations.Items.Add(new Liquidation { Id = 50, IdCompany = 2, Tipo = TipoLiquidacion.Sac, IsClosed = true, LiquidationDate = new DateTime(Anio, 6, 30) });

            await Assert.ThrowsAsync<EntityNotFoundException>(() => service.GetSacAsync(1, Anio, 1));
            await Assert.ThrowsAnyAsync<Exception>(() => service.DeleteCierreMesAsync(1, 50));
            Assert.Contains(liquidations.Items, l => l.Id == 50);
        }

        [Fact]
        public async Task ElSemestreTieneQueSerUnoODos()
        {
            var (service, _, _) = Build();
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.SimularSacAsync(1, Req(3)));
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.GetSacAsync(1, Anio, 0));
        }

        [Fact]
        public async Task LasLicenciasSoloSeBloqueanPorLaMensualCerradaNoPorElSac()
        {
            var users = new FakeUserRepo();
            users.Items.Add(new User { Id = 7, Name = "Ema", IdCompany = 1, role = Roles.Empleado, FechaIngreso = new DateTime(2018, 1, 1), IdCargo = 3 });
            var cargos = new FakeCargoRepo();
            cargos.Items.Add(new Cargo { Id = 3, IdCompany = 1, Nombre = "Op", ValorHora = 1000m });
            var companies = new FakeCompanyRepo();
            companies.Items.Add(new Company { Id = 1, Name = "A", HorasOrdinariasDia = 8 });
            var licencias = new FakeLicenciaRepo();
            var liquidations = new FakeLiquidationRepo();
            var service = new LicenciaService(licencias, users, new FakeWorkdayRepo(), liquidations, cargos, companies);
            var anio = DateTime.UtcNow.Year;
            var dto = await service.SolicitarAsync(7, 1, new LicenciaRequest { Tipo = TipoLicencia.Estudio, Desde = new DateTime(anio, 6, 10), Hasta = new DateTime(anio, 6, 11) });

            // Solo hay un SAC de junio: no cuenta como "mes liquidado".
            liquidations.Items.Add(new Liquidation { Id = 1, IdCompany = 1, Tipo = TipoLiquidacion.Sac, IsClosed = true, LiquidationDate = new DateTime(anio, 6, 30) });
            await service.AprobarAsync(dto.Id, 1);
            Assert.Equal(EstadoLicencia.Aprobada, licencias.Items[0].Estado);

            // Con la mensual de junio cerrada, otra licencia de junio sí se bloquea.
            liquidations.Items.Add(new Liquidation { Id = 2, IdCompany = 1, Tipo = TipoLiquidacion.Mensual, IsClosed = true, LiquidationDate = new DateTime(anio, 6, 30) });
            var otra = await service.SolicitarAsync(7, 1, new LicenciaRequest { Tipo = TipoLicencia.Estudio, Desde = new DateTime(anio, 6, 20), Hasta = new DateTime(anio, 6, 21) });
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.AprobarAsync(otra.Id, 1));
        }
    }

    public class SacPdfTests
    {
        [Fact]
        public void ElReciboDelSacTieneTituloYPeriodoDeSemestreYElNetoCierra()
        {
            var liq = ReciboPdfTests.Ejemplo(conLineas: false);
            var detalle = liq.detailLiquidations[0];
            liq.Tipo = TipoLiquidacion.Sac;
            liq.LiquidationDate = new DateTime(2026, 6, 30);
            detalle.Periodo = "2026-S1";
            detalle.TotalHours = 0;

            // Mejor bruto del semestre 700000, ingreso en 2022: SAC completo.
            var r = LiquidationEngine.CalcularSac(detalle.User, new DateTime(2026, 1, 1), new DateTime(2026, 6, 30), 700000m, ConceptoDefaults.For(1));
            Assert.Equal(350000m, r.Bruto);
            Assert.Equal(59500m, r.TotalDescuentos);        // 17% de 350000
            Assert.Equal(290500m, r.Neto);                  // 350000 - 59500
            Assert.Equal(21000m, r.TotalContribuciones);    // 6% informado, no se descuenta

            detalle.Lineas.AddRange(r.Lineas);
            detalle.Bruto = r.Bruto; detalle.TotalDescuentos = r.TotalDescuentos; detalle.Neto = r.Neto; detalle.Amount = r.Neto;
            detalle.TotalContribuciones = r.TotalContribuciones;
            var pdf = ReciboPdfGenerator.Generar(liq, liq.detailLiquidations);
            Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));

            var salida = Environment.GetEnvironmentVariable("RECIBO_SAC_PDF");
            if (!string.IsNullOrWhiteSpace(salida)) File.WriteAllBytes(salida, pdf);
        }

        [Fact]
        public void LasEtiquetasDePeriodoDistinguenMensualYSac()
        {
            Assert.Equal("1er semestre 2026", PeriodoFormato.Para(TipoLiquidacion.Sac, "2026-S1", new DateTime(2026, 6, 30)));
            Assert.Equal("2do semestre 2026", PeriodoFormato.Para(TipoLiquidacion.Sac, "2026-S2", new DateTime(2026, 12, 31)));
            Assert.Equal("Junio 2026", PeriodoFormato.Para(TipoLiquidacion.Mensual, "2026-06", new DateTime(2026, 6, 30)));
            Assert.Equal("Octubre 2026", PeriodoFormato.Para(TipoLiquidacion.Mensual, null, new DateTime(2026, 10, 31)));
        }
    }
}
