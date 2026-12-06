using PlataformaAutogestion.Application.Interfaces;
using PlataformaAutogestion.Application.Models;
using PlataformaAutogestion.Application.Models.Request;
using PlataformaAutogestion.Domain.Entities;
using PlataformaAutogestion.Domain.Enums;
using PlataformaAutogestion.Domain.Exceptions;
using PlataformaAutogestion.Domain.Interfaces;
using System;
using System.Collections.Concurrent;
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
        private readonly IFichajeCodeService _fichajeCodes;
        private readonly TimeProvider _time;

        // Una jornada QR abierta más de este tiempo se considera olvidada: queda Incompleta y la próxima fichada abre otra.
        public static readonly TimeSpan MaxJornadaAbierta = TimeSpan.FromHours(16);

        // Una segunda fichada antes de este tiempo se toma como un doble escaneo y no cierra la jornada.
        public static readonly TimeSpan MinJornada = TimeSpan.FromMinutes(5);

        // Freno a quien prueba códigos al azar: 5 códigos inválidos seguidos bloquean el fichaje 5 minutos.
        private const int FichajeMaxIntentos = 5;
        private static readonly TimeSpan FichajeBloqueo = TimeSpan.FromMinutes(5);
        private static readonly ConcurrentDictionary<int, (int Intentos, DateTime BloqueadoHasta)> _fichajeIntentos = new();

        public static void ReiniciarIntentosFichaje() => _fichajeIntentos.Clear();

        public WorkdayService(IWorkdayRepository workdayRepository, ICompanyRepository companyRepository, IUserRepository userRepository, INotificationService notificationService, ICargoRepository cargoRepository, IHolidayService holidayService, ILicenciaRepository licenciaRepository, IFichajeCodeService fichajeCodes, TimeProvider? time = null)
        {
            _fichajeCodes = fichajeCodes;
            _time = time ?? TimeProvider.System;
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

        public async Task<List<WorkdayDTO>> GetIncompleteByCompanyAsync(int companyId)
        {
            var workdays = await _workdayRepository.GetIncompleteByCompanyAsync(companyId);
            return workdays.Select(WorkdayDTO.FromEntity).ToList();
        }

        // Una carga manual declara horas ya trabajadas: no admite horas de menos de media hora ni de un día que todavía no llegó
        // (el día se mide con la hora de Argentina).
        private void EnsureManualEntryIsValid(decimal hours, DateTime date)
        {
            if (hours < 0.5m)
                throw new OperationNotAllowedException("Las horas trabajadas tienen que ser como mínimo 0,5.");
            if (date.Date > HoraArgentina.ALocal(_time.GetUtcNow().UtcDateTime).Date)
                throw new OperationNotAllowedException("No se pueden cargar horas de un día que todavía no llegó.");
        }

        // La carga manual es una solicitud de corrección: sin motivo no se acepta (el front también lo exige).
        private static string NormalizarMotivo(string? motivo)
        {
            var limpio = motivo?.Trim() ?? string.Empty;
            if (limpio.Length < 3 || limpio.Length > 250)
                throw new OperationNotAllowedException("Indicá el motivo de la corrección (entre 3 y 250 caracteres): la carga manual es una solicitud que revisa tu administrador.");
            return limpio;
        }

        public async Task<WorkdayDTO> AddAsync(WorkdayCreateRequest request, int userId)
        {
            var user = await _userRepository.GetByIdAsync(userId)
                ?? throw new EntityNotFoundException("User", userId);

            var idCompany = user.IdCompany
                ?? throw new OperationNotAllowedException("El usuario no tiene una empresa asociada, no puede registrar jornadas.");

            var company = await _companyRepository.GetByIdAsync(idCompany)
                ?? throw new EntityNotFoundException("Company", idCompany);

            var motivo = NormalizarMotivo(request.MotivoCorreccion);
            EnsureManualEntryIsValid(request.HoursWorked, request.DateEntry);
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
                EsFeriado = esFeriado,
                Origen = OrigenJornada.Manual,
                MotivoCorreccion = motivo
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

            if (workday.Estado == StatusDay.Incompleta)
                throw new InvalidOperationException("La jornada está incompleta: completala con la hora de salida y el motivo en lugar de editarla.");

            if (workday.Estado != StatusDay.Pendiente)
                throw new InvalidOperationException("Solo se pueden editar jornadas en estado Pendiente.");

            if (workday.Origen == OrigenJornada.Qr)
                throw new InvalidOperationException("Las jornadas fichadas con QR no se editan: si hay un error, pedile a tu administrador que la rechace y cargá una corrección.");

            var motivo = NormalizarMotivo(request.MotivoCorreccion);

            var company = await _companyRepository.GetByIdAsync(workday.IdCompany)
                ?? throw new EntityNotFoundException("Company", workday.IdCompany);

            EnsureManualEntryIsValid(request.HoursWorked, request.DateEntry);
            EnsureWithinDailyLimit(request.HoursWorked, company);

            await EnsureNoDuplicateDayAsync(userId, request.DateEntry, id);
            await EnsureNoLicenciaAsync(userId, workday.IdCompany, request.DateEntry);

            var user = await _userRepository.GetByIdAsync(userId)
                ?? throw new EntityNotFoundException("User", userId);

            // Al editar (solo jornadas pendientes) se vuelve a fijar el valor hora y EsFeriado con el cargo actual y la fecha nueva.
            var (valorHora, esFeriado) = await FreezeRateAsync(user, request.DateEntry);

            workday.HoursWorked = request.HoursWorked;
            workday.DateEntry = request.DateEntry;
            workday.MotivoCorreccion = motivo;
            workday.ValorHoraAplicado = valorHora;
            workday.EsFeriado = esFeriado;

            await _workdayRepository.UpdateAsync(workday);

            await TryNotifyAsync(workday, user.Name, edited: true);
            return WorkdayDTO.FromEntity(workday);
        }

        // ------------------------------------------------------------------ Fichaje con QR

        public async Task<FichajeResponseDTO> FicharAsync(FicharRequest request, int userId)
        {
            var user = await _userRepository.GetByIdAsync(userId)
                ?? throw new EntityNotFoundException("User", userId);

            var idCompany = user.IdCompany
                ?? throw new OperationNotAllowedException("El usuario no tiene una empresa asociada, no puede fichar.");

            if (request.IdCompany != idCompany)
                throw new OperationNotAllowedException("Ese QR es de otra empresa: no podés fichar con él.");

            var ahora = _time.GetUtcNow().UtcDateTime;

            if (_fichajeIntentos.TryGetValue(userId, out var estado) && estado.BloqueadoHasta > ahora)
                throw new OperationNotAllowedException("Demasiados códigos incorrectos. Esperá unos minutos antes de volver a fichar.");

            var validacion = await _fichajeCodes.ValidarCodigoAsync(idCompany, request.Codigo ?? string.Empty);
            // Un QR viejo no es un intento de adivinar: se avisa, pero no suma al bloqueo.
            if (validacion.Estado == FichajeCodigoEstado.Vencido)
                throw new OperationNotAllowedException("El QR venció: escaneá de nuevo el de la pantalla.");
            if (validacion.Estado != FichajeCodigoEstado.Valido || validacion.Paso == null)
            {
                var intentos = (_fichajeIntentos.TryGetValue(userId, out var previo) ? previo.Intentos : 0) + 1;
                _fichajeIntentos[userId] = intentos >= FichajeMaxIntentos
                    ? (0, ahora.Add(FichajeBloqueo))
                    : (intentos, DateTime.MinValue);
                throw new OperationNotAllowedException("El código del QR es inválido o venció. Escaneá el QR de nuevo.");
            }
            _fichajeIntentos.TryRemove(userId, out _);
            var paso = validacion.Paso.Value;

            // Anti-replay (chequeo rápido): el mismo paso (o uno más viejo) no se puede usar dos veces con el mismo empleado.
            // La garantía real es el avance atómico del paso (AvanzarPasoAsync), justo antes de guardar la jornada.
            if (user.UltimoPasoFichaje.HasValue && paso <= user.UltimoPasoFichaje.Value)
                throw new OperationNotAllowedException(QrYaUsado);

            var abierta = (await _workdayRepository.GetByUserAsync(userId))
                .Where(w => w.Estado == StatusDay.Incompleta && w.HoraEntrada.HasValue && !w.HoraSalida.HasValue)
                .OrderByDescending(w => w.HoraEntrada)
                .FirstOrDefault();

            FichajeResponseDTO respuesta;
            if (abierta != null && ahora - abierta.HoraEntrada!.Value < MinJornada)
                // Doble escaneo: no se cierra la jornada con ~0 h y el paso no se quema.
                throw new OperationNotAllowedException($"Ya registraste tu entrada a las {HoraArgentina.ALocal(abierta.HoraEntrada.Value):HH:mm}.");

            if (abierta != null && ahora - abierta.HoraEntrada!.Value <= MaxJornadaAbierta)
                respuesta = await RegistrarSalidaAsync(abierta, user, ahora, paso);
            else
                respuesta = await RegistrarEntradaAsync(user, idCompany, ahora, paso);

            return respuesta;
        }

        private async Task<FichajeResponseDTO> RegistrarEntradaAsync(User user, int idCompany, DateTime ahora, long paso)
        {
            var dia = HoraArgentina.DiaDeJornada(ahora);

            // Una sola jornada por día, igual que la carga manual.
            var delDia = (await _workdayRepository.GetByUserAsync(user.Id))
                .FirstOrDefault(w => w.DateEntry.Date == dia.Date && w.Estado != StatusDay.Desaprobada);
            if (delDia != null)
                throw new OperationNotAllowedException(delDia.Estado == StatusDay.Incompleta
                    ? $"Tenés una jornada incompleta del {delDia.DateEntry:dd/MM/yyyy}: completala con la hora de salida y el motivo antes de volver a fichar."
                    : "Ya registraste horas para hoy.");

            await EnsureNoLicenciaAsync(user.Id, idCompany, dia);
            var (valorHora, esFeriado) = await FreezeRateAsync(user, dia);

            var workday = new Workday
            {
                Id = Guid.NewGuid().ToString(),
                HoursWorked = 0,
                DateEntry = dia,
                Estado = StatusDay.Incompleta,
                IdUser = user.Id,
                IdCompany = idCompany,
                ValorHoraAplicado = valorHora,
                EsFeriado = esFeriado,
                HoraEntrada = ahora,
                Origen = OrigenJornada.Qr
            };

            // Recién con los chequeos de negocio aprobados se avanza el paso (así un rechazo por licencia, cargo, etc. no
            // quema el QR). El avance es atómico: de dos pedidos simultáneos solo uno llega a crear la jornada.
            await AvanzarPasoAsync(user, paso);
            await _workdayRepository.AddAsync(workday);

            return new FichajeResponseDTO { IdWorkday = workday.Id, Tipo = "Entrada", Hora = ahora };
        }

        private async Task<FichajeResponseDTO> RegistrarSalidaAsync(Workday workday, User user, DateTime ahora, long paso)
        {
            var horas = CalcularHoras(workday.HoraEntrada!.Value, ahora);

            // Antes de modificar la jornada: si otro pedido ya usó este paso, no se toca nada.
            await AvanzarPasoAsync(user, paso);

            workday.HoraSalida = ahora;
            workday.HoursWorked = horas;
            workday.Estado = StatusDay.Pendiente;

            await _workdayRepository.UpdateAsync(workday);
            await TryNotifyAsync(workday, user.Name, edited: false);

            return new FichajeResponseDTO { IdWorkday = workday.Id, Tipo = "Salida", Hora = ahora, HoursWorked = horas };
        }

        private const string QrYaUsado = "Ese QR ya lo usaste. Esperá a que cambie el código y escaneá de nuevo.";

        private async Task AvanzarPasoAsync(User user, long paso)
        {
            if (!await _userRepository.TryAvanzarPasoFichajeAsync(user.Id, paso))
                throw new OperationNotAllowedException(QrYaUsado);
            // No se toca user.UltimoPasoFichaje: la entidad está tracked y un SaveChanges posterior mandaría un UPDATE
            // sin condición que podría bajar el paso guardado por otro pedido concurrente.
        }

        // Horas entre entrada y salida, a 2 decimales y siempre entre 0 y 24.
        private static decimal CalcularHoras(DateTime entrada, DateTime salida)
        {
            var horas = Math.Round((decimal)(salida - entrada).TotalHours, 2, MidpointRounding.AwayFromZero);
            return Math.Clamp(horas, 0m, 24m);
        }

        // El empleado completa una jornada incompleta (se olvidó de fichar la salida): indica la hora y el motivo,
        // y queda pendiente de aprobación como cualquier solicitud de corrección.
        public async Task<WorkdayDTO> CompletarAsync(string id, CompletarJornadaRequest request, int userId)
        {
            var workday = await _workdayRepository.GetByIdAsync(id)
                ?? throw new EntityNotFoundException("Workday", id);

            if (workday.IdUser != userId)
                throw new ForbiddenException();

            if (workday.Estado != StatusDay.Incompleta || !workday.HoraEntrada.HasValue)
                throw new InvalidOperationException("Solo se pueden completar jornadas incompletas.");

            var motivo = NormalizarMotivo(request.MotivoCorreccion);

            if (!TimeOnly.TryParseExact(request.HoraSalida?.Trim(), new[] { "HH:mm", "HH:mm:ss" }, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var horaSalida))
                throw new OperationNotAllowedException("La hora de salida no es válida (usá el formato HH:mm).");

            // La salida es la primera vez que el reloj marca esa hora después de la entrada (hora de Argentina).
            var entradaLocal = HoraArgentina.ALocal(workday.HoraEntrada.Value);
            var salidaLocal = entradaLocal.Date.Add(horaSalida.ToTimeSpan());
            if (salidaLocal <= entradaLocal)
                salidaLocal = salidaLocal.AddDays(1);
            var salida = HoraArgentina.AUtc(salidaLocal);

            if (salida > _time.GetUtcNow().UtcDateTime)
                throw new OperationNotAllowedException("La hora de salida no puede ser futura.");

            var horas = CalcularHoras(workday.HoraEntrada.Value, salida);

            var company = await _companyRepository.GetByIdAsync(workday.IdCompany)
                ?? throw new EntityNotFoundException("Company", workday.IdCompany);
            EnsureWithinDailyLimit(horas, company);

            await EnsureNoLicenciaAsync(userId, workday.IdCompany, workday.DateEntry);

            workday.HoraSalida = salida;
            workday.HoursWorked = horas;
            workday.MotivoCorreccion = motivo;
            workday.Estado = StatusDay.Pendiente;

            await _workdayRepository.UpdateAsync(workday);

            var user = await _userRepository.GetByIdAsync(userId);
            await TryNotifyAsync(workday, user?.Name ?? string.Empty, edited: false);
            return WorkdayDTO.FromEntity(workday);
        }

        public async Task ApproveAsync(string id, int companyId)
        {
            var workday = await _workdayRepository.GetByIdAsync(id)
                ?? throw new EntityNotFoundException("Workday", id);

            // Verifica que la jornada pertenezca a la empresa del admin
            if (workday.IdCompany != companyId)
                throw new UnauthorizedAccessException("La jornada no pertenece a tu empresa.");

            if (workday.Estado == StatusDay.Incompleta)
                throw new InvalidOperationException("La jornada está incompleta (falta la hora de salida): el empleado tiene que completarla antes de poder aprobarla. Si no corresponde, rechazala.");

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

            if (workday.Estado != StatusDay.Pendiente && workday.Estado != StatusDay.Incompleta)
                throw new InvalidOperationException("Solo se pueden rechazar jornadas en estado Pendiente o Incompleta.");

            workday.Estado = StatusDay.Desaprobada;
            workday.MotivoRechazo = motivoRechazo;
            workday.DateApproval = DateTime.UtcNow;

            await _workdayRepository.UpdateAsync(workday);
            await _notificationService.MarkWorkdayHandledAsync(companyId, id);
        }
    }
}
