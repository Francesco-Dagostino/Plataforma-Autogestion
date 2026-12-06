using PlataformaAutogestion.Application.Models.Request;
using PlataformaAutogestion.Application.Services;
using PlataformaAutogestion.Domain.Entities;
using PlataformaAutogestion.Domain.Enums;
using PlataformaAutogestion.Domain.Exceptions;
using Xunit;
using static PlataformaAutogestion.Domain.Enums.QuestionState;

namespace PlataformaAutogestion.Tests
{
    public class CargoServiceTests
    {
        private static (CargoService, FakeCargoRepo, FakeRateHistoryRepo) Build()
        {
            var cargos = new FakeCargoRepo();
            var history = new FakeRateHistoryRepo();
            return (new CargoService(cargos, history), cargos, history);
        }

        [Fact]
        public async Task EditarCargoDeOtraEmpresaEsForbidden()
        {
            var (service, cargos, _) = Build();
            cargos.Items.Add(new Cargo { Id = 5, IdCompany = 2, Nombre = "Ajeno", ValorHora = 100 });

            await Assert.ThrowsAsync<ForbiddenException>(() =>
                service.UpdateAsync(5, new CargoRequest { Nombre = "X", ValorHora = 10 }, companyId: 1, userId: 1, userName: "a"));
            await Assert.ThrowsAsync<ForbiddenException>(() => service.SetActiveAsync(5, false, 1));
        }

        [Fact]
        public async Task CrearCargoRegistraValoresIniciales()
        {
            var (service, _, history) = Build();
            await service.CreateAsync(new CargoRequest { Nombre = "Oficial", ValorHora = 1000 }, 1, 1, "admin");
            Assert.Equal(2, history.Items.Count);
            Assert.Contains(history.Items, h => h.RateType == "Feriado" && h.Value == 2000m);
        }

        [Fact]
        public async Task NoPermiteNombreDuplicadoNiBajaConEmpleados()
        {
            var (service, cargos, _) = Build();
            await service.CreateAsync(new CargoRequest { Nombre = "Oficial", ValorHora = 1000 }, 1, 1, "admin");
            await Assert.ThrowsAsync<OperationNotAllowedException>(() =>
                service.CreateAsync(new CargoRequest { Nombre = "oficial", ValorHora = 5 }, 1, 1, "admin"));

            cargos.ActiveUsers = _ => true;
            await Assert.ThrowsAsync<OperationNotAllowedException>(() => service.SetActiveAsync(cargos.Items[0].Id, false, 1));
        }
    }

    public class UserServiceTests
    {
        // CUIL con dígito verificador correcto.
        private const long ValidCuil = 20123456786L;

        private static (UserService, FakeUserRepo, FakeCargoRepo) Build()
        {
            var users = new FakeUserRepo();
            var companies = new FakeCompanyRepo();
            companies.Items.Add(new Company { Id = 1, Name = "A", IsActive = true });
            var cargos = new FakeCargoRepo();
            cargos.Items.Add(new Cargo { Id = 1, IdCompany = 1, Nombre = "Propio", ValorHora = 100, IsActive = true });
            cargos.Items.Add(new Cargo { Id = 2, IdCompany = 2, Nombre = "Ajeno", ValorHora = 100, IsActive = true });
            cargos.Items.Add(new Cargo { Id = 3, IdCompany = 1, Nombre = "Baja", ValorHora = 100, IsActive = false });
            var service = new UserService(users, companies, cargos, new FakeWorkdayRepo(), new FakeHolidayService());
            return (service, users, cargos);
        }

        private static UserCreateByAdminRequest Request(int idCargo, long cuil = ValidCuil, string user = "u1") => new()
        {
            Name = "N", Email = user + "@x.com", UserName = user, Password = "123456",
            Cuil = cuil, FechaIngreso = new DateTime(2025, 1, 1), IdCargo = idCargo
        };

        [Fact]
        public async Task CargoDeOtraEmpresaOInactivoSeRechaza()
        {
            var (service, _, _) = Build();
            await Assert.ThrowsAsync<OperationNotAllowedException>(() => service.AddByAdminAsync(Request(2), 1));
            await Assert.ThrowsAsync<OperationNotAllowedException>(() => service.AddByAdminAsync(Request(3), 1));
        }

        [Fact]
        public async Task CuilInvalidoOReplicadoSeRechaza()
        {
            var (service, users, _) = Build();
            await Assert.ThrowsAsync<OperationNotAllowedException>(() => service.AddByAdminAsync(Request(1, 20123456787L), 1));

            var ok = await service.AddByAdminAsync(Request(1), 1);
            Assert.Equal(1, ok.IdCargo);
            Assert.Single(users.Items);

            await Assert.ThrowsAsync<OperationNotAllowedException>(() => service.AddByAdminAsync(Request(1, ValidCuil, "u2"), 1));
        }

