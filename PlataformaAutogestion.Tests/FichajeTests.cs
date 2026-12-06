using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using PlataformaAutogestion.Application.Models;
using PlataformaAutogestion.Application.Models.Request;
using PlataformaAutogestion.Application.Models.Requests;
using PlataformaAutogestion.Application.Services;
using PlataformaAutogestion.Domain.Entities;
using PlataformaAutogestion.Domain.Enums;
using PlataformaAutogestion.Domain.Exceptions;
using PlataformaAutogestion.Infrastructure.Services;
using Xunit;
using static PlataformaAutogestion.Domain.Enums.QuestionState;

namespace PlataformaAutogestion.Tests
{
    // Reloj manual para los tests de fichaje (los códigos TOTP dependen del tiempo).
    public class FakeTime : TimeProvider
    {
        public DateTimeOffset Now { get; set; }
        public FakeTime(DateTime utc) => Now = new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc));
        public override DateTimeOffset GetUtcNow() => Now;
        public void Advance(TimeSpan span) => Now += span;
    }

    public class FakeEnv : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "Tests";
        public string ContentRootPath { get; set; } = ".";
        public IFileProvider ContentRootFileProvider { get; set; } = null!;
    }

    // Repositorio donde otro pedido "ganó la carrera": el avance atómico del paso responde false.
    public class RacedUserRepo : FakeUserRepo, PlataformaAutogestion.Domain.Interfaces.IUserRepository
    {
        public bool PerderCarrera { get; set; }
        public new Task<bool> TryAvanzarPasoFichajeAsync(int userId, long paso) =>
            PerderCarrera ? Task.FromResult(false) : base.TryAvanzarPasoFichajeAsync(userId, paso);
    }

    public class FichajeTests : IDisposable
    {
        // Martes 24/11/2026 08:02 hora de Argentina (11:02 UTC).
        private static readonly DateTime Inicio = new(2026, 11, 24, 11, 2, 0, DateTimeKind.Utc);

        private readonly FakeTime _time = new(Inicio);
        private readonly FakeCompanyRepo _companies = new();
        private readonly FakeUserRepo _users = new();
        private readonly FakeWorkdayRepo _workdays = new();
        private readonly FakeLicenciaRepo _licencias = new();
        private readonly FakeHolidayService _holidays = new();
        private readonly FichajeCodeService _codes;
        private readonly WorkdayService _service;

        private static IConfiguration Config() => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Mfa:EncryptionKey"] = Convert.ToBase64String(Enumerable.Range(1, 32).Select(i => (byte)i).ToArray()),
            ["FrontendUrl"] = "https://app.test/"
        }).Build();

        public FichajeTests()
        {
            WorkdayService.ReiniciarIntentosFichaje();
            _companies.Items.Add(new Company { Id = 1, Name = "A", DailyHoursLimit = 12 });
            _companies.Items.Add(new Company { Id = 2, Name = "B", DailyHoursLimit = 12 });
            var cargos = new FakeCargoRepo();
            cargos.Items.Add(new Cargo { Id = 1, IdCompany = 1, Nombre = "C", ValorHora = 1000, ValorHoraFeriado = 1700 });
            _users.Items.Add(new User { Id = 7, Name = "Ema", IdCompany = 1, IdCargo = 1, role = Roles.Empleado });
            _users.Items.Add(new User { Id = 8, Name = "Beto", IdCompany = 1, IdCargo = 1, role = Roles.Empleado });
            _users.Items.Add(new User { Id = 9, Name = "Cata", IdCompany = 2, role = Roles.Empleado });

            var config = Config();
            _codes = new FichajeCodeService(_companies, new MfaSecretProtector(config), config, _time);
            _service = new WorkdayService(_workdays, _companies, _users, new FakeNotificationService(), cargos, _holidays, _licencias, _codes, _time);
        }

        public void Dispose() => WorkdayService.ReiniciarIntentosFichaje();

        // Pide el QR como el Admin y devuelve el código que lleva la URL.
        private async Task<string> CodigoAsync(int companyId = 1, FichajeCodeService? codes = null)
        {
            var qr = await (codes ?? _codes).GenerarQrAsync(companyId);
            return qr.Url.Split("t=")[1];
        }

        private async Task<FichajeResponseDTO> FicharAsync(int userId = 7, int companyId = 1, string? codigo = null) =>
            await _service.FicharAsync(new FicharRequest { IdCompany = companyId, Codigo = codigo ?? await CodigoAsync(companyId) }, userId);

        private void Advance(TimeSpan span) => _time.Advance(span);

        [Fact]
        public async Task ElQrTieneLaUrlDelFrontYVenceAlFinalDelPaso()
        {
            var qr = await _codes.GenerarQrAsync(1);

            Assert.StartsWith("https://app.test/fichar?c=1&t=", qr.Url);
            Assert.Matches(@"t=\d{6}$", qr.Url);
            Assert.True(qr.ExpiraEn > Inicio && qr.ExpiraEn <= Inicio.AddSeconds(30));
            Assert.Equal(DateTimeKind.Utc, qr.ExpiraEn.Kind);
            // El secreto se guardó cifrado y es el mismo en el próximo pedido.
            Assert.StartsWith("v1:", _companies.Items[0].FichajeSecret);
            Assert.Equal(qr.Url, (await _codes.GenerarQrAsync(1)).Url);
        }

        [Fact]
        public async Task LaPrimeraFichadaEsEntradaIncompletaConValorHoraCongelado()
        {
            var r = await FicharAsync();

            Assert.Equal("Entrada", r.Tipo);
            Assert.Equal(Inicio, r.Hora);
            var w = Assert.Single(_workdays.Items);
            Assert.Equal(StatusDay.Incompleta, w.Estado);
            Assert.Equal(OrigenJornada.Qr, w.Origen);
            Assert.Equal(Inicio, w.HoraEntrada);
            Assert.Null(w.HoraSalida);
            Assert.Equal(0m, w.HoursWorked);
            Assert.Equal(1000m, w.ValorHoraAplicado);
            Assert.False(w.EsFeriado);
            // El día es el de Argentina, con el mismo formato que la carga manual (medianoche argentina en UTC).
            Assert.Equal(new DateTime(2026, 11, 24, 3, 0, 0, DateTimeKind.Utc), w.DateEntry);
        }

        [Fact]
        public async Task LaEntradaDeUnFeriadoCongelaElValorDeFeriado()
        {
            _holidays.Holidays.Add(new DateTime(2026, 11, 24));
            await FicharAsync();

            var w = Assert.Single(_workdays.Items);
            Assert.Equal(1700m, w.ValorHoraAplicado);
            Assert.True(w.EsFeriado);
        }

        [Fact]
        public async Task LaSegundaFichadaEsSalidaConHorasRedondeadasYQuedaPendiente()
        {
            await FicharAsync();
            Advance(TimeSpan.FromHours(8) + TimeSpan.FromMinutes(20));

            var r = await FicharAsync();

            Assert.Equal("Salida", r.Tipo);
            Assert.Equal(8.33m, r.HoursWorked);
            var w = Assert.Single(_workdays.Items);
            Assert.Equal(StatusDay.Pendiente, w.Estado);
            Assert.Equal(8.33m, w.HoursWorked);
            Assert.Equal(Inicio.AddHours(8).AddMinutes(20), w.HoraSalida);
            Assert.Equal(OrigenJornada.Qr, w.Origen);
        }

        [Fact]
        public async Task UnTurnoQueCruzaLaMedianocheCierraLaMismaJornada()
        {
            _time.Now = new DateTimeOffset(2026, 11, 25, 1, 0, 0, TimeSpan.Zero); // 22:00 del 24/11 en Argentina
            await FicharAsync();
            Advance(TimeSpan.FromHours(8));

            var r = await FicharAsync();

            Assert.Equal("Salida", r.Tipo);
            var w = Assert.Single(_workdays.Items);
            Assert.Equal(8m, w.HoursWorked);
            Assert.Equal(new DateTime(2026, 11, 24, 3, 0, 0, DateTimeKind.Utc), w.DateEntry); // la jornada es del 24
            Assert.Equal(StatusDay.Pendiente, w.Estado);
        }

        [Fact]
        public async Task UnaJornadaAbiertaDeMasDe16HorasQuedaIncompletaYLaSiguienteFichadaAbreOtra()
        {
            await FicharAsync();
            Advance(TimeSpan.FromHours(20)); // 04:02 del 25/11 en Argentina

            var r = await FicharAsync();

            Assert.Equal("Entrada", r.Tipo);
            Assert.Equal(2, _workdays.Items.Count);
            var vieja = _workdays.Items[0];
            Assert.Equal(StatusDay.Incompleta, vieja.Estado);
            Assert.Null(vieja.HoraSalida);
            Assert.Equal(StatusDay.Incompleta, _workdays.Items[1].Estado);
            Assert.Equal(new DateTime(2026, 11, 25, 3, 0, 0, DateTimeKind.Utc), _workdays.Items[1].DateEntry);
        }

        [Fact]
        public async Task UnaIncompletaDelMismoDiaBloqueaUnaNuevaEntradaConUnMensajeClaro()
        {
            _time.Now = new DateTimeOffset(2026, 11, 24, 5, 0, 0, TimeSpan.Zero); // 02:00 en Argentina
            await FicharAsync();
            Advance(TimeSpan.FromHours(17)); // 19:00 del mismo día: pasaron más de 16 h

            var ex = await Assert.ThrowsAsync<OperationNotAllowedException>(() => FicharAsync());

            Assert.Contains("incompleta", ex.Message);
            Assert.Single(_workdays.Items);
        }

        [Fact]
        public async Task UnCodigoInvalidoSeRechazaYNoCreaNada()
        {
            await CodigoAsync(); // la empresa ya tiene secreto
            var ex = await Assert.ThrowsAsync<OperationNotAllowedException>(() => FicharAsync(codigo: "000000"));
            Assert.Contains("inválido", ex.Message);
            Assert.Empty(_workdays.Items);
        }

        [Fact]
        public async Task SiLaEmpresaNuncaPidioElQrNingunCodigoVale()
        {
            await Assert.ThrowsAsync<OperationNotAllowedException>(() => FicharAsync(codigo: "123456"));
            Assert.Empty(_workdays.Items);
        }

        [Fact]
        public async Task ElQrDeOtraEmpresaNoSirve()
        {
            var codigoDeB = await CodigoAsync(2);

            // Diciendo que es de la empresa B: el empleado es de la A.
            var ex = await Assert.ThrowsAsync<OperationNotAllowedException>(() => FicharAsync(7, companyId: 2, codigo: codigoDeB));
            Assert.Contains("otra empresa", ex.Message);

            // Diciendo que es de la A pero con el código de la B: no corresponde al secreto de la A.
            await CodigoAsync(1);
            await Assert.ThrowsAsync<OperationNotAllowedException>(() => FicharAsync(7, companyId: 1, codigo: codigoDeB));
            Assert.Empty(_workdays.Items);
        }

        [Fact]
        public async Task ElMismoPasoNoSePuedeUsarDosVecesConElMismoEmpleado()
        {
            var codigo = await CodigoAsync();
            await FicharAsync(codigo: codigo);

            var ex = await Assert.ThrowsAsync<OperationNotAllowedException>(() => FicharAsync(codigo: codigo));
            Assert.Contains("ya lo usaste", ex.Message);
            Assert.Single(_workdays.Items);
            Assert.Null(_workdays.Items[0].HoraSalida);

            // Otro empleado sí puede usar ese mismo QR en el mismo paso.
            await FicharAsync(8, codigo: codigo);
            Assert.Equal(2, _workdays.Items.Count);

            // Un código de un paso anterior al último usado tampoco vale.
            Advance(TimeSpan.FromMinutes(6));
            var siguiente = await CodigoAsync();
            Advance(TimeSpan.FromSeconds(30));
            await FicharAsync(codigo: await CodigoAsync()); // usa un paso más nuevo (salida)
            await Assert.ThrowsAsync<OperationNotAllowedException>(() => FicharAsync(codigo: siguiente));
        }

        [Fact]
        public async Task ElCodigoValeUnPasoAntesYUnPasoDespuesPeroNoDos()
        {
            var codigoAhora = await CodigoAsync();

            // Un paso después de generado (el QR se escaneó con retraso): vale.
            Advance(TimeSpan.FromSeconds(30));
            Assert.Equal(FichajeCodigoEstado.Valido, (await _codes.ValidarCodigoAsync(1, codigoAhora)).Estado);

            // Dos pasos después: ya no es válido (pasa a "vencido").
            Advance(TimeSpan.FromSeconds(30));
            Assert.Equal(FichajeCodigoEstado.Vencido, (await _codes.ValidarCodigoAsync(1, codigoAhora)).Estado);

            // Un paso antes (código generado por un reloj adelantado): vale.
            var config = Config();
            var relojAdelantado = new FakeTime(_time.Now.UtcDateTime.AddSeconds(30));
            var codesAdelantado = new FichajeCodeService(_companies, new MfaSecretProtector(config), config, relojAdelantado);
            Assert.Equal(FichajeCodigoEstado.Valido, (await _codes.ValidarCodigoAsync(1, await CodigoAsync(1, codesAdelantado))).Estado);

            // Dos pasos por delante: no vale, y tampoco es un QR vencido.
            relojAdelantado.Advance(TimeSpan.FromSeconds(30));
            Assert.Equal(FichajeCodigoEstado.Invalido, (await _codes.ValidarCodigoAsync(1, await CodigoAsync(1, codesAdelantado))).Estado);
        }

        [Fact]
        public async Task UnDobleEscaneoNoCierraLaJornadaNiQuemaElPaso()
        {
            await FicharAsync();
            var paso = _users.Items[0].UltimoPasoFichaje;
            Advance(TimeSpan.FromSeconds(40));

            var ex = await Assert.ThrowsAsync<OperationNotAllowedException>(() => FicharAsync());

            Assert.Contains("Ya registraste tu entrada a las 08:02", ex.Message);
            var w = Assert.Single(_workdays.Items);
            Assert.Equal(StatusDay.Incompleta, w.Estado);
            Assert.Null(w.HoraSalida);
            Assert.Equal(paso, _users.Items[0].UltimoPasoFichaje);

            // Pasados los 5 minutos, la misma fichada sí es la salida.
            Advance(TimeSpan.FromMinutes(5));
            Assert.Equal("Salida", (await FicharAsync()).Tipo);
        }

        [Fact]
        public async Task ElQrDevuelveLosSegundosRestantesSegunElRelojDelServidor()
        {
            Assert.Equal(30, (await _codes.GenerarQrAsync(1)).SegundosRestantes);
            Advance(TimeSpan.FromSeconds(12));
            var qr = await _codes.GenerarQrAsync(1);
            Assert.Equal(18, qr.SegundosRestantes);
            Assert.Equal(_time.Now.UtcDateTime.AddSeconds(18), qr.ExpiraEn);
        }

        [Fact]
        public async Task UnCodigoVencidoSeDistingueDelInvalidoYNoCuentaParaElBloqueo()
        {
            var viejo = await CodigoAsync();
            Advance(TimeSpan.FromMinutes(5));

            Assert.Equal(FichajeCodigoEstado.Vencido, (await _codes.ValidarCodigoAsync(1, viejo)).Estado);
            Assert.Equal(FichajeCodigoEstado.Invalido, (await _codes.ValidarCodigoAsync(1, "000000")).Estado);
            Assert.Equal(FichajeCodigoEstado.Valido, (await _codes.ValidarCodigoAsync(1, await CodigoAsync())).Estado);

            // Cinco QR vencidos seguidos no bloquean: después un QR bueno ficha.
            for (var i = 0; i < 5; i++)
            {
                var ex = await Assert.ThrowsAsync<OperationNotAllowedException>(() => FicharAsync(codigo: viejo));
                Assert.Contains("venció", ex.Message);
            }
            Assert.Equal("Entrada", (await FicharAsync()).Tipo);
        }

        [Fact]
        public async Task SinFrontendUrlPublicaElQrResponde400PeroEnDevelopmentAnda()
        {
            IConfiguration Con(string? url) => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Mfa:EncryptionKey"] = Convert.ToBase64String(Enumerable.Range(1, 32).Select(i => (byte)i).ToArray()),
                ["FrontendUrl"] = url
            }).Build();
            FichajeCodeService Svc(string? url, IHostEnvironment? env = null) => new(_companies, new MfaSecretProtector(Con(url)), Con(url), _time, env);

            foreach (var url in new string?[] { null, "", "http://localhost:5173", "https://localhost:5173", "http://127.0.0.1:5173", "http://app.test", "no-es-una-url" })
            {
                var ex = await Assert.ThrowsAsync<OperationNotAllowedException>(() => Svc(url).GenerarQrAsync(1));
                Assert.Contains("FrontendUrl", ex.Message);
            }

            // En Development se acepta la URL local de appsettings.Development.json, pero sigue sin haber valor por defecto.
            var dev = new FakeEnv();
            Assert.StartsWith("http://localhost:5173/fichar?c=1&t=", (await Svc("http://localhost:5173", dev).GenerarQrAsync(1)).Url);
            await Assert.ThrowsAsync<OperationNotAllowedException>(() => Svc(null, dev).GenerarQrAsync(1));
        }

        [Fact]
        public async Task SiOtroPedidoGanaLaCarreraDelPasoNoSeCreaNiSeCierraNada()
        {
            var users = new RacedUserRepo();
            users.Items.Add(new User { Id = 7, Name = "Ema", IdCompany = 1, IdCargo = 1, role = Roles.Empleado });
            var cargos = new FakeCargoRepo();
            cargos.Items.Add(new Cargo { Id = 1, IdCompany = 1, Nombre = "C", ValorHora = 1000 });
            var service = new WorkdayService(_workdays, _companies, users, new FakeNotificationService(), cargos, _holidays, _licencias, _codes, _time);
            Task<FichajeResponseDTO> Fichar() => service.FicharAsync(new FicharRequest { IdCompany = 1, Codigo = CodigoAsync().Result }, 7);

            // Entrada: pierde la carrera, no se crea la jornada.
            users.PerderCarrera = true;
            var ex = await Assert.ThrowsAsync<OperationNotAllowedException>(Fichar);
            Assert.Contains("Ese QR ya lo usaste", ex.Message);
            Assert.Empty(_workdays.Items);

            // Salida: la jornada sigue Incompleta y sin HoraSalida.
            users.PerderCarrera = false;
            Assert.Equal("Entrada", (await Fichar()).Tipo);
            Advance(TimeSpan.FromHours(8));
            users.PerderCarrera = true;
            ex = await Assert.ThrowsAsync<OperationNotAllowedException>(Fichar);
            Assert.Contains("Ese QR ya lo usaste", ex.Message);
            var w = Assert.Single(_workdays.Items);
            Assert.Equal(StatusDay.Incompleta, w.Estado);
            Assert.Null(w.HoraSalida);
            Assert.Equal(0m, w.HoursWorked);
        }

        [Fact]
        public async Task ElAvanceDelPasoEsAtomicoYSoloUnoGana()
        {
            Assert.True(await _users.TryAvanzarPasoFichajeAsync(7, 100));
            Assert.False(await _users.TryAvanzarPasoFichajeAsync(7, 100));
            Assert.False(await _users.TryAvanzarPasoFichajeAsync(7, 99));
            Assert.True(await _users.TryAvanzarPasoFichajeAsync(7, 101));
        }

        [Fact]
        public async Task UnaIncompletaNoApareceEnPendientesNiEnElHistorial()
        {
            await FicharAsync();
            Assert.Empty(await _service.GetPendingByCompanyAsync(1));
            Assert.Empty(await _service.GetResolvedByCompanyAsync(1));
            Assert.Single(await _service.GetIncompleteByCompanyAsync(1));

            Advance(TimeSpan.FromHours(8));
            await FicharAsync();
            Assert.Single(await _service.GetPendingByCompanyAsync(1));
            Assert.Empty(await _service.GetResolvedByCompanyAsync(1));
        }

        [Fact]
        public async Task CincoCodigosInvalidosBloqueanElFichajeUnRato()
        {
            await CodigoAsync();
            for (var i = 0; i < 5; i++)
                await Assert.ThrowsAsync<OperationNotAllowedException>(() => FicharAsync(codigo: "000000"));

            // Aun con un código bueno, queda bloqueado.
            var ex = await Assert.ThrowsAsync<OperationNotAllowedException>(() => FicharAsync());
            Assert.Contains("Demasiados", ex.Message);

            Advance(TimeSpan.FromMinutes(6));
            Assert.Equal("Entrada", (await FicharAsync()).Tipo);
        }

        [Fact]
        public async Task ConUnaLicenciaEseDiaNoSePuedeFicharYElQrNoSeQuema()
        {
            var dia = new DateTime(2026, 11, 24);
            _licencias.Items.Add(new Licencia { Id = 1, IdCompany = 1, IdUser = 7, Tipo = TipoLicencia.Estudio, Estado = EstadoLicencia.Aprobada, Desde = dia, Hasta = dia, Dias = 1 });
            var codigo = await CodigoAsync();

            var ex = await Assert.ThrowsAsync<OperationNotAllowedException>(() => FicharAsync(codigo: codigo));

            Assert.Contains("licencia", ex.Message);
            Assert.Empty(_workdays.Items);
            Assert.Null(_users.Items[0].UltimoPasoFichaje);

            // Con la licencia pendiente también (igual que la carga manual); rechazada, ya se puede.
            _licencias.Items[0].Estado = EstadoLicencia.Pendiente;
            await Assert.ThrowsAsync<OperationNotAllowedException>(() => FicharAsync(codigo: codigo));
            _licencias.Items[0].Estado = EstadoLicencia.Rechazada;
            Assert.Equal("Entrada", (await FicharAsync(codigo: codigo)).Tipo);
        }

        [Fact]
        public async Task UnDiaConJornadaManualNoAdmiteFichar()
        {
            _workdays.Items.Add(new Workday { Id = "m", IdUser = 7, IdCompany = 1, DateEntry = new DateTime(2026, 11, 24, 3, 0, 0, DateTimeKind.Utc), Estado = StatusDay.Pendiente, HoursWorked = 8 });
            var ex = await Assert.ThrowsAsync<OperationNotAllowedException>(() => FicharAsync());
            Assert.Contains("Ya registraste", ex.Message);
            Assert.Single(_workdays.Items);
        }

        private (WorkdayService, FakeWorkdayRepo) ManualService()
        {
            var workdays = new FakeWorkdayRepo();
            var cargos = new FakeCargoRepo();
            cargos.Items.Add(new Cargo { Id = 1, IdCompany = 1, Nombre = "C", ValorHora = 1000 });
            return (new WorkdayService(workdays, _companies, _users, new FakeNotificationService(), cargos, _holidays, _licencias, _codes, _time), workdays);
        }

        [Fact]
        public async Task LaCargaManualSinMotivoSeRechaza()
        {
            var (service, workdays) = ManualService();

            foreach (var motivo in new[] { "", "   ", "ab", new string('x', 251) })
                await Assert.ThrowsAsync<OperationNotAllowedException>(() => service.AddAsync(
                    new WorkdayCreateRequest { HoursWorked = 8, DateEntry = new DateTime(2026, 11, 24), MotivoCorreccion = motivo }, 7));
            Assert.Empty(workdays.Items);

            var dto = await service.AddAsync(new WorkdayCreateRequest { HoursWorked = 8, DateEntry = new DateTime(2026, 11, 24), MotivoCorreccion = "  Se cayó el fichador  " }, 7);
            Assert.Equal(OrigenJornada.Manual, dto.Origen);
            Assert.Equal("Se cayó el fichador", dto.MotivoCorreccion);
            Assert.Equal(StatusDay.Pendiente, workdays.Items[0].Estado);
            Assert.Null(workdays.Items[0].HoraEntrada);
        }

        [Fact]
        public async Task EditarUnaManualTambienExigeMotivoYUnaDeQrNoSeEdita()
        {
            var (service, workdays) = ManualService();
            var dto = await service.AddAsync(new WorkdayCreateRequest { HoursWorked = 8, DateEntry = new DateTime(2026, 11, 24), MotivoCorreccion = "Motivo" }, 7);

            await Assert.ThrowsAsync<OperationNotAllowedException>(() => service.UpdateAsync(dto.Id,
                new WorkdayCreateRequest { HoursWorked = 7, DateEntry = new DateTime(2026, 11, 24), MotivoCorreccion = "" }, 7));
            await service.UpdateAsync(dto.Id, new WorkdayCreateRequest { HoursWorked = 7, DateEntry = new DateTime(2026, 11, 24), MotivoCorreccion = "Otro motivo" }, 7);
            Assert.Equal("Otro motivo", workdays.Items[0].MotivoCorreccion);

            workdays.Items[0].Origen = OrigenJornada.Qr;
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.UpdateAsync(dto.Id,
                new WorkdayCreateRequest { HoursWorked = 5, DateEntry = new DateTime(2026, 11, 24), MotivoCorreccion = "Otro" }, 7));
        }

        [Fact]
        public async Task ElAdminNoPuedeAprobarUnaIncompletaPeroSiRechazarla()
        {
            await FicharAsync();
            var id = _workdays.Items[0].Id;

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.ApproveAsync(id, 1));
            Assert.Contains("incompleta", ex.Message);
            Assert.Equal(StatusDay.Incompleta, _workdays.Items[0].Estado);

            await _service.RejectAsync(id, 1, "No vino a trabajar");
            Assert.Equal(StatusDay.Desaprobada, _workdays.Items[0].Estado);
        }

        [Fact]
        public async Task LaSalidaPorQrQuedaPendienteYSePuedeAprobar()
        {
            await FicharAsync();
            Advance(TimeSpan.FromHours(8));
            await FicharAsync();

            await _service.ApproveAsync(_workdays.Items[0].Id, 1);

            Assert.Equal(StatusDay.Aprobada, _workdays.Items[0].Estado);
            Assert.Equal(8m, _workdays.Items[0].HoursWorked);
        }

        [Fact]
        public async Task ElEmpleadoCompletaUnaIncompletaConLaSalidaYUnMotivo()
        {
            await FicharAsync();
            var id = _workdays.Items[0].Id;
            Advance(TimeSpan.FromHours(10)); // 18:02 en Argentina

            // Sin motivo no se puede; con una hora inválida o futura tampoco; otro empleado no puede completarla.
            await Assert.ThrowsAsync<OperationNotAllowedException>(() => _service.CompletarAsync(id, new CompletarJornadaRequest { HoraSalida = "17:00", MotivoCorreccion = "" }, 7));
            await Assert.ThrowsAsync<OperationNotAllowedException>(() => _service.CompletarAsync(id, new CompletarJornadaRequest { HoraSalida = "25:99", MotivoCorreccion = "Olvido" }, 7));
            await Assert.ThrowsAsync<OperationNotAllowedException>(() => _service.CompletarAsync(id, new CompletarJornadaRequest { HoraSalida = "23:00", MotivoCorreccion = "Olvido" }, 7));
            await Assert.ThrowsAsync<ForbiddenException>(() => _service.CompletarAsync(id, new CompletarJornadaRequest { HoraSalida = "17:00", MotivoCorreccion = "Olvido" }, 8));

            var dto = await _service.CompletarAsync(id, new CompletarJornadaRequest { HoraSalida = "17:00", MotivoCorreccion = "  Olvidé fichar la salida " }, 7);

            Assert.Equal(StatusDay.Pendiente, dto.Estado);
            Assert.Equal(8.97m, dto.HoursWorked); // 08:02 a 17:00
            Assert.Equal(new DateTime(2026, 11, 24, 20, 0, 0, DateTimeKind.Utc), dto.HoraSalida);
            Assert.Equal("Olvidé fichar la salida", dto.MotivoCorreccion);
            Assert.Equal(OrigenJornada.Qr, dto.Origen);

            // Ya no es incompleta: no se puede completar de nuevo.
            await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CompletarAsync(id, new CompletarJornadaRequest { HoraSalida = "17:00", MotivoCorreccion = "Otra vez" }, 7));
        }

        [Fact]
        public async Task CompletarConUnaSalidaAlDiaSiguienteYElTopeDiarioDeLaEmpresa()
        {
            _time.Now = new DateTimeOffset(2026, 11, 25, 1, 0, 0, TimeSpan.Zero); // 22:00 del 24/11 en Argentina
            await FicharAsync();
            var id = _workdays.Items[0].Id;
            Advance(TimeSpan.FromHours(30));

            // 22:00 a 06:00 del día siguiente = 8 h.
            var dto = await _service.CompletarAsync(id, new CompletarJornadaRequest { HoraSalida = "06:00", MotivoCorreccion = "Olvido" }, 7);
            Assert.Equal(8m, dto.HoursWorked);

            // Una salida que da más que el tope de la empresa (12 h) se rechaza.
            _time.Now = new DateTimeOffset(2026, 11, 25, 1, 0, 0, TimeSpan.Zero);
            await FicharAsync(8);
            var id2 = _workdays.Items[1].Id;
            Advance(TimeSpan.FromHours(30));
            await Assert.ThrowsAsync<OperationNotAllowedException>(() => _service.CompletarAsync(id2, new CompletarJornadaRequest { HoraSalida = "15:00", MotivoCorreccion = "Olvido" }, 8));
        }

        [Fact]
        public async Task LasIncompletasSeListanParaElAdminSoloDeSuEmpresa()
        {
            await FicharAsync();
            var lista = await _service.GetIncompleteByCompanyAsync(1);
            Assert.Single(lista);
            Assert.Equal(OrigenJornada.Qr, lista[0].Origen);
            Assert.Empty(await _service.GetIncompleteByCompanyAsync(2));
        }

        // ---- Liquidación: las incompletas no se liquidan y no pasan desapercibidas.

        private static (LiquidationService, FakeWorkdayRepo) LiquidationBuild()
        {
            var companies = new FakeCompanyRepo();
            companies.Items.Add(new Company { Id = 1, Name = "A", HorasOrdinariasDia = 8, DailyHoursLimit = 12 });
            var users = new FakeUserRepo();
            users.Items.Add(new User { Id = 7, Name = "Ema", IdCompany = 1, FechaIngreso = new DateTime(2026, 6, 1) });
            var conceptos = new FakeConceptoRepo();
            foreach (var c in ConceptoDefaults.For(1)) conceptos.AddAsync(c).Wait();
            var workdays = new FakeWorkdayRepo();
            workdays.Items.Add(new Workday { Id = "ok", IdUser = 7, IdCompany = 1, HoursWorked = 8, ValorHoraAplicado = 1000m, DateEntry = new DateTime(2026, 10, 5), Estado = StatusDay.Aprobada });
            workdays.Items.Add(new Workday { Id = "inc", IdUser = 7, IdCompany = 1, DateEntry = new DateTime(2026, 10, 6), Estado = StatusDay.Incompleta, Origen = OrigenJornada.Qr, HoraEntrada = new DateTime(2026, 10, 6, 11, 0, 0, DateTimeKind.Utc) });
            return (new LiquidationService(new FakeLiquidationRepo(), workdays, companies, users, conceptos, new FakeLicenciaRepo()), workdays);
        }

        private static LiquidationRequest Cierre() => new()
        {
            Month = 10, Year = 2026, FechaPago = new DateTime(2026, 11, 4),
            FechaUltimoDeposito = new DateTime(2026, 10, 10), PeriodoUltimoDeposito = "2026-09"
        };

        [Fact]
        public async Task CerrarElMesConIncompletasSeFrenaConUnMensajeClaro()
        {
            var (service, _) = LiquidationBuild();

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => service.CerrarMesAsync(1, Cierre()));

            Assert.Contains("incompletas", ex.Message);
            Assert.Contains("Ema 06/10", ex.Message);
        }

        [Fact]
        public async Task CerrarElMesNoSeFrenaPorJornadasPendientesSoloAdviertelaSimulacion()
        {
            var (service, workdays) = LiquidationBuild();
            workdays.Items.RemoveAll(w => w.Id == "inc"); // sin incompletas: lo único que sobra son las pendientes
            workdays.Items.Add(new Workday { Id = "pend", IdUser = 7, IdCompany = 1, HoursWorked = 8, ValorHoraAplicado = 1000m, DateEntry = new DateTime(2026, 10, 7), Estado = StatusDay.Pendiente });

            var liquidation = await service.CerrarMesAsync(1, Cierre());

            var detail = Assert.Single(liquidation.detailLiquidations);
            Assert.Equal(8m, detail.TotalHours); // solo la aprobada; la pendiente queda afuera sin frenar el cierre
        }

        [Fact]
        public async Task SimularConJornadasPendientesAdviertePeroNoBloquea()
        {
            var (service, workdays) = LiquidationBuild();
            // El mes de octubre ya tiene una aprobada y una incompleta; se agrega una pendiente del mismo mes.
            workdays.Items.Add(new Workday { Id = "pend", IdUser = 7, IdCompany = 1, HoursWorked = 8, ValorHoraAplicado = 1000m, DateEntry = new DateTime(2026, 10, 7), Estado = StatusDay.Pendiente });

            var simulacion = await service.SimularLiquidacionResumenAsync(1, new LiquidationRequest { Month = 10, Year = 2026 });

            Assert.Contains(simulacion.Advertencias, a => a.Contains("pendientes de aprobación") && a.Contains("Ema 07/10"));
            Assert.Equal(8m, simulacion.Detalles.Single().TotalHoras); // la pendiente no se liquida
        }

        [Fact]
        public async Task SimularConIncompletasAdvierteYLiquidaSoloLoAprobado()
        {
            var (service, _) = LiquidationBuild();

            var simulacion = await service.SimularLiquidacionResumenAsync(1, new LiquidationRequest { Month = 10, Year = 2026 });

            Assert.Contains(simulacion.Advertencias, a => a.Contains("incompletas") && a.Contains("Ema 06/10"));
            Assert.Equal(8m, simulacion.Detalles.Single().TotalHoras);
        }
    }
}
