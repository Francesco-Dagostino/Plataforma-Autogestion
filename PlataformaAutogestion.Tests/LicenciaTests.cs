using PlataformaAutogestion.Application.Models.Request;
using PlataformaAutogestion.Application.Services;
using PlataformaAutogestion.Domain.Entities;
using PlataformaAutogestion.Domain.Enums;
using PlataformaAutogestion.Domain.Exceptions;
using PlataformaAutogestion.Domain.Interfaces;
using Xunit;
using static PlataformaAutogestion.Domain.Enums.QuestionState;

namespace PlataformaAutogestion.Tests
{
    public class FakeLicenciaRepo : FakeRepo<Licencia>, ILicenciaRepository
    {
        private static bool Activa(Licencia l) => l.Estado == EstadoLicencia.Pendiente || l.Estado == EstadoLicencia.Aprobada;

        public Task<List<Licencia>> GetByUserAsync(int userId, int companyId) =>
            Task.FromResult(Items.Where(l => l.IdUser == userId && l.IdCompany == companyId).OrderByDescending(l => l.Desde).ToList());

        public Task<List<Licencia>> GetByCompanyAsync(int companyId, EstadoLicencia? estado, int? userId) =>
            Task.FromResult(Items.Where(l => l.IdCompany == companyId && (estado == null || l.Estado == estado) && (userId == null || l.IdUser == userId)).ToList());

        public Task<List<Licencia>> GetActivasQueSePisanAsync(int userId, int companyId, DateTime desde, DateTime hasta, int? excluirId = null) =>
            Task.FromResult(Items.Where(l => l.IdUser == userId && l.IdCompany == companyId && Activa(l) && l.Desde <= hasta && l.Hasta >= desde && l.Id != excluirId).ToList());

        public Task<List<Licencia>> GetActivasDelAnioAsync(int userId, int companyId, int anio) =>
            GetActivasQueSePisanAsync(userId, companyId, new DateTime(anio, 1, 1), new DateTime(anio, 12, 31));

        public Task<List<Licencia>> GetPendientesEnRangoAsync(int companyId, DateTime desde, DateTime hasta) =>
            Task.FromResult(Items.Where(l => l.IdCompany == companyId && l.Estado == EstadoLicencia.Pendiente && l.Desde <= hasta && l.Hasta >= desde).ToList());

        public Task<List<Licencia>> GetAprobadasEnRangoAsync(int companyId, DateTime desde, DateTime hasta) =>
            Task.FromResult(Items.Where(l => l.IdCompany == companyId && l.Estado == EstadoLicencia.Aprobada && l.Desde <= hasta && l.Hasta >= desde).ToList());
    }

    public class VacacionesRulesTests
    {
        [Theory]
        [InlineData(0, 14)]
        [InlineData(4, 14)]
        [InlineData(5, 21)]
        [InlineData(9, 21)]
        [InlineData(10, 28)]
        [InlineData(19, 28)]
        [InlineData(20, 35)]
        [InlineData(35, 35)]
        public void DiasPorAntiguedadEnLosBordes(int anios, int esperado)
        {
            Assert.Equal(esperado, VacacionesRules.DiasPorAntiguedad(anios));
        }

        [Fact]
        public void LaAntiguedadSeCuentaAl31DeDiciembreDelAnio()
        {
            // Cumple 5 años el 31/12: ya cuenta. Un día después no.
            Assert.Equal(21, VacacionesRules.Corresponden(new DateTime(2021, 12, 31), 2026, 0));
            Assert.Equal(14, VacacionesRules.Corresponden(new DateTime(2022, 1, 1), 2026, 0));
            Assert.Equal(28, VacacionesRules.Corresponden(new DateTime(2016, 12, 31), 2026, 0));
            Assert.Equal(35, VacacionesRules.Corresponden(new DateTime(2006, 12, 31), 2026, 0));
            Assert.Equal(28, VacacionesRules.Corresponden(new DateTime(2007, 1, 1), 2026, 0));
        }