        [Fact]
        public async Task AsignarCargoCongelaJornadasSinValor()
        {
            var users = new FakeUserRepo();
            var companies = new FakeCompanyRepo();
            companies.Items.Add(new Company { Id = 1, Name = "A", IsActive = true });
            var cargos = new FakeCargoRepo();
            cargos.Items.Add(new Cargo { Id = 1, IdCompany = 1, Nombre = "C", ValorHora = 100, IsActive = true });
            users.Items.Add(new User { Id = 7, Name = "E", UserName = "e", Email = "e@x.com", IdCompany = 1, role = Roles.Empleado });
            var workdays = new FakeWorkdayRepo();
            workdays.Items.Add(new Workday { Id = "a", IdUser = 7, IdCompany = 1, DateEntry = new DateTime(2026, 11, 10), Estado = StatusDay.Aprobada, ValorHoraAplicado = 0 });
            workdays.Items.Add(new Workday { Id = "b", IdUser = 7, IdCompany = 1, DateEntry = new DateTime(2026, 11, 21), Estado = StatusDay.Aprobada, ValorHoraAplicado = 0 });
            var service = new UserService(users, companies, cargos, workdays, new FakeHolidayService());

            await service.UpdateEmployeeAsync(7, new UserUpdateByAdminRequest
            {
                Name = "E", Email = "e@x.com", UserName = "e", Cuil = ValidCuil, FechaIngreso = new DateTime(2025, 1, 1), IdCargo = 1
            }, 1);

            Assert.Equal(100m, workdays.Items[0].ValorHoraAplicado);
            Assert.Equal(200m, workdays.Items[1].ValorHoraAplicado); // sábado: el doble
            Assert.True(workdays.Items[1].EsFeriado);
        }
    }

    public class WorkdayServiceTests
    {
        private static (WorkdayService, FakeWorkdayRepo, FakeHolidayService, User) Build(Cargo? cargo, FakeLicenciaRepo? licencias = null)
        {
            var companies = new FakeCompanyRepo();
            companies.Items.Add(new Company { Id = 1, Name = "A", DailyHoursLimit = 12 });
            var cargos = new FakeCargoRepo();
            if (cargo != null) cargos.Items.Add(cargo);
            var users = new FakeUserRepo();
            var user = new User { Id = 7, Name = "E", IdCompany = 1, IdCargo = cargo?.Id, role = Roles.Empleado };
            users.Items.Add(user);
            var workdays = new FakeWorkdayRepo();
            var holidays = new FakeHolidayService();
            var service = new WorkdayService(workdays, companies, users, new FakeNotificationService(), cargos, holidays, licencias ?? new FakeLicenciaRepo(), new FakeFichajeCodes(), new FakeTime(new DateTime(2026, 12, 1, 15, 0, 0, DateTimeKind.Utc)));
            return (service, workdays, holidays, user);
        }

        private static WorkdayCreateRequest Req(DateTime date) => new() { HoursWorked = 8, DateEntry = date, MotivoCorreccion = "Me olvidé de fichar" };

        [Fact]
        public async Task CongelaValorNormalYDeFeriado()
        {
            var (service, workdays, holidays, _) = Build(new Cargo { Id = 1, IdCompany = 1, Nombre = "C", ValorHora = 1000, ValorHoraFeriado = 1700 });
            holidays.Holidays.Add(new DateTime(2026, 11, 23));

            await service.AddAsync(Req(new DateTime(2026, 11, 24)), 7); // martes
            await service.AddAsync(Req(new DateTime(2026, 11, 23)), 7); // feriado (lunes)
            await service.AddAsync(Req(new DateTime(2026, 11, 22)), 7); // domingo

            Assert.Equal(1000m, workdays.Items[0].ValorHoraAplicado);
            Assert.False(workdays.Items[0].EsFeriado);
            Assert.Equal(1700m, workdays.Items[1].ValorHoraAplicado);
            Assert.True(workdays.Items[1].EsFeriado);
            Assert.Equal(1700m, workdays.Items[2].ValorHoraAplicado);
        }

        [Fact]
        public async Task CambiarElCargoDespuesNoAlteraLoCongelado()
        {
            var cargo = new Cargo { Id = 1, IdCompany = 1, Nombre = "C", ValorHora = 1000 };
            var (service, workdays, _, _) = Build(cargo);
            await service.AddAsync(Req(new DateTime(2026, 11, 24)), 7);
            cargo.ValorHora = 5000;
            Assert.Equal(1000m, workdays.Items[0].ValorHoraAplicado);
        }

        [Fact]
        public async Task SinCargoNoSePuedeCargar()
        {
            var (service, workdays, _, _) = Build(null);
            await Assert.ThrowsAsync<OperationNotAllowedException>(() => service.AddAsync(Req(new DateTime(2026, 11, 24)), 7));
            Assert.Empty(workdays.Items);
        }

        [Fact]
        public async Task SiFallaLaApiDeFeriadosNoSeGuardaValorNormal()
        {
            var (service, workdays, holidays, _) = Build(new Cargo { Id = 1, IdCompany = 1, Nombre = "C", ValorHora = 1000 });
            holidays.Fail = true;
            await Assert.ThrowsAsync<OperationNotAllowedException>(() => service.AddAsync(Req(new DateTime(2026, 11, 24)), 7));
            Assert.Empty(workdays.Items);
        }

