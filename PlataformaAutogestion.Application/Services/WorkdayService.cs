using PlataformaAutogestion.Application.Interfaces;
using PlataformaAutogestion.Application.Models;
using PlataformaAutogestion.Application.Models.Request;
using PlataformaAutogestion.Domain.Entities;
using PlataformaAutogestion.Domain.Enums;
using PlataformaAutogestion.Domain.Exceptions;
using PlataformaAutogestion.Domain.Interfaces;
using System;
using System.Collections.Generic;
using System.Text;
using static PlataformaAutogestion.Domain.Enums.QuestionState;

namespace PlataformaAutogestion.Application.Services
{
    public class WorkdayService : IWorkdayService
    {
        private readonly IWorkdayRepository _workdayRepository;
        private readonly ICompanyRepository _companyRepository;
        private readonly IUserRepository _userRepository;
        private readonly INotificationService _notificationService;
        private readonly ICargoRepository _cargoRepository;
        private readonly IHolidayService _holidayService;
        private readonly ILicenciaRepository _licenciaRepository;

        public WorkdayService(IWorkdayRepository workdayRepository, ICompanyRepository companyRepository, IUserRepository userRepository, INotificationService notificationService, ICargoRepository cargoRepository, IHolidayService holidayService, ILicenciaRepository licenciaRepository)
        {
            _licenciaRepository = licenciaRepository;
            _workdayRepository = workdayRepository;
            _companyRepository = companyRepository;
            _userRepository = userRepository;
            _notificationService = notificationService;
            _cargoRepository = cargoRepository;
            _holidayService = holidayService;
        }

        // Valor hora del cargo del empleado para esa fecha. Se guarda en la jornada y no se recalcula después.
        private async Task<(decimal Rate, bool EsFeriado)> FreezeRateAsync(User user, DateTime date)
        {
            var cargo = user.IdCargo.HasValue ? await _cargoRepository.GetByIdAsync(user.IdCargo.Value) : null;
            if (cargo == null)
                throw new OperationNotAllowedException("No tenés un cargo asignado. Pedile a tu administrador que te lo asigne para poder cargar horas.");

            // Fin de semana: se paga como feriado sin consultar la API (así se puede cargar aunque esté caída).
            var holidays = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday
                ? new HashSet<DateTime>()
                : await HolidayPayRule.LoadHolidaysAsync(_holidayService, new[] { date });
            return HolidayPayRule.HourlyRateFor(date, cargo, holidays);
        }

        // Un día con licencia pendiente o aprobada no admite jornada (se pagaría dos veces).
        private async Task EnsureNoLicenciaAsync(int userId, int companyId, DateTime date, bool soloAprobadas = false)
        {
            var dia = DateTime.SpecifyKind(date.Date, DateTimeKind.Utc);
            var pisadas = await _licenciaRepository.GetActivasQueSePisanAsync(userId, companyId, dia, dia);
            if (pisadas.Any(l => !soloAprobadas || l.Estado == EstadoLicencia.Aprobada))
                throw new OperationNotAllowedException($"El {date:dd/MM/yyyy} tiene una licencia {(soloAprobadas ? "aprobada" : "pendiente o aprobada")}: no se pueden cargar horas ese día.");
        }

        // Rechaza cargas que superan el tope diario configurado por la empresa.
        private static void EnsureWithinDailyLimit(decimal hours, Company company)
        {
            if (hours > company.DailyHoursLimit)
            {
                var limit = company.DailyHoursLimit.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');
                throw new OperationNotAllowedException($"Superás el tope de {limit} horas diarias que definió tu empresa.");
            }
        }

        // El aviso al Admin es secundario: si falla no debe invalidar una jornada ya guardada.
        private async Task TryNotifyAsync(Workday workday, string userName, bool edited)
        {
            try { await _notificationService.NotifyWorkdayLoadedAsync(workday, userName, edited); }
            catch { /* la jornada ya quedó registrada */ }
        }

        public async Task<List<WorkdayDTO>> GetByUserAsync(int userId)
        {
            var workdays = await _workdayRepository.GetByUserAsync(userId);
            return workdays.Select(WorkdayDTO.FromEntity).ToList();
        }

        public async Task<List<WorkdayDTO>> GetPendingByCompanyAsync(int companyId)
        {
            var workdays = await _workdayRepository.GetPendingByCompanyAsync(companyId);
            return workdays.Select(WorkdayDTO.FromEntity).ToList();
        }

        public async Task<List<WorkdayDTO>> GetResolvedByCompanyAsync(int companyId)
        {
            var workdays = await _workdayRepository.GetResolvedByCompanyAsync(companyId);
            return workdays.Select(WorkdayDTO.FromEntity).ToList();
        }

        public async Task<WorkdayDTO> AddAsync(WorkdayCreateRequest request, int userId)
        {
            var user = await _userRepository.GetByIdAsync(userId)
                ?? throw new EntityNotFoundException("User", userId);

            var idCompany = user.IdCompany
                ?? throw new OperationNotAllowedException("El usuario no tiene una empresa asociada, no puede registrar jornadas.");

            var company = await _companyRepository.GetByIdAsync(idCompany)
                ?? throw new EntityNotFoundException("Company", idCompany);

            EnsureWithinDailyLimit(request.HoursWorked, company);

            await EnsureNoDuplicateDayAsync(userId, request.DateEntry);
            await EnsureNoLicenciaAsync(userId, idCompany, request.DateEntry);

            var (valorHora, esFeriado) = await FreezeRateAsync(user, request.DateEntry);

            var workday = new Workday
            {
                Id = Guid.NewGuid().ToString(),
                HoursWorked = request.HoursWorked,
                DateEntry = request.DateEntry,
                DateApproval = null,
                Estado = StatusDay.Pendiente,
                IdUser = userId,
                IdCompany = idCompany,
                ValorHoraAplicado = valorHora,
                EsFeriado = esFeriado
            };

            await _workdayRepository.AddAsync(workday);
            await TryNotifyAsync(workday, user.Name, edited: false);
            return WorkdayDTO.FromEntity(workday);
        }