        [Fact]
        public void SiIngresoEnElAnioYNoLlegaA6MesesCorrespondeUnDiaCada20Jornadas()
        {
            // 01/07: al 31/12 tiene 5 meses y 30 días -> proporcional.
            var ingreso = new DateTime(2026, 7, 1);
            Assert.True(VacacionesRules.EsProporcional(ingreso, 2026));
            Assert.Equal(2, VacacionesRules.Corresponden(ingreso, 2026, 45));
            Assert.Equal(0, VacacionesRules.Corresponden(ingreso, 2026, 19));
            // 30/06: justo 6 meses al 31/12 -> corresponden los 14 días completos.
            Assert.False(VacacionesRules.EsProporcional(new DateTime(2026, 6, 30), 2026));
            Assert.Equal(14, VacacionesRules.Corresponden(new DateTime(2026, 6, 30), 2026, 0));
        }

        [Fact]
        public void IngresarElDiaDeFinDeAgostoEsProporcionalAunqueAddMonthsCaigaEnFebrero()
        {
            // 31/08 + 6 meses = 28/02 del año siguiente: pasa el 31/12, o sea que al 31/12 no llega a 6 meses.
            Assert.True(VacacionesRules.EsProporcional(new DateTime(2026, 8, 31), 2026));
            Assert.Equal(1, VacacionesRules.Corresponden(new DateTime(2026, 8, 31), 2026, 25));
            // 30/06 y 01/07 son el borde: justo 6 meses el primero, menos el segundo.
            Assert.False(VacacionesRules.EsProporcional(new DateTime(2026, 6, 30), 2026));
            Assert.True(VacacionesRules.EsProporcional(new DateTime(2026, 7, 1), 2026));
        }

        [Fact]
        public void SinFechaDeIngresoElSaldoEsCeroConUnMensaje()
        {
            var saldo = VacacionesRules.Calcular(null, 2026, 0, 0, 0);
            Assert.Equal(0, saldo.Corresponden);
            Assert.Equal(0, saldo.Disponibles);
            Assert.Contains("fecha de ingreso", saldo.Mensaje);
        }

        [Fact]
        public void ElSaldoDescuentaTomadosYPendientesSinBajarDeCero()
        {
            var saldo = VacacionesRules.Calcular(new DateTime(2021, 1, 1), 2026, 0, tomados: 10, pendientes: 4);
            Assert.Equal(21, saldo.Corresponden);
            Assert.Equal(7, saldo.Disponibles);
            Assert.Equal(0, VacacionesRules.Calcular(new DateTime(2021, 1, 1), 2026, 0, 20, 5).Disponibles);
        }

        [Fact]
        public void DiasEnComunCuentaLosExtremosInclusive()
        {
            Assert.Equal(4, VacacionesRules.DiasEnComun(new DateTime(2026, 10, 28), new DateTime(2026, 11, 4), new DateTime(2026, 10, 1), new DateTime(2026, 10, 31)));
            Assert.Equal(4, VacacionesRules.DiasEnComun(new DateTime(2026, 10, 28), new DateTime(2026, 11, 4), new DateTime(2026, 11, 1), new DateTime(2026, 11, 30)));
            Assert.Equal(0, VacacionesRules.DiasEnComun(new DateTime(2026, 10, 1), new DateTime(2026, 10, 5), new DateTime(2026, 11, 1), new DateTime(2026, 11, 30)));
        }
    }

    public class LicenciaServiceTests
    {
        private static readonly int Anio = DateTime.UtcNow.Year;

        private class Ctx
        {
            public LicenciaService Service = null!;
            public FakeLicenciaRepo Licencias = null!;
            public FakeLiquidationRepo Liquidations = null!;
            public FakeWorkdayRepo Workdays = null!;
            public Cargo? Cargo;
        }

        // Empleado 7 (empresa 1, 6 años de antigüedad: 21 días, cargo de $1000 la hora) y empleado 8 de la empresa 2.
        private static Ctx BuildCtx(DateTime? ingreso = null, bool conCargo = true)
        {
            var users = new FakeUserRepo();
            users.Items.Add(new User { Id = 7, Name = "Ema", IdCompany = 1, role = Roles.Empleado, FechaIngreso = ingreso ?? new DateTime(Anio - 6, 1, 1), IdCargo = conCargo ? 3 : null });
            users.Items.Add(new User { Id = 8, Name = "Otro", IdCompany = 2, role = Roles.Empleado, FechaIngreso = new DateTime(Anio - 6, 1, 1) });
            var cargos = new FakeCargoRepo();
            var cargo = new Cargo { Id = 3, IdCompany = 1, Nombre = "Operario", ValorHora = 1000m };
            if (conCargo) cargos.Items.Add(cargo);
            var companies = new FakeCompanyRepo();
            companies.Items.Add(new Company { Id = 1, Name = "A", HorasOrdinariasDia = 8 });
            var ctx = new Ctx { Licencias = new FakeLicenciaRepo(), Liquidations = new FakeLiquidationRepo(), Workdays = new FakeWorkdayRepo(), Cargo = cargo };
            ctx.Service = new LicenciaService(ctx.Licencias, users, ctx.Workdays, ctx.Liquidations, cargos, companies);
            return ctx;
        }