        [Fact]
        public async Task AprobarJornadaConValorCeroLaCongelaYSinCargoLoRechaza()
        {
            var (service, workdays, _, user) = Build(new Cargo { Id = 1, IdCompany = 1, Nombre = "C", ValorHora = 1000 });
            workdays.Items.Add(new Workday { Id = "w", IdUser = 7, IdCompany = 1, DateEntry = new DateTime(2026, 11, 24), Estado = StatusDay.Pendiente, ValorHoraAplicado = 0 });
            await service.ApproveAsync("w", 1);
            Assert.Equal(1000m, workdays.Items[0].ValorHoraAplicado);

            workdays.Items.Add(new Workday { Id = "x", IdUser = 7, IdCompany = 1, DateEntry = new DateTime(2026, 11, 25), Estado = StatusDay.Pendiente, ValorHoraAplicado = 0 });
            user.IdCargo = null;
            var ex = await Assert.ThrowsAsync<OperationNotAllowedException>(() => service.ApproveAsync("x", 1));
            Assert.Contains("E", ex.Message);
        }

        private static Licencia Lic(EstadoLicencia estado, DateTime desde, DateTime hasta) => new()
        {
            Id = 1, IdCompany = 1, IdUser = 7, Tipo = TipoLicencia.Estudio, Estado = estado, Desde = desde, Hasta = hasta, Dias = (hasta - desde).Days + 1
        };

        [Fact]
        public async Task NoSePuedeCargarUnaJornadaEnUnDiaConLicenciaPendienteOAprobada()
        {
            var licencias = new FakeLicenciaRepo();
            licencias.Items.Add(Lic(EstadoLicencia.Pendiente, new DateTime(2026, 11, 24), new DateTime(2026, 11, 25)));
            var (service, workdays, _, _) = Build(new Cargo { Id = 1, IdCompany = 1, Nombre = "C", ValorHora = 1000 }, licencias);

            // DateEntry llega como 00:00 de Argentina = 03:00 UTC: el día tiene que seguir siendo el 24.
            var ex = await Assert.ThrowsAsync<OperationNotAllowedException>(() => service.AddAsync(Req(new DateTime(2026, 11, 24, 3, 0, 0, DateTimeKind.Utc)), 7));
            Assert.Contains("24/11/2026", ex.Message);
            Assert.Empty(workdays.Items);

            licencias.Items[0].Estado = EstadoLicencia.Aprobada;
            await Assert.ThrowsAsync<OperationNotAllowedException>(() => service.AddAsync(Req(new DateTime(2026, 11, 25)), 7));

            // Un día fuera de la licencia, o con la licencia rechazada, sí se puede.
            await service.AddAsync(Req(new DateTime(2026, 11, 26)), 7);
            licencias.Items[0].Estado = EstadoLicencia.Rechazada;
            await service.AddAsync(Req(new DateTime(2026, 11, 24)), 7);
        }

        [Fact]
        public async Task NoSePuedeEditarUnaJornadaHaciaUnDiaConLicencia()
        {
            var licencias = new FakeLicenciaRepo();
            var (service, workdays, _, _) = Build(new Cargo { Id = 1, IdCompany = 1, Nombre = "C", ValorHora = 1000 }, licencias);
            var dto = await service.AddAsync(Req(new DateTime(2026, 11, 24)), 7);
            licencias.Items.Add(Lic(EstadoLicencia.Aprobada, new DateTime(2026, 11, 30), new DateTime(2026, 11, 30)));

            await Assert.ThrowsAsync<OperationNotAllowedException>(() => service.UpdateAsync(dto.Id, Req(new DateTime(2026, 11, 30)), 7));
            Assert.Equal(new DateTime(2026, 11, 24), workdays.Items[0].DateEntry);
        }

        [Fact]
        public async Task NoSePuedeAprobarUnaJornadaSiDespuesSeAprobóUnaLicenciaEseDia()
        {
            var licencias = new FakeLicenciaRepo();
            var (service, workdays, _, _) = Build(new Cargo { Id = 1, IdCompany = 1, Nombre = "C", ValorHora = 1000 }, licencias);
            await service.AddAsync(Req(new DateTime(2026, 11, 24)), 7);
            // Pendiente: no bloquea aprobar la jornada (solo cuenta la licencia ya aprobada).
            licencias.Items.Add(Lic(EstadoLicencia.Aprobada, new DateTime(2026, 11, 24), new DateTime(2026, 11, 24)));

            await Assert.ThrowsAsync<OperationNotAllowedException>(() => service.ApproveAsync(workdays.Items[0].Id, 1));
            Assert.Equal(StatusDay.Pendiente, workdays.Items[0].Estado);

            licencias.Items[0].Estado = EstadoLicencia.Pendiente;
            await service.ApproveAsync(workdays.Items[0].Id, 1);
            Assert.Equal(StatusDay.Aprobada, workdays.Items[0].Estado);
        }
    }
}
