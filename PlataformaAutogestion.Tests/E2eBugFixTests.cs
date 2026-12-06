using PlataformaAutogestion.Application.Models.Request;
using PlataformaAutogestion.Application.Models.Requests;
using PlataformaAutogestion.Application.Services;
using PlataformaAutogestion.Domain.Entities;
using PlataformaAutogestion.Domain.Exceptions;
using Xunit;
using static PlataformaAutogestion.Domain.Enums.QuestionState;

namespace PlataformaAutogestion.Tests
{
    // Bugs encontrados en las pruebas de punta a punta (Fase 8): cada test fija el arreglo.
    public class E2eBugFixTests
    {
        // ---- Una empresa no puede repetir el CUIT de otra.

        private static (CompanyService, FakeCompanyRepo) BuildCompanies()
        {
            var companies = new FakeCompanyRepo();
            companies.Items.Add(new Company { Id = 1, Name = "A", Cuit = 30711000001 });
            companies.Items.Add(new Company { Id = 2, Name = "B", Cuit = 30711000002 });
            return (new CompanyService(companies, new FakeRateHistoryRepo(), new FakeConceptoRepo()), companies);
        }

        [Fact]
        public async Task NoSePuedeCrearUnaEmpresaConElCuitDeOtra()
        {
            var (service, companies) = BuildCompanies();

            var ex = await Assert.ThrowsAsync<OperationNotAllowedException>(() =>
                service.CreateAsync(new CompanyCreateRequest { Name = "Clon", Cuit = 30711000001, DateHigh = new DateTime(2026, 12, 1) }));

            Assert.Contains("CUIT", ex.Message);
            Assert.Equal(2, companies.Items.Count);
            await service.CreateAsync(new CompanyCreateRequest { Name = "Nueva", Cuit = 30711000009, DateHigh = new DateTime(2026, 12, 1) });
            Assert.Equal(3, companies.Items.Count);
        }

        [Fact]
        public async Task NoSePuedeEditarUnaEmpresaHaciaElCuitDeOtraPeroSiConservarElPropio()
        {
            var (service, companies) = BuildCompanies();

            await Assert.ThrowsAsync<OperationNotAllowedException>(() =>
                service.UpdateAsync(2, new CompanyCreateRequest { Name = "B", Cuit = 30711000001, DateHigh = new DateTime(2026, 12, 1) }));
            await Assert.ThrowsAsync<OperationNotAllowedException>(() =>
                service.UpdateProfileAsync(2, new CompanyProfileRequest { Name = "B", Cuit = 30711000001 }));

            // Guardar sin cambiar el CUIT propio no es un conflicto.
            await service.UpdateAsync(2, new CompanyCreateRequest { Name = "B2", Cuit = 30711000002, DateHigh = new DateTime(2026, 12, 1) });
            await service.UpdateProfileAsync(2, new CompanyProfileRequest { Name = "B3", Cuit = 30711000002 });
            Assert.Equal("B3", companies.Items[1].Name);
        }

        [Fact]
        public async Task UnaEmpresaConCuitRepetidoDeDatosViejosSigueEditandoseSoloValidaSiElCuitCambia()
        {
            var companies = new FakeCompanyRepo();
            companies.Items.Add(new Company { Id = 1, Name = "A", Cuit = 30711000001 });
            companies.Items.Add(new Company { Id = 2, Name = "A bis", Cuit = 30711000001 }); // duplicado previo
            companies.Items.Add(new Company { Id = 3, Name = "C", Cuit = 30711000003 });
            var service = new CompanyService(companies, new FakeRateHistoryRepo(), new FakeConceptoRepo());

            // Cambiar solo el nombre conservando el CUIT funciona aunque otra empresa lo comparta.
            await service.UpdateAsync(1, new CompanyCreateRequest { Name = "A renombrada", Cuit = 30711000001, DateHigh = new DateTime(2026, 12, 1) });
            await service.UpdateProfileAsync(2, new CompanyProfileRequest { Name = "A bis renombrada", Cuit = 30711000001 });
            Assert.Equal("A renombrada", companies.Items[0].Name);
            Assert.Equal("A bis renombrada", companies.Items[1].Name);

            // Cambiar al CUIT de una tercera empresa falla.
            await Assert.ThrowsAsync<OperationNotAllowedException>(() =>
                service.UpdateAsync(1, new CompanyCreateRequest { Name = "A", Cuit = 30711000003, DateHigh = new DateTime(2026, 12, 1) }));
            await Assert.ThrowsAsync<OperationNotAllowedException>(() =>
                service.UpdateProfileAsync(2, new CompanyProfileRequest { Name = "A bis", Cuit = 30711000003 }));
            Assert.Equal(30711000001, companies.Items[0].Cuit);
        }