        private static (LicenciaService Service, FakeLicenciaRepo Licencias, FakeLiquidationRepo Liquidations) Build(DateTime? ingreso = null)
        {
            var c = BuildCtx(ingreso);
            return (c.Service, c.Licencias, c.Liquidations);
        }

        private static LicenciaRequest Req(TipoLicencia tipo, DateTime desde, DateTime hasta, string? motivo = null) =>
            new() { Tipo = tipo, Desde = desde, Hasta = hasta, Motivo = motivo };

        private static DateTime D(int mes, int dia) => new(Anio, mes, dia);

        [Fact]
        public async Task SolicitarCreaUnaLicenciaPendienteConLosDiasCorridosInclusive()
        {
            var (service, licencias, _) = Build();

            var dto = await service.SolicitarAsync(7, 1, Req(TipoLicencia.Vacaciones, D(2, 2), D(2, 6), " Viaje "));

            Assert.Equal(5, dto.Dias);
            Assert.Equal(EstadoLicencia.Pendiente, dto.Estado);
            Assert.Equal("Viaje", dto.Motivo);
            var guardada = Assert.Single(licencias.Items);
            Assert.Equal(DateTimeKind.Utc, guardada.Desde.Kind);
        }

        [Fact]
        public async Task RechazaDesdePosteriorAHasta()
        {
            var (service, _, _) = Build();
            await Assert.ThrowsAsync<OperationNotAllowedException>(() => service.SolicitarAsync(7, 1, Req(TipoLicencia.Estudio, D(3, 10), D(3, 9))));
        }

        [Fact]
        public async Task RechazaMasDiasQueElTope()
        {
            var (service, _, _) = Build();
            await Assert.ThrowsAsync<OperationNotAllowedException>(() => service.SolicitarAsync(7, 1, Req(TipoLicencia.Enfermedad, D(1, 1), D(6, 30))));
        }

        [Fact]
        public async Task RechazaSuperposicionConPendienteOAprobadaPeroNoConRechazadaOCancelada()
        {
            var (service, licencias, _) = Build();
            await service.SolicitarAsync(7, 1, Req(TipoLicencia.Estudio, D(3, 10), D(3, 14)));

            // Se pisa en un solo día (el último de la existente).
            await Assert.ThrowsAsync<OperationNotAllowedException>(() => service.SolicitarAsync(7, 1, Req(TipoLicencia.Enfermedad, D(3, 14), D(3, 16))));
            // Pegada pero sin pisarse: sí.
            await service.SolicitarAsync(7, 1, Req(TipoLicencia.Enfermedad, D(3, 15), D(3, 16)));

            // Una cancelada o rechazada deja libres las fechas.
            licencias.Items[0].Estado = EstadoLicencia.Cancelada;
            await service.SolicitarAsync(7, 1, Req(TipoLicencia.Otra, D(3, 10), D(3, 12)));
        }

        [Fact]
        public async Task VacacionesSinSaldoSuficienteSeRechazan()
        {
            var (service, _, _) = Build(); // 21 días
            await service.SolicitarAsync(7, 1, Req(TipoLicencia.Vacaciones, D(2, 1), D(2, 14)));      // 14 pendientes

            // Quedan 7: 8 días no entran, 7 sí.
            await Assert.ThrowsAsync<OperationNotAllowedException>(() => service.SolicitarAsync(7, 1, Req(TipoLicencia.Vacaciones, D(4, 1), D(4, 8))));
            await service.SolicitarAsync(7, 1, Req(TipoLicencia.Vacaciones, D(4, 1), D(4, 7)));

            var saldo = await service.GetSaldoAsync(7, 1, Anio);
            Assert.Equal(21, saldo.Corresponden);
            Assert.Equal(21, saldo.Pendientes);
            Assert.Equal(0, saldo.Disponibles);
        }