        private async Task EnsureNoDuplicateDayAsync(int userId, DateTime date, string? excludeId = null)
        {
            var userWorkdays = await _workdayRepository.GetByUserAsync(userId);
            if (userWorkdays.Any(w => w.Id != excludeId && w.DateEntry.Date == date.Date && w.Estado != StatusDay.Desaprobada))
                throw new OperationNotAllowedException("Ya registraste horas para ese día.");
        }

        public async Task<WorkdayDTO> UpdateAsync(string id, WorkdayCreateRequest request, int userId)
        {
            var workday = await _workdayRepository.GetByIdAsync(id)
                ?? throw new EntityNotFoundException("Workday", id);

            if (workday.IdUser != userId)
                throw new ForbiddenException();

            if (workday.Estado != StatusDay.Pendiente)
                throw new InvalidOperationException("Solo se pueden editar jornadas en estado Pendiente.");

            var company = await _companyRepository.GetByIdAsync(workday.IdCompany)
                ?? throw new EntityNotFoundException("Company", workday.IdCompany);

            EnsureWithinDailyLimit(request.HoursWorked, company);

            await EnsureNoDuplicateDayAsync(userId, request.DateEntry, id);
            await EnsureNoLicenciaAsync(userId, workday.IdCompany, request.DateEntry);

            var user = await _userRepository.GetByIdAsync(userId)
                ?? throw new EntityNotFoundException("User", userId);

            // Al editar (solo jornadas pendientes) se vuelve a fijar el valor hora y EsFeriado con el cargo actual y la fecha nueva.
            var (valorHora, esFeriado) = await FreezeRateAsync(user, request.DateEntry);

            workday.HoursWorked = request.HoursWorked;
            workday.DateEntry = request.DateEntry;
            workday.ValorHoraAplicado = valorHora;
            workday.EsFeriado = esFeriado;

            await _workdayRepository.UpdateAsync(workday);

            await TryNotifyAsync(workday, user.Name, edited: true);
            return WorkdayDTO.FromEntity(workday);
        }

        public async Task ApproveAsync(string id, int companyId)
        {
            var workday = await _workdayRepository.GetByIdAsync(id)
                ?? throw new EntityNotFoundException("Workday", id);

            // Verifica que la jornada pertenezca a la empresa del admin
            if (workday.IdCompany != companyId)
                throw new UnauthorizedAccessException("La jornada no pertenece a tu empresa.");

            if (workday.Estado != StatusDay.Pendiente)
                throw new InvalidOperationException("Solo se pueden aprobar jornadas en estado Pendiente.");

            // Si después de cargarla se aprobó una licencia ese día, la jornada no se puede aprobar.
            await EnsureNoLicenciaAsync(workday.IdUser, companyId, workday.DateEntry, soloAprobadas: true);

            // Jornadas sin valor hora congelado (anteriores a los cargos o cargadas sin cargo): se fija ahora con el cargo actual
            // del empleado, para que la liquidación no se trabe. Si no tiene cargo, no se puede aprobar.
            if (workday.ValorHoraAplicado <= 0)
            {
                var employee = await _userRepository.GetByIdAsync(workday.IdUser)
                    ?? throw new EntityNotFoundException("User", workday.IdUser);
                try
                {
                    var (valorHora, esFeriado) = await FreezeRateAsync(employee, workday.DateEntry);
                    workday.ValorHoraAplicado = valorHora;
                    workday.EsFeriado = esFeriado;
                }
                catch (OperationNotAllowedException) when (!employee.IdCargo.HasValue)
                {
                    throw new OperationNotAllowedException($"{employee.Name} no tiene un cargo asignado: asignale uno en Empleados antes de aprobar su jornada.");
                }
            }

            workday.Estado = StatusDay.Aprobada;
            workday.DateApproval = DateTime.UtcNow;

            await _workdayRepository.UpdateAsync(workday);
            await _notificationService.MarkWorkdayHandledAsync(companyId, id);
        }

        public async Task RejectAsync(string id, int companyId, string motivoRechazo)
        {
            var workday = await _workdayRepository.GetByIdAsync(id)
                ?? throw new EntityNotFoundException("Workday", id);

            // Verifica que la jornada pertenezca a la empresa del admin
            if (workday.IdCompany != companyId)
                throw new UnauthorizedAccessException("La jornada no pertenece a tu empresa.");

            if (workday.Estado != StatusDay.Pendiente)
                throw new InvalidOperationException("Solo se pueden rechazar jornadas en estado Pendiente.");

            workday.Estado = StatusDay.Desaprobada;
            workday.MotivoRechazo = motivoRechazo;
            workday.DateApproval = DateTime.UtcNow;

            await _workdayRepository.UpdateAsync(workday);
            await _notificationService.MarkWorkdayHandledAsync(companyId, id);
        }
    }
}
