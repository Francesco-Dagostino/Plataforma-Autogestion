using PlataformaAutogestion.Application.Interfaces;
using PlataformaAutogestion.Application.Models;
using PlataformaAutogestion.Application.Models.Request;
using PlataformaAutogestion.Domain.Entities;
using PlataformaAutogestion.Domain.Exceptions;
using PlataformaAutogestion.Domain.Interfaces;

namespace PlataformaAutogestion.Application.Services
{
    public class CargoService : ICargoService
    {
        public const string RateTypeNormal = "Normal";
        public const string RateTypeHoliday = "Feriado";

        private readonly ICargoRepository _repository;
        private readonly IRateHistoryRepository _rateHistoryRepository;

        public CargoService(ICargoRepository repository, IRateHistoryRepository rateHistoryRepository)
        {
            _repository = repository;
            _rateHistoryRepository = rateHistoryRepository;
        }

        public async Task<List<CargoDTO>> GetAllByCompanyAsync(int companyId)
        {
            var cargos = await _repository.GetAllByCompanyAsync(companyId);
            return cargos.Select(CargoDTO.FromEntity).ToList();
        }

        public async Task<CargoDTO> CreateAsync(CargoRequest request, int companyId, int? userId, string? userName)
        {
            await EnsureUniqueNameAsync(companyId, request.Nombre, null);

            var cargo = new Cargo
            {
                IdCompany = companyId,
                Nombre = request.Nombre.Trim(),
                Categoria = Clean(request.Categoria),
                ValorHora = request.ValorHora,
                ValorHoraFeriado = request.ValorHoraFeriado,
                IsActive = true
            };

            await _repository.AddAsync(cargo);

            // Valor inicial: queda en el historial para saber desde cuándo rige.
            await RecordRateChangeAsync(cargo, RateTypeNormal, cargo.ValorHora, null, userId, userName);
            await RecordRateChangeAsync(cargo, RateTypeHoliday, HolidayPayRule.HolidayRate(cargo), null, userId, userName);

            return CargoDTO.FromEntity(cargo);
        }

        public async Task<CargoDTO> UpdateAsync(int id, CargoRequest request, int companyId, int? userId, string? userName)
        {
            var cargo = await GetOwnedAsync(id, companyId);

            await EnsureUniqueNameAsync(companyId, request.Nombre, id);

            var previousRate = cargo.ValorHora;
            var previousHoliday = HolidayPayRule.HolidayRate(cargo);

            cargo.Nombre = request.Nombre.Trim();
            cargo.Categoria = Clean(request.Categoria);
            cargo.ValorHora = request.ValorHora;
            cargo.ValorHoraFeriado = request.ValorHoraFeriado;

            await _repository.UpdateAsync(cargo);

            // Se registra el monto que realmente se paga (en feriados también cambia si se paga el doble).
            if (previousRate != cargo.ValorHora)
                await RecordRateChangeAsync(cargo, RateTypeNormal, cargo.ValorHora, previousRate, userId, userName);

            var currentHoliday = HolidayPayRule.HolidayRate(cargo);
            if (previousHoliday != currentHoliday)
                await RecordRateChangeAsync(cargo, RateTypeHoliday, currentHoliday, previousHoliday, userId, userName);

            return CargoDTO.FromEntity(cargo);
        }

        public async Task SetActiveAsync(int id, bool isActive, int companyId)
        {
            var cargo = await GetOwnedAsync(id, companyId);

            if (!isActive && await _repository.HasActiveUsersAsync(id))
                throw new OperationNotAllowedException("No se puede dar de baja un cargo que tiene empleados asignados. Reasignalos primero.");

            cargo.IsActive = isActive;
            await _repository.UpdateAsync(cargo);
        }

        private async Task<Cargo> GetOwnedAsync(int id, int companyId)
        {
            var cargo = await _repository.GetByIdAsync(id)
                ?? throw new EntityNotFoundException("Cargo", id);

            if (cargo.IdCompany != companyId)
                throw new ForbiddenException();

            return cargo;
        }

        private async Task EnsureUniqueNameAsync(int companyId, string nombre, int? excludeId)
        {
            var existing = await _repository.GetAllByCompanyAsync(companyId);
            if (existing.Any(c => c.Id != excludeId && string.Equals(c.Nombre, nombre.Trim(), StringComparison.OrdinalIgnoreCase)))
                throw new OperationNotAllowedException("Ya existe un cargo con ese nombre.");
        }

        private static string? Clean(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        private Task RecordRateChangeAsync(Cargo cargo, string rateType, decimal value, decimal? previous, int? userId, string? userName)
        {
            return _rateHistoryRepository.AddAsync(new RateHistory
            {
                IdCompany = cargo.IdCompany,
                IdCargo = cargo.Id,
                RateType = rateType,
                Value = value,
                PreviousValue = previous,
                ChangedAt = DateTime.UtcNow,
                IdUser = userId,
                UserName = userName
            });
        }
    }
}