        [Fact]
        public async Task LasAprobadasCuentanComoTomadasYLasOtrasLicenciasNoGastanVacaciones()
        {
            var (service, licencias, _) = Build();
            await service.SolicitarAsync(7, 1, Req(TipoLicencia.Vacaciones, D(2, 1), D(2, 10)));
            await service.AprobarAsync(licencias.Items[0].Id, 1);
            await service.SolicitarAsync(7, 1, Req(TipoLicencia.Enfermedad, D(5, 1), D(5, 20)));

            var saldo = await service.GetSaldoAsync(7, 1, Anio);

            Assert.Equal(10, saldo.Tomados);
            Assert.Equal(0, saldo.Pendientes);
            Assert.Equal(11, saldo.Disponibles);
        }

        [Fact]
        public async Task SinFechaDeIngresoNoSePuedenPedirVacaciones()
        {
            var users = new FakeUserRepo();
            users.Items.Add(new User { Id = 7, Name = "Ema", IdCompany = 1, role = Roles.Empleado });
            var service = new LicenciaService(new FakeLicenciaRepo(), users, new FakeWorkdayRepo(), new FakeLiquidationRepo(), new FakeCargoRepo(), new FakeCompanyRepo());

            var ex = await Assert.ThrowsAsync<OperationNotAllowedException>(() => service.SolicitarAsync(7, 1, Req(TipoLicencia.Vacaciones, D(2, 1), D(2, 3))));
            Assert.Contains("fecha de ingreso", ex.Message);
        }

