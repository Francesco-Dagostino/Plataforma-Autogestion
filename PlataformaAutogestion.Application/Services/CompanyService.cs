using PlataformaAutogestion.Application.Interfaces;
using PlataformaAutogestion.Application.Models;
using PlataformaAutogestion.Application.Models.Requests;
using PlataformaAutogestion.Domain.Entities;
using PlataformaAutogestion.Domain.Exceptions;
using PlataformaAutogestion.Domain.Interfaces;
using System;
using System.Collections.Generic;
using System.Text;

namespace PlataformaAutogestion.Application.Services
{
    public class CompanyService : ICompanyService
    {
        private const int MaxHistoryItems = 50;

        private readonly ICompanyRepository _repository;
        private readonly IRateHistoryRepository _rateHistoryRepository;
        private readonly IConceptoLiquidacionRepository _conceptoRepository;

        public CompanyService(ICompanyRepository repository, IRateHistoryRepository rateHistoryRepository, IConceptoLiquidacionRepository conceptoRepository)
        {
            _repository = repository;
            _rateHistoryRepository = rateHistoryRepository;
            _conceptoRepository = conceptoRepository;
        }

        // Dos empresas con el mismo CUIT serian la misma empresa cargada dos veces.
        private async Task EnsureCuitIsFreeAsync(long cuit, int? excludeId)
        {
            if (await _repository.CuitExistsAsync(cuit, excludeId))
                throw new OperationNotAllowedException("Ya existe una empresa con ese CUIT.");
        }

        public async Task<CompanyDTO> CreateAsync(CompanyCreateRequest dto)
        {
            await EnsureCuitIsFreeAsync(dto.Cuit, null);
            var company = new Company
            {
                Name = dto.Name,
                Cuit = dto.Cuit,
                DateHigh = dto.DateHigh,
                ParameterSystem = 0,
            };

            await _repository.AddAsync(company);

            // Cada empresa nueva arranca con los conceptos de liquidación precargados (editables por su admin).
            foreach (var concepto in ConceptoDefaults.For(company.Id))
                await _conceptoRepository.AddAsync(concepto);

            return CompanyDTO.FromEntity(company);
        }

        public async Task<List<CompanyDTO>> GetAllAsync()
        {
            var companies = await _repository.GetAllAsync();
            return companies.Select(c => CompanyDTO.FromEntity(c)).ToList();
        }

        public async Task<CompanyDTO> GetByIdAsync(int id)
        {
            var company = await _repository.GetByIdAsync(id);
            if (company == null)
                throw new EntityNotFoundException("Company", id);
            return CompanyDTO.FromEntity(company);
        }
        public async Task UpdateAsync(int id, CompanyCreateRequest dto)
        {
            var company = await _repository.GetByIdAsync(id);
            if (company == null)
                throw new EntityNotFoundException("Company", id);

            // Solo se valida si el CUIT cambia: una empresa que ya compartía CUIT con otra (datos viejos) puede seguir editándose.
            if (company.Cuit != dto.Cuit)
                await EnsureCuitIsFreeAsync(dto.Cuit, id);

            company.Name = dto.Name;
            company.Cuit = dto.Cuit;
            company.DateHigh = dto.DateHigh;

            await _repository.UpdateAsync(company);
        }

        public async Task SetActiveAsync(int id, bool isActive)
        {
            var company = await _repository.GetByIdAsync(id)
                ?? throw new EntityNotFoundException("Company", id);

            company.IsActive = isActive;
            // El permiso de consulta solo existe mientras la empresa permanece desactivada.
            company.HistoryAccessEnabled = false;
            await _repository.UpdateAsync(company);
        }

        public async Task SetHistoryAccessAsync(int id, bool enabled)
        {
            var company = await _repository.GetByIdAsync(id)
                ?? throw new EntityNotFoundException("Company", id);

            if (company.IsActive && enabled)
                throw new InvalidOperationException("Primero hay que desactivar la empresa para habilitar la consulta histórica.");

            company.HistoryAccessEnabled = enabled;
            await _repository.UpdateAsync(company);
        }

        public async Task UpdateProfileAsync(int id, CompanyProfileRequest dto)
        {
            var company = await _repository.GetByIdAsync(id)
                ?? throw new EntityNotFoundException("Company", id);

            if (company.Cuit != dto.Cuit)
                await EnsureCuitIsFreeAsync(dto.Cuit, id);

            company.Name = dto.Name;
            company.Cuit = dto.Cuit;
            company.Domicilio = Clean(dto.Domicilio);
            company.ActividadPrincipal = Clean(dto.ActividadPrincipal);
            company.ConvenioColectivo = Clean(dto.ConvenioColectivo);
            company.TipoEmpleador = Clean(dto.TipoEmpleador);
            company.LugarDePago = Clean(dto.LugarDePago);
            if (dto.HorasOrdinariasDia.HasValue)
            {
                if (dto.HorasOrdinariasDia.Value < 1 || dto.HorasOrdinariasDia.Value > 24)
                    throw new OperationNotAllowedException("Las horas ordinarias por día deben estar entre 1 y 24.");
                if (dto.HorasOrdinariasDia.Value > company.DailyHoursLimit)
                    throw new OperationNotAllowedException("Las horas ordinarias por día no pueden superar el tope diario de carga de la empresa.");
                // Solo se controla el valor de entrada: el máximo de 30 h extra/mes y 200/año (Decreto 484/00), el tope semanal
                // de 48 h y la regla del sábado después de las 13 h NO se validan (ver LiquidationEngine y el plan).
                company.HorasOrdinariasDia = dto.HorasOrdinariasDia.Value;
            }

            await _repository.UpdateAsync(company);
        }

        private static string? Clean(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        public async Task<List<RateHistoryDTO>> GetRateHistoryAsync(int companyId)
        {
            var items = await _rateHistoryRepository.GetLatestByCompanyAsync(companyId, MaxHistoryItems);
            return items.Select(RateHistoryDTO.FromEntity).ToList();
        }

        public async Task UpdateDailyLimitAsync(int id, CompanyDailyLimitRequest dto)
        {
            var company = await _repository.GetByIdAsync(id)
                ?? throw new EntityNotFoundException("Company", id);

            if (dto.DailyHoursLimit < company.HorasOrdinariasDia)
                throw new OperationNotAllowedException("El tope diario no puede ser menor que las horas ordinarias por día.");

            company.DailyHoursLimit = dto.DailyHoursLimit;

            await _repository.UpdateAsync(company);
        }

        public async Task DeleteAsync(int id)
        {
            var company = await _repository.GetByIdAsync(id);
            if (company == null)
                throw new EntityNotFoundException("Company", id);

            if (await _repository.HasRelatedDataAsync(id))
                throw new OperationNotAllowedException("No se puede eliminar una empresa que tiene usuarios o datos asociados.");

            // Una empresa vacía igual tiene sus conceptos precargados: se borran antes para no chocar con la FK.
            await _conceptoRepository.DeleteAllByCompanyAsync(id);
            await _repository.DeleteAsync(company);
        }
    }
}
