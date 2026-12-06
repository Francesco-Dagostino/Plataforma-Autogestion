using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using PlataformaAutogestion.Application.DTOs;
using PlataformaAutogestion.Application.Interfaces;
using PlataformaAutogestion.Domain.Exceptions;

namespace PlataformaAutogestion.Infrastructure.Services
{
    public class HolidayService : IHolidayService
    {
        private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(12);

        private readonly HttpClient _httpClient;
        private readonly ILogger<HolidayService> _logger;
        private readonly IMemoryCache _cache;

        public HolidayService(HttpClient httpClient, ILogger<HolidayService> logger, IMemoryCache cache)
        {
            _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        }

        // Para consultas informativas: si la API falla devuelve una lista vacía.
        public async Task<IEnumerable<HolidayDTO>> GetHolidaysByYearAsync(int year)
        {
            try
            {
                return await GetHolidaysStrictAsync(year);
            }
            catch (OperationNotAllowedException)
            {
                return Enumerable.Empty<HolidayDTO>();
            }
        }

        // Para cálculos de pago: si la API falla lanza excepción en lugar de asumir "sin feriados".
        // Los años consultados con éxito se guardan en caché (los fallos no se cachean).
        public async Task<IEnumerable<HolidayDTO>> GetHolidaysStrictAsync(int year)
        {
            if (year < 2000 || year > 2100)
            {
                _logger.LogWarning("Se intentó consultar un año fuera de rango: {Year}", year);
                return Enumerable.Empty<HolidayDTO>();
            }

            if (_cache.TryGetValue(CacheKey(year), out List<HolidayDTO>? cached) && cached != null)
                return cached;

            try
            {
                // La BaseUrl termina en "/": el año va como segmento de la ruta (la API ignora "?anio=").
                var response = await _httpClient.GetAsync($"{year}");
                response.EnsureSuccessStatusCode();

                var json = await response.Content.ReadAsStringAsync();
                var holidays = JsonSerializer.Deserialize<IEnumerable<HolidayDTO>>(
                    json,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true })?.ToList()
                    ?? throw new JsonException("La API de feriados devolvió una respuesta vacía.");

                // Por seguridad se descartan fechas de otros años; las listas vacías no se cachean.
                holidays = holidays.Where(h => h.Date.Year == year).ToList();
                if (holidays.Count > 0)
                    _cache.Set(CacheKey(year), holidays, CacheDuration);
                return holidays;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
            {
                _logger.LogError(ex, "No se pudo consultar la API de feriados del año {Year}.", year);
                throw new OperationNotAllowedException("No se pudo verificar los feriados en este momento. Intentá de nuevo en unos minutos.");
            }
            catch (Exception ex)
            {
                _logger.LogCritical(ex, "Error crítico inesperado en HolidayService.");
                throw new OperationNotAllowedException("No se pudo verificar los feriados en este momento. Intentá de nuevo en unos minutos.");
            }
        }

        public async Task<bool> IsHolidayAsync(DateTime date)
        {
            var holidays = await GetHolidaysByYearAsync(date.Year);

            return holidays.Any(h => h.Date.Date == date.Date);
        }

        private static string CacheKey(int year) => $"holidays:{year}";
    }
}
