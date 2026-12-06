using PlataformaAutogestion.Application.Models.Request;
using PlataformaAutogestion.Application.Services;
using PlataformaAutogestion.Domain.Entities;
using PlataformaAutogestion.Domain.Enums;
using PlataformaAutogestion.Domain.Exceptions;
using PlataformaAutogestion.Domain.Interfaces;
using Xunit;

namespace PlataformaAutogestion.Tests
{
    public class FakeConceptoRepo : FakeRepo<ConceptoLiquidacion>, IConceptoLiquidacionRepository
    {
        public Task DeleteAllByCompanyAsync(int companyId) { Items.RemoveAll(c => c.IdCompany == companyId); return Task.CompletedTask; }
        public Task<List<ConceptoLiquidacion>> GetAllByCompanyAsync(int companyId) =>
            Task.FromResult(Items.Where(c => c.IdCompany == companyId).OrderBy(c => c.Codigo).ToList());
    }

    public class LiquidationEngineTests
    {
        private static readonly DateTime FinDePeriodo = new(2026, 11, 30);
        private static readonly Company Empresa = new() { Id = 1, HorasOrdinariasDia = 8 };

        private static List<ConceptoLiquidacion> Conceptos() => ConceptoDefaults.For(1);

        private static User Empleado(DateTime? ingreso = null) => new() { Id = 7, FechaIngreso = ingreso ?? new DateTime(2026, 6, 1) };

        private static Workday Dia(decimal horas, decimal valor = 1000m, bool feriado = false) =>
            new() { HoursWorked = horas, ValorHoraAplicado = valor, EsFeriado = feriado, Estado = PlataformaAutogestion.Domain.Enums.QuestionState.StatusDay.Aprobada };

        [Fact]
        public void EmpleadoDeEjemplo_BrutoMenos17PorCiento_EsElNeto()
        {
            // 20 jornadas de 8 h a $1000 = 160 h. Sin antigüedad (ingresó hace menos de un año), sin sindicato.
            var jornadas = Enumerable.Range(0, 20).Select(_ => Dia(8)).ToList();

            var r = LiquidationEngine.Calcular(jornadas, Empleado(), Empresa, Conceptos(), FinDePeriodo);

            Assert.Equal(160m, r.TotalHoras);
            Assert.Equal(160000m, r.Bruto);                // 160 h * 1000
            Assert.Equal(27200m, r.TotalDescuentos);        // 11% + 3% + 3% = 17% de 160000
            Assert.Equal(132800m, r.Neto);                  // 160000 - 27200, cierra a mano
            Assert.Equal(r.Bruto * 0.83m, r.Neto);
            Assert.Equal(9600m, r.TotalContribuciones);     // 6% de obra social (única contribución activa de la precarga)
            // Las contribuciones se informan pero no se descuentan.
            Assert.Equal(r.Bruto - r.TotalDescuentos, r.Neto);
        }

        [Fact]
        public void LosRenglonesSeCongelanConCodigoBaseYPorcentaje()
        {
            var r = LiquidationEngine.Calcular(new[] { Dia(8) }, Empleado(), Empresa, Conceptos(), FinDePeriodo);

            var jubilacion = r.Lineas.Single(l => l.Codigo == 200);
            Assert.Equal(TipoConcepto.Descuento, jubilacion.Tipo);
            Assert.Equal(8000m, jubilacion.Base);
            Assert.Equal(11m, jubilacion.Porcentaje);
            Assert.Equal(880m, jubilacion.Importe);
            Assert.Equal(Enumerable.Range(1, r.Lineas.Count), r.Lineas.Select(l => l.Orden));
        }

        [Fact]
        public void HorasExtraPagan50PorCientoDeRecargoEnDiaHabilYSeparanLaCantidad()
        {
            // 10 h en un día hábil con 8 h ordinarias: 8 h normales + 2 h extra a 1000 * 1,5.
            var r = LiquidationEngine.Calcular(new[] { Dia(10) }, Empleado(), Empresa, Conceptos(), FinDePeriodo);

            Assert.Equal(8000m, r.Lineas.Single(l => l.Codigo == 100).Importe);
            var extra = r.Lineas.Single(l => l.Codigo == 120);
            Assert.Equal(2m, extra.Cantidad);
            Assert.Equal(50m, extra.Porcentaje);
            Assert.Equal(3000m, extra.Importe);
            Assert.Equal(11000m, r.Bruto);
        }

        [Fact]
        public void HorasExtraEnFeriadoUsanElConcepto121()
        {
            // Feriado con valor hora 2000 (ya es el doble del normal = el 100%): 8 h al valor + 2 h extra SIN recargo adicional.
            // Pagar +100% encima daría 4x la hora normal.
            var r = LiquidationEngine.Calcular(new[] { Dia(10, 2000m, feriado: true) }, Empleado(), Empresa, Conceptos(), FinDePeriodo);

            Assert.Equal(16000m, r.Lineas.Single(l => l.Codigo == 110).Importe);
            var extra = r.Lineas.Single(l => l.Codigo == 121);
            Assert.Equal(4000m, extra.Importe);   // 2 h * 2000
            Assert.Null(extra.Porcentaje);
            Assert.Equal(20000m, r.Bruto);

            // Aunque el concepto 121 tenga un porcentaje cargado, no se aplica encima del valor de feriado.
            var conceptos = Conceptos();
            conceptos.Single(c => c.Codigo == 121).Porcentaje = 100;
            var igual = LiquidationEngine.Calcular(new[] { Dia(10, 2000m, feriado: true) }, Empleado(), Empresa, conceptos, FinDePeriodo);
            Assert.Equal(20000m, igual.Bruto);
        }

