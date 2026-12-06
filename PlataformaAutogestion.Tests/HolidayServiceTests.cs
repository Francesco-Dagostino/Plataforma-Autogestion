using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using PlataformaAutogestion.Application.Services;
using PlataformaAutogestion.Domain.Entities;
using PlataformaAutogestion.Domain.Exceptions;
using PlataformaAutogestion.Infrastructure.Services;
using System.Net;
using Xunit;

namespace PlataformaAutogestion.Tests
{
    public class HolidayServiceTests
    {
        private class StubHandler : HttpMessageHandler
        {
            public List<string> Requested { get; } = new();
            public Func<HttpResponseMessage> Response { get; set; } = () => new HttpResponseMessage(HttpStatusCode.OK);

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requested.Add(request.RequestUri!.ToString());
                return Task.FromResult(Response());
            }
        }

        private static (HolidayService, StubHandler) Build(string json)
        {
            var handler = new StubHandler { Response = () => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) } };
            var client = new HttpClient(handler) { BaseAddress = new Uri("https://api.example.test/v1/feriados/") };
            return (new HolidayService(client, NullLogger<HolidayService>.Instance, new MemoryCache(new MemoryCacheOptions())), handler);
        }

        [Fact]
        public async Task PideElAnioComoSegmentoDeRutaYDescartaOtrosAnios()
        {
            // La API real ignora "?anio=" y devuelve el año en curso: se simula devolviendo 2026 al pedir 2025.
            var (service, handler) = Build("[{\"fecha\":\"2025-12-08\",\"tipo\":\"inamovible\",\"nombre\":\"A\"},{\"fecha\":\"2026-12-08\",\"tipo\":\"inamovible\",\"nombre\":\"B\"}]");

            var result = (await service.GetHolidaysStrictAsync(2025)).ToList();

            Assert.Equal("https://api.example.test/v1/feriados/2025", handler.Requested.Single());
            Assert.Single(result);
            Assert.Equal(2025, result[0].Date.Year);
        }

        [Fact]
        public async Task CacheaPorAnioPeroNoListasVaciasNiFallos()
        {
            var (service, handler) = Build("[{\"fecha\":\"2026-12-08\",\"tipo\":\"inamovible\",\"nombre\":\"B\"}]");
            await service.GetHolidaysStrictAsync(2026);
            await service.GetHolidaysStrictAsync(2026);
            Assert.Single(handler.Requested);

            // Año sin fechas en la respuesta: lista vacía, no se cachea (se vuelve a pedir).
            await service.GetHolidaysStrictAsync(2025);
            await service.GetHolidaysStrictAsync(2025);
            Assert.Equal(3, handler.Requested.Count);

            handler.Response = () => new HttpResponseMessage(HttpStatusCode.InternalServerError);
            await Assert.ThrowsAsync<OperationNotAllowedException>(() => service.GetHolidaysStrictAsync(2027));
        }

        [Fact]
        public async Task FinDeSemanaSePuedeCargarConLaApiCaida()
        {
            var companies = new FakeCompanyRepo();
            companies.Items.Add(new Company { Id = 1, Name = "A", DailyHoursLimit = 12 });
            var cargos = new FakeCargoRepo();
            cargos.Items.Add(new Cargo { Id = 1, IdCompany = 1, Nombre = "C", ValorHora = 1000 });
            var users = new FakeUserRepo();
            users.Items.Add(new User { Id = 7, Name = "E", IdCompany = 1, IdCargo = 1 });
            var workdays = new FakeWorkdayRepo();
            var service = new WorkdayService(workdays, companies, users, new FakeNotificationService(), cargos, new FakeHolidayService { Fail = true }, new FakeLicenciaRepo(), new FakeFichajeCodes(), new FakeTime(new DateTime(2026, 12, 1, 15, 0, 0, DateTimeKind.Utc)));

            await service.AddAsync(new PlataformaAutogestion.Application.Models.Request.WorkdayCreateRequest { HoursWorked = 4, DateEntry = new DateTime(2026, 11, 21), MotivoCorreccion = "Corrección de prueba" }, 7);

            Assert.Equal(2000m, workdays.Items[0].ValorHoraAplicado);
            Assert.True(workdays.Items[0].EsFeriado);
        }
    }
}