        [Fact]
        public async Task SoloSePuedeCancelarUnaLicenciaPendiente()
        {
            var (service, licencias, _) = Build();
            var dto = await service.SolicitarAsync(7, 1, Req(TipoLicencia.Estudio, D(3, 10), D(3, 11)));

            await service.CancelarAsync(dto.Id, 7);
            Assert.Equal(EstadoLicencia.Cancelada, licencias.Items[0].Estado);
            Assert.NotNull(licencias.Items[0].FechaResolucion);

            // Ya cancelada: no se cancela de nuevo; tampoco una aprobada.
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.CancelarAsync(dto.Id, 7));
            licencias.Items[0].Estado = EstadoLicencia.Aprobada;
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.CancelarAsync(dto.Id, 7));
        }

        [Fact]
        public async Task ElAdminApruebaYRechazaConMotivoObligatorio()
        {
            var (service, licencias, _) = Build();
            var a = await service.SolicitarAsync(7, 1, Req(TipoLicencia.Estudio, D(3, 10), D(3, 11)));
            var b = await service.SolicitarAsync(7, 1, Req(TipoLicencia.Estudio, D(4, 10), D(4, 11)));

            await service.AprobarAsync(a.Id, 1);
            Assert.Equal(EstadoLicencia.Aprobada, licencias.Items[0].Estado);

            await Assert.ThrowsAsync<OperationNotAllowedException>(() => service.RechazarAsync(b.Id, 1, "  "));
            await service.RechazarAsync(b.Id, 1, " No hay cobertura ");
            Assert.Equal(EstadoLicencia.Rechazada, licencias.Items[1].Estado);
            Assert.Equal("No hay cobertura", licencias.Items[1].MotivoRechazo);

            // Una ya resuelta no se vuelve a resolver.
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.AprobarAsync(a.Id, 1));
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.RechazarAsync(a.Id, 1, "tarde"));
        }

        [Fact]
        public async Task NoSePuedeAprobarSiElRangoTocaUnMesYaLiquidado()
        {
            var (service, licencias, liquidations) = Build();
            // Cruza de enero a febrero y enero ya está liquidado.
            var dto = await service.SolicitarAsync(7, 1, Req(TipoLicencia.Estudio, D(1, 28), D(2, 3)));
            liquidations.Cerrados.Add((1, Anio));

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => service.AprobarAsync(dto.Id, 1));
            Assert.Contains("liquidado", ex.Message);
            Assert.Equal(EstadoLicencia.Pendiente, licencias.Items[0].Estado);

            // Rechazar sí se puede, y un rango que no toca meses liquidados se aprueba.
            var otra = await service.SolicitarAsync(7, 1, Req(TipoLicencia.Estudio, D(5, 4), D(5, 5)));
            await service.AprobarAsync(otra.Id, 1);
            await service.RechazarAsync(dto.Id, 1, "Mes cerrado");
        }

        [Fact]
        public async Task UnAdminNoPuedeResolverLicenciasDeOtraEmpresa()
        {
            var (service, licencias, _) = Build();
            var dto = await service.SolicitarAsync(7, 1, Req(TipoLicencia.Estudio, D(3, 10), D(3, 11)));

            await Assert.ThrowsAsync<EntityNotFoundException>(() => service.AprobarAsync(dto.Id, 2));
            await Assert.ThrowsAsync<EntityNotFoundException>(() => service.RechazarAsync(dto.Id, 2, "no"));
            Assert.Equal(EstadoLicencia.Pendiente, licencias.Items[0].Estado);
        }

        [Fact]
        public async Task UnEmpleadoNoPuedeCancelarLaLicenciaDeOtro()
        {
            var (service, licencias, _) = Build();
            var dto = await service.SolicitarAsync(7, 1, Req(TipoLicencia.Estudio, D(3, 10), D(3, 11)));

            await Assert.ThrowsAsync<EntityNotFoundException>(() => service.CancelarAsync(dto.Id, 8));
            Assert.Equal(EstadoLicencia.Pendiente, licencias.Items[0].Estado);
        }

        [Fact]
        public async Task NoSePuedeSolicitarNiConsultarElSaldoDeUnEmpleadoDeOtraEmpresa()
        {
            var (service, _, _) = Build();

            // El empleado 8 es de la empresa 2: con el token de la empresa 1 no existe.
            await Assert.ThrowsAsync<EntityNotFoundException>(() => service.SolicitarAsync(8, 1, Req(TipoLicencia.Estudio, D(3, 10), D(3, 11))));
            await Assert.ThrowsAsync<EntityNotFoundException>(() => service.GetSaldoAsync(8, 1, Anio));
        }

        [Fact]
        public async Task ElAdminListaPorEstadoYEmpleadoSoloDeSuEmpresa()
        {
            var (service, licencias, _) = Build();
            await service.SolicitarAsync(7, 1, Req(TipoLicencia.Estudio, D(3, 10), D(3, 11)));
            licencias.Items.Add(new Licencia { Id = 99, IdCompany = 2, IdUser = 8, Estado = EstadoLicencia.Pendiente, Desde = D(3, 1), Hasta = D(3, 2) });

            Assert.Single(await service.GetByCompanyAsync(1, EstadoLicencia.Pendiente, null));
            Assert.Empty(await service.GetByCompanyAsync(1, EstadoLicencia.Aprobada, null));
            Assert.Empty(await service.GetByCompanyAsync(1, null, 8));
            Assert.Single(await service.GetMisAsync(7, 1));
        }

        [Fact]
        public async Task VacacionesQueCruzanDeAnioValidanElSaldoDelAnioSiguiente()
        {
            var c = BuildCtx(); // 21 días por año
            // 18 días ya pedidos en febrero del año que viene: quedan 3.
            await c.Service.SolicitarAsync(7, 1, Req(TipoLicencia.Vacaciones, new DateTime(Anio + 1, 2, 1), new DateTime(Anio + 1, 2, 18)));

            // 28/12 al 05/01: 4 días de este año (alcanza) y 5 del que viene (no alcanza).
            var ex = await Assert.ThrowsAsync<OperationNotAllowedException>(() =>
                c.Service.SolicitarAsync(7, 1, Req(TipoLicencia.Vacaciones, new DateTime(Anio, 12, 28), new DateTime(Anio + 1, 1, 5))));
            Assert.Contains((Anio + 1).ToString(), ex.Message);
            Assert.Single(c.Licencias.Items);
        }

        [Fact]
        public async Task NoSePuedeSolicitarNiAprobarUnaLicenciaSiHayJornadasEnEsasFechas()
        {
            var c = BuildCtx();
            c.Workdays.Items.Add(new Workday { Id = "a", IdUser = 7, IdCompany = 1, DateEntry = D(3, 11), Estado = StatusDay.Pendiente });
            c.Workdays.Items.Add(new Workday { Id = "b", IdUser = 7, IdCompany = 1, DateEntry = D(3, 12), Estado = StatusDay.Desaprobada });

            // La del 11 bloquea (para cualquier tipo de licencia); la desaprobada del 12 no.
            var ex = await Assert.ThrowsAsync<OperationNotAllowedException>(() => c.Service.SolicitarAsync(7, 1, Req(TipoLicencia.Otra, D(3, 10), D(3, 12))));
            Assert.Contains("11/03", ex.Message);
            var libre = await c.Service.SolicitarAsync(7, 1, Req(TipoLicencia.Otra, D(3, 12), D(3, 13)));

            // Si la jornada se carga después de la solicitud, aprobar también falla.
            c.Workdays.Items.Add(new Workday { Id = "c", IdUser = 7, IdCompany = 1, DateEntry = D(3, 13), Estado = StatusDay.Aprobada });
            await Assert.ThrowsAsync<OperationNotAllowedException>(() => c.Service.AprobarAsync(libre.Id, 1));
            Assert.Equal(EstadoLicencia.Pendiente, c.Licencias.Items[0].Estado);
        }

        [Fact]
        public async Task AprobarUnaLicenciaPagaSinCargoFalla()
        {
            var c = BuildCtx(conCargo: false);
            var dto = await c.Service.SolicitarAsync(7, 1, Req(TipoLicencia.Estudio, D(3, 10), D(3, 11)));

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => c.Service.AprobarAsync(dto.Id, 1));
            Assert.Contains("cargo", ex.Message);
            Assert.Equal(EstadoLicencia.Pendiente, c.Licencias.Items[0].Estado);

            // "Otra" no se paga: no necesita cargo.
            var otra = await c.Service.SolicitarAsync(7, 1, Req(TipoLicencia.Otra, D(4, 10), D(4, 11)));
            await c.Service.AprobarAsync(otra.Id, 1);
            Assert.Equal(0m, c.Licencias.Items[1].ValorDiarioAplicado);
        }

        [Fact]
        public async Task ElValorDiarioSeCongelaAlAprobarYElReciboUsaEseValor()
        {
            var c = BuildCtx();
            var dto = await c.Service.SolicitarAsync(7, 1, Req(TipoLicencia.Estudio, D(3, 10), D(3, 11)));
            Assert.Equal(0m, c.Licencias.Items[0].ValorDiarioAplicado);   // pendiente: todavía no se fija

            await c.Service.AprobarAsync(dto.Id, 1);
            Assert.Equal(8000m, c.Licencias.Items[0].ValorDiarioAplicado);  // 8 h x $1000

            // El cargo sube después de aprobar: el recibo sigue con el valor congelado.
            c.Cargo!.ValorHora = 5000m;
            var r = LiquidationEngine.Calcular(Array.Empty<Workday>(), new User { Id = 7 }, new Company { Id = 1, HorasOrdinariasDia = 8 },
                ConceptoDefaults.For(1), new DateTime(Anio, 3, 31), c.Licencias.Items);
            var linea = Assert.Single(r.Lineas, l => l.Codigo == 160);
            Assert.Equal(2m, linea.Cantidad);
            Assert.Equal(8000m, linea.Base);
            Assert.Equal(16000m, linea.Importe);
        }

        [Fact]
        public void ElTipoDeLicenciaTieneQueSerUnValorDelEnum()
        {
            var prop = typeof(LicenciaRequest).GetProperty(nameof(LicenciaRequest.Tipo))!;
            var atributo = (System.ComponentModel.DataAnnotations.EnumDataTypeAttribute)Attribute.GetCustomAttribute(prop, typeof(System.ComponentModel.DataAnnotations.EnumDataTypeAttribute))!;
            Assert.True(atributo.IsValid(TipoLicencia.Estudio));
            Assert.False(atributo.IsValid((TipoLicencia)99));
        }
    }

    public class LicenciasEnElMotorTests
    {
        private static readonly Company Empresa = new() { Id = 1, HorasOrdinariasDia = 8 };
        private static readonly User Empleado = new() { Id = 7, FechaIngreso = new DateTime(2020, 1, 1) };

        private static Licencia Lic(TipoLicencia tipo, DateTime desde, DateTime hasta) =>
            new() { Tipo = tipo, Desde = desde, Hasta = hasta, Estado = EstadoLicencia.Aprobada, ValorDiarioAplicado = 8000m };

        [Fact]
        public void UnaLicenciaQueCruzaDeMesPagaSoloLosDiasDelMesLiquidado()
        {
            var licencia = Lic(TipoLicencia.Vacaciones, new DateTime(2026, 10, 28), new DateTime(2026, 11, 4));

            var octubre = LiquidationEngine.Calcular(Array.Empty<Workday>(), Empleado, Empresa, ConceptoDefaults.For(1), new DateTime(2026, 10, 31), new[] { licencia });
            var noviembre = LiquidationEngine.Calcular(Array.Empty<Workday>(), Empleado, Empresa, ConceptoDefaults.For(1), new DateTime(2026, 11, 30), new[] { licencia });

            var lineaOct = Assert.Single(octubre.Lineas, l => l.Codigo == 140);
            var lineaNov = Assert.Single(noviembre.Lineas, l => l.Codigo == 140);
            Assert.Equal(4m, lineaOct.Cantidad);     // 28, 29, 30 y 31 de octubre
            Assert.Equal(4m, lineaNov.Cantidad);     // 1 al 4 de noviembre
            Assert.Equal(8000m, lineaOct.Base);      // 8 h x $1000
            Assert.Equal(32000m, lineaOct.Importe);
            Assert.Equal(TipoConcepto.Remunerativo, lineaOct.Tipo);
        }

        [Fact]
        public void LaLicenciaPagaEntraEnElBrutoEnLaAntiguedadYEnLosDescuentos()
        {
            // 6 años de antigüedad (1% por año = 6%) sobre 4 días x 8000.
            var licencia = Lic(TipoLicencia.Enfermedad, new DateTime(2026, 11, 2), new DateTime(2026, 11, 5));

            var r = LiquidationEngine.Calcular(Array.Empty<Workday>(), Empleado, Empresa, ConceptoDefaults.For(1), new DateTime(2026, 11, 30), new[] { licencia });

            Assert.Contains(r.Lineas, l => l.Codigo == 150 && l.Importe == 32000m);
            Assert.Contains(r.Lineas, l => l.Codigo == 130 && l.Importe == 1920m);   // 6% de 32000
            Assert.Equal(33920m, r.Bruto);
            Assert.Equal(Math.Round(33920m * 0.17m, 2), r.TotalDescuentos);
            Assert.Equal(r.Bruto - r.TotalDescuentos, r.Neto);
        }

        [Fact]
        public void OtraLicenciaNoSePagaYUnConceptoInactivoTampoco()
        {
            var otra = Lic(TipoLicencia.Otra, new DateTime(2026, 11, 2), new DateTime(2026, 11, 5));
            var estudio = Lic(TipoLicencia.Estudio, new DateTime(2026, 11, 9), new DateTime(2026, 11, 10));
            var conceptos = ConceptoDefaults.For(1);
            conceptos.Single(c => c.Codigo == 160).IsActive = false;

            var r = LiquidationEngine.Calcular(Array.Empty<Workday>(), Empleado, Empresa, conceptos, new DateTime(2026, 11, 30), new[] { otra, estudio });

            Assert.DoesNotContain(r.Lineas, l => l.Codigo >= 140 && l.Codigo <= 160);
            Assert.Equal(0m, r.Bruto);
        }

        [Fact]
        public void LasLicenciasNoAprobadasNoSePagan()
        {
            var pendiente = Lic(TipoLicencia.Vacaciones, new DateTime(2026, 11, 2), new DateTime(2026, 11, 5));
            pendiente.Estado = EstadoLicencia.Pendiente;

            var r = LiquidationEngine.Calcular(Array.Empty<Workday>(), Empleado, Empresa, ConceptoDefaults.For(1), new DateTime(2026, 11, 30), new[] { pendiente });

            Assert.DoesNotContain(r.Lineas, l => l.Codigo == 140);
        }
    }

    public class EliminarEmpresaVaciaTests
    {
        [Fact]
        public async Task AlEliminarUnaEmpresaVaciaSeBorranSusConceptosPrecargados()
        {
            var companies = new FakeCompanyRepo();
            companies.Items.Add(new Company { Id = 1, Name = "A" });
            companies.Items.Add(new Company { Id = 2, Name = "B" });
            var conceptos = new FakeConceptoRepo();
            foreach (var c in ConceptoDefaults.For(1).Concat(ConceptoDefaults.For(2))) await conceptos.AddAsync(c);
            var service = new CompanyService(companies, new FakeRateHistoryRepo(), conceptos);

            await service.DeleteAsync(1);

            Assert.DoesNotContain(companies.Items, c => c.Id == 1);
            Assert.DoesNotContain(conceptos.Items, c => c.IdCompany == 1);
            Assert.Contains(conceptos.Items, c => c.IdCompany == 2);   // los de otra empresa no se tocan
        }
    }
}