        [Fact]
        public void SiElConceptoDeHoraExtraEstaInactivoSePagaComoOrdinaria()
        {
            var conceptos = Conceptos();
            conceptos.Single(c => c.Codigo == 120).IsActive = false;

            var r = LiquidationEngine.Calcular(new[] { Dia(10) }, Empleado(), Empresa, conceptos, FinDePeriodo);

            Assert.DoesNotContain(r.Lineas, l => l.Codigo == 120);
            Assert.Equal(10000m, r.Bruto);
        }

        [Fact]
        public void AntiguedadSumaPorAniosCompletosSobreLasHoras()
        {
            // Ingreso 2024-12-15 hasta 2026-11-30: 1 año completo (el segundo se cumple el 15/12).
            var r = LiquidationEngine.Calcular(new[] { Dia(8) }, Empleado(new DateTime(2024, 12, 15)), Empresa, Conceptos(), FinDePeriodo);
            var ant = r.Lineas.Single(l => l.Codigo == 130);
            Assert.Equal(1m, ant.Cantidad);
            Assert.Equal(80m, ant.Importe);                // 1 año * 1% de 8000
            Assert.Equal(8080m, r.Bruto);

            var dos = LiquidationEngine.Calcular(new[] { Dia(8) }, Empleado(new DateTime(2024, 11, 30)), Empresa, Conceptos(), FinDePeriodo);
            Assert.Equal(160m, dos.Lineas.Single(l => l.Codigo == 130).Importe);   // 2 años cumplidos justo el último día
        }

        [Fact]
        public void LosDescuentosRespetanMinimoYTopeDeBase()
        {
            var conceptos = Conceptos();
            conceptos.Single(c => c.Codigo == 200).BaseMaxima = 5000m;
            conceptos.Single(c => c.Codigo == 210).BaseMinima = 10000m;

            var r = LiquidationEngine.Calcular(new[] { Dia(8) }, Empleado(), Empresa, conceptos, FinDePeriodo);   // bruto 8000

            Assert.Equal(550m, r.Lineas.Single(l => l.Codigo == 200).Importe);   // 11% de 5000
            Assert.Equal(300m, r.Lineas.Single(l => l.Codigo == 210).Importe);   // 3% de 10000
            Assert.Equal(240m, r.Lineas.Single(l => l.Codigo == 220).Importe);   // 3% de 8000
        }

        [Fact]
        public void NetoSumaNoRemunerativoYRestaDescuentosSinTocarLaBase()
        {
            var conceptos = Conceptos();
            conceptos.Add(new ConceptoLiquidacion
            {
                IdCompany = 1, Codigo = 170, Descripcion = "Viático", Tipo = TipoConcepto.NoRemunerativo,
                BaseCalculo = BaseCalculo.Fijo, MontoFijo = 1000m, IsActive = true
            });

            var r = LiquidationEngine.Calcular(new[] { Dia(8) }, Empleado(), Empresa, conceptos, FinDePeriodo);

            Assert.Equal(1000m, r.TotalNoRemunerativo);
            Assert.Equal(1360m, r.TotalDescuentos);        // 17% de 8000: el no remunerativo no tributa
            Assert.Equal(8000m + 1000m - 1360m, r.Neto);
        }

        [Fact]
        public void LaBaseDeCalculoDefineSiSeUsaMontoFijoOPorcentaje()
        {
            var conceptos = Conceptos();
            // Fijo: usa el monto e ignora el porcentaje.
            conceptos.Add(new ConceptoLiquidacion { IdCompany = 1, Codigo = 170, Descripcion = "Fijo", Tipo = TipoConcepto.NoRemunerativo, BaseCalculo = BaseCalculo.Fijo, MontoFijo = 500m, Porcentaje = 10m, IsActive = true });
            // Porcentual: usa el porcentaje sobre las horas e ignora el monto.
            conceptos.Add(new ConceptoLiquidacion { IdCompany = 1, Codigo = 171, Descripcion = "Porcentual", Tipo = TipoConcepto.NoRemunerativo, BaseCalculo = BaseCalculo.RemuneracionHoras, MontoFijo = 999m, Porcentaje = 10m, IsActive = true });
            // Fijo sin monto: no genera renglón.
            conceptos.Add(new ConceptoLiquidacion { IdCompany = 1, Codigo = 172, Descripcion = "Vacio", Tipo = TipoConcepto.Remunerativo, BaseCalculo = BaseCalculo.Fijo, Porcentaje = 10m, IsActive = true });

            var r = LiquidationEngine.Calcular(new[] { Dia(8) }, Empleado(), Empresa, conceptos, FinDePeriodo);

            Assert.Equal(500m, r.Lineas.Single(l => l.Codigo == 170).Importe);
            Assert.Equal(800m, r.Lineas.Single(l => l.Codigo == 171).Importe);   // 10% de 8000
            Assert.DoesNotContain(r.Lineas, l => l.Codigo == 172);
        }