        // ---- Carga manual: horas mínimas y sin días futuros.

        private static (WorkdayService, FakeWorkdayRepo) BuildWorkdays()
        {
            var companies = new FakeCompanyRepo();
            companies.Items.Add(new Company { Id = 1, Name = "A", DailyHoursLimit = 12 });
            var cargos = new FakeCargoRepo();
            cargos.Items.Add(new Cargo { Id = 1, IdCompany = 1, Nombre = "C", ValorHora = 1000 });
            var users = new FakeUserRepo();
            users.Items.Add(new User { Id = 7, Name = "E", IdCompany = 1, IdCargo = 1, role = Roles.Empleado });
            var workdays = new FakeWorkdayRepo();
            // Hoy es el martes 24/11/2026 a las 22:30 en Argentina (01:30 UTC del miércoles 25).
            var time = new FakeTime(new DateTime(2026, 11, 25, 1, 30, 0, DateTimeKind.Utc));
            return (new WorkdayService(workdays, companies, users, new FakeNotificationService(), cargos, new FakeHolidayService(), new FakeLicenciaRepo(), new FakeFichajeCodes(), time), workdays);
        }

        private static WorkdayCreateRequest Req(decimal hours, DateTime date) =>
            new() { HoursWorked = hours, DateEntry = date, MotivoCorreccion = "Corrección de prueba" };

        [Theory]
        [InlineData("0")]
        [InlineData("0.25")]
        [InlineData("-1")]
        public async Task NoSePuedeCargarUnaJornadaManualDeMenosDeMediaHora(string horas)
        {
            var (service, workdays) = BuildWorkdays();
            await Assert.ThrowsAsync<OperationNotAllowedException>(() => service.AddAsync(Req(decimal.Parse(horas, System.Globalization.CultureInfo.InvariantCulture), new DateTime(2026, 11, 24)), 7));
            Assert.Empty(workdays.Items);

            await service.AddAsync(Req(0.5m, new DateTime(2026, 11, 24)), 7);
            Assert.Single(workdays.Items);
        }

        [Fact]
        public async Task NoSePuedenCargarNiEditarHorasDeUnDiaFuturoSegunLaHoraDeArgentina()
        {
            var (service, workdays) = BuildWorkdays();

            // Mañana (25/11) todavía no llegó aunque en UTC ya sea el 25.
            await Assert.ThrowsAsync<OperationNotAllowedException>(() => service.AddAsync(Req(8, new DateTime(2026, 11, 25, 3, 0, 0, DateTimeKind.Utc)), 7));
            await Assert.ThrowsAsync<OperationNotAllowedException>(() => service.AddAsync(Req(8, new DateTime(2031, 1, 26)), 7));
            Assert.Empty(workdays.Items);

            // Hoy (24/11 en Argentina, 03:00 UTC) sí.
            var dto = await service.AddAsync(Req(8, new DateTime(2026, 11, 24, 3, 0, 0, DateTimeKind.Utc)), 7);
            await Assert.ThrowsAsync<OperationNotAllowedException>(() => service.UpdateAsync(dto.Id, Req(8, new DateTime(2026, 11, 26)), 7));
        }
    }
}