        [Fact]
        public void LaAntiguedadSoloSeCalculaSobreLaRemuneracionPorHoras()
        {
            var conceptos = Conceptos();
            conceptos.Single(c => c.Codigo == 130).BaseCalculo = BaseCalculo.Fijo;   // configuración inválida: no genera renglón

            var r = LiquidationEngine.Calcular(new[] { Dia(8) }, Empleado(new DateTime(2020, 1, 1)), Empresa, conceptos, FinDePeriodo);

            Assert.DoesNotContain(r.Lineas, l => l.Codigo == 130);
        }

        [Fact]
        public void ConceptosInactivosOSinValorNoGeneranRenglon()
        {
            var r = LiquidationEngine.Calcular(new[] { Dia(8) }, Empleado(), Empresa, Conceptos(), FinDePeriodo);
            Assert.DoesNotContain(r.Lineas, l => l.Codigo == 230 || l.Codigo == 300 || l.Codigo == 305);
        }
    }

    public class ConceptoServiceTests
    {
        private static (ConceptoService, FakeConceptoRepo) Build()
        {
            var repo = new FakeConceptoRepo();
            foreach (var c in ConceptoDefaults.For(1)) repo.AddAsync(c).Wait();
            foreach (var c in ConceptoDefaults.For(2)) repo.AddAsync(c).Wait();
            return (new ConceptoService(repo), repo);
        }

        private static ConceptoRequest Req(int codigo = 400, TipoConcepto tipo = TipoConcepto.Descuento, BaseCalculo b = BaseCalculo.BrutoRemunerativo) =>
            new() { Codigo = codigo, Descripcion = "X", Tipo = tipo, BaseCalculo = b, Porcentaje = 2 };

        [Fact]
        public async Task ConceptoDeOtraEmpresaEsForbidden()
        {
            var (service, repo) = Build();
            var ajeno = repo.Items.First(c => c.IdCompany == 2);
            await Assert.ThrowsAsync<ForbiddenException>(() => service.UpdateAsync(ajeno.Id, Req(ajeno.Codigo), 1));
            await Assert.ThrowsAsync<ForbiddenException>(() => service.SetActiveAsync(ajeno.Id, false, 1));
        }

        [Fact]
        public async Task ConceptoFijoExigeMontoYNoLlevaPorcentaje()
        {
            var (service, _) = Build();
            var sinMonto = Req(401, TipoConcepto.Descuento, BaseCalculo.Fijo); sinMonto.Porcentaje = null;
            await Assert.ThrowsAsync<OperationNotAllowedException>(() => service.CreateAsync(sinMonto, 1));

            var conPorcentaje = Req(402, TipoConcepto.Descuento, BaseCalculo.Fijo); conPorcentaje.MontoFijo = 100;
            await Assert.ThrowsAsync<OperationNotAllowedException>(() => service.CreateAsync(conPorcentaje, 1));

            var montoConBasePorcentual = Req(403); montoConBasePorcentual.Porcentaje = null; montoConBasePorcentual.MontoFijo = 100;
            await Assert.ThrowsAsync<OperationNotAllowedException>(() => service.CreateAsync(montoConBasePorcentual, 1));

            var ok = Req(404, TipoConcepto.Descuento, BaseCalculo.Fijo); ok.Porcentaje = null; ok.MontoFijo = 100;
            Assert.Equal(100m, (await service.CreateAsync(ok, 1)).MontoFijo);
        }

        [Fact]
        public async Task LosConceptosDeSistemaConservanSuBase()
        {
            var (service, repo) = Build();
            var antiguedad = repo.Items.First(c => c.IdCompany == 1 && c.Codigo == 130);
            var mala = new ConceptoRequest { Descripcion = "A", Tipo = TipoConcepto.Remunerativo, BaseCalculo = BaseCalculo.Fijo, MontoFijo = 5 };
            await Assert.ThrowsAsync<OperationNotAllowedException>(() => service.UpdateAsync(antiguedad.Id, mala, 1));
        }

        [Fact]
        public async Task ValidaCodigoUnicoPorcentajeXorMontoYHorasObligatorias()
        {
            var (service, repo) = Build();
            await Assert.ThrowsAsync<OperationNotAllowedException>(() => service.CreateAsync(Req(200), 1));

            var ambos = Req(); ambos.MontoFijo = 5;
            await Assert.ThrowsAsync<OperationNotAllowedException>(() => service.CreateAsync(ambos, 1));

            var horas = repo.Items.First(c => c.IdCompany == 1 && c.Codigo == 100);
            await Assert.ThrowsAsync<OperationNotAllowedException>(() => service.SetActiveAsync(horas.Id, false, 1));

            var creado = await service.CreateAsync(Req(), 1);
            Assert.Equal(400, creado.Codigo);
            Assert.True(creado.IsActive);
        }
    }
}
