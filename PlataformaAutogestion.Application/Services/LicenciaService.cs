using PlataformaAutogestion.Application.Interfaces;
using PlataformaAutogestion.Application.Models;
using PlataformaAutogestion.Application.Models.Request;
using PlataformaAutogestion.Domain.Entities;
using PlataformaAutogestion.Domain.Enums;
using PlataformaAutogestion.Domain.Exceptions;
using PlataformaAutogestion.Domain.Interfaces;
using static PlataformaAutogestion.Domain.Enums.QuestionState;

namespace PlataformaAutogestion.Application.Services
{
    public class LicenciaService : ILicenciaService
    {
        // Tope de días corridos por solicitud (una licencia más larga se parte en varias).
        public const int MaxDiasPorSolicitud = 90;

        private readonly ILicenciaRepository _licenciaRepository;
        private readonly IUserRepository _userRepository;
        private readonly IWorkdayRepository _workdayRepository;
        private readonly ILiquidationRepository _liquidationRepository;
        private readonly ICargoRepository _cargoRepository;
        private readonly ICompanyRepository _companyRepository;

        public LicenciaService(ILicenciaRepository licenciaRepository, IUserRepository userRepository,
            IWorkdayRepository workdayRepository, ILiquidationRepository liquidationRepository,
            ICargoRepository cargoRepository, ICompanyRepository companyRepository)
        {
            _cargoRepository = cargoRepository;
            _companyRepository = companyRepository;
            _licenciaRepository = licenciaRepository;
            _userRepository = userRepository;
            _workdayRepository = workdayRepository;
            _liquidationRepository = liquidationRepository;
        }

        private static DateTime Dia(DateTime value) => DateTime.SpecifyKind(value.Date, DateTimeKind.Utc);

        public async Task<LicenciaDTO> SolicitarAsync(int userId, int companyId, LicenciaRequest request)
        {
            var user = await GetEmpleadoAsync(userId, companyId);

            var desde = Dia(request.Desde);
            var hasta = Dia(request.Hasta);
            if (desde > hasta)
                throw new OperationNotAllowedException("La fecha desde no puede ser posterior a la fecha hasta.");

            var hoy = DateTime.UtcNow.Date;
            if (desde.Year < hoy.Year - 1 || hasta.Year > hoy.Year + 1)
                throw new OperationNotAllowedException("Las fechas tienen que estar entre el año pasado y el año que viene.");

            var dias = (hasta - desde).Days + 1;
            if (dias > MaxDiasPorSolicitud)
                throw new OperationNotAllowedException($"Una solicitud no puede superar los {MaxDiasPorSolicitud} días corridos: dividila en varias.");

            var pisadas = await _licenciaRepository.GetActivasQueSePisanAsync(userId, companyId, desde, hasta);
            if (pisadas.Any())
            {
                var p = pisadas.First();
                throw new OperationNotAllowedException($"Ya tenés una licencia {p.Estado.ToString().ToLowerInvariant()} del {p.Desde:dd/MM/yyyy} al {p.Hasta:dd/MM/yyyy} que se superpone con esas fechas.");
            }

            await EnsureSinJornadasAsync(userId, desde, hasta);

            // Las vacaciones se validan contra el saldo de cada año que toca el rango (aprobadas y pendientes ya descuentan).
            if (request.Tipo == TipoLicencia.Vacaciones)
            {
                for (var anio = desde.Year; anio <= hasta.Year; anio++)
                {
                    var diasDelAnio = VacacionesRules.DiasEnComun(desde, hasta, new DateTime(anio, 1, 1), new DateTime(anio, 12, 31));
                    var saldo = await CalcularSaldoAsync(user, anio);
                    if (diasDelAnio > saldo.Disponibles)
                        throw new OperationNotAllowedException(saldo.Mensaje is { Length: > 0 } && saldo.Corresponden == 0
                            ? $"No podés pedir vacaciones en {anio}: {saldo.Mensaje}"
                            : $"No alcanza el saldo de vacaciones de {anio}: pedís {diasDelAnio} días y te quedan {saldo.Disponibles}.");
                }
            }

            var licencia = new Licencia
            {
                IdCompany = companyId,
                IdUser = userId,
                Tipo = request.Tipo,
                Desde = desde,
                Hasta = hasta,
                Dias = dias,
                Estado = EstadoLicencia.Pendiente,
                Motivo = string.IsNullOrWhiteSpace(request.Motivo) ? null : request.Motivo.Trim(),
                FechaSolicitud = DateTime.UtcNow
            };
            await _licenciaRepository.AddAsync(licencia);
            licencia.Usuario = user;
            return LicenciaDTO.FromEntity(licencia);
        }

        public async Task<List<LicenciaDTO>> GetMisAsync(int userId, int companyId)
        {
            var items = await _licenciaRepository.GetByUserAsync(userId, companyId);
            return items.Select(LicenciaDTO.FromEntity).ToList();
        }

        public async Task CancelarAsync(int id, int userId)
        {
            var licencia = await _licenciaRepository.GetByIdAsync(id);
            // Una licencia ajena se informa como inexistente para no revelar que existe.
            if (licencia == null || licencia.IdUser != userId)
                throw new EntityNotFoundException("Licencia", id);

            if (licencia.Estado != EstadoLicencia.Pendiente)
                throw new InvalidOperationException("Solo se pueden cancelar licencias pendientes.");

            licencia.Estado = EstadoLicencia.Cancelada;
            licencia.FechaResolucion = DateTime.UtcNow;
            await _licenciaRepository.UpdateAsync(licencia);
        }

        public async Task<List<LicenciaDTO>> GetByCompanyAsync(int companyId, EstadoLicencia? estado, int? userId)
        {
            var items = await _licenciaRepository.GetByCompanyAsync(companyId, estado, userId);
            return items.Select(LicenciaDTO.FromEntity).ToList();
        }

        public async Task AprobarAsync(int id, int companyId)
        {
            var licencia = await GetPendienteDeLaEmpresaAsync(id, companyId);

            await EnsureSinJornadasAsync(licencia.IdUser, licencia.Desde, licencia.Hasta);

            // Nada se recalcula hacia atrás: si el rango toca un mes ya liquidado, no se puede aprobar.
            for (var mes = new DateTime(licencia.Desde.Year, licencia.Desde.Month, 1); mes <= licencia.Hasta; mes = mes.AddMonths(1))
            {
                if (await _liquidationRepository.ExistsLiquidationForPeriodAsync(companyId, mes.Month, mes.Year))
                    throw new InvalidOperationException($"El mes {mes:MM/yyyy} ya está liquidado: no se puede aprobar una licencia que lo incluye.");
            }

            // Las licencias pagas congelan al aprobar el valor de un día: un cambio posterior del cargo no las altera.
            if (licencia.Tipo != TipoLicencia.Otra)
            {
                var empleado = await _userRepository.GetByIdAsync(licencia.IdUser)
                    ?? throw new EntityNotFoundException("Empleado", licencia.IdUser);
                var cargo = empleado.IdCargo.HasValue ? await _cargoRepository.GetByIdAsync(empleado.IdCargo.Value) : null;
                if (cargo == null)
                    throw new InvalidOperationException("El empleado no tiene cargo: asignale uno antes de aprobar la licencia.");
                var company = await _companyRepository.GetByIdAsync(companyId)
                    ?? throw new EntityNotFoundException("Company", companyId);
                licencia.ValorDiarioAplicado = Math.Round(company.HorasOrdinariasDia * cargo.ValorHora, 2, MidpointRounding.AwayFromZero);
            }

            licencia.Estado = EstadoLicencia.Aprobada;
            licencia.FechaResolucion = DateTime.UtcNow;
            await _licenciaRepository.UpdateAsync(licencia);
        }

        public async Task RechazarAsync(int id, int companyId, string motivoRechazo)
        {
            if (string.IsNullOrWhiteSpace(motivoRechazo))
                throw new OperationNotAllowedException("El motivo de rechazo es obligatorio.");

            var licencia = await GetPendienteDeLaEmpresaAsync(id, companyId);
            licencia.Estado = EstadoLicencia.Rechazada;
            licencia.MotivoRechazo = motivoRechazo.Trim();
            licencia.FechaResolucion = DateTime.UtcNow;
            await _licenciaRepository.UpdateAsync(licencia);
        }

        public async Task<SaldoVacacionesDTO> GetSaldoAsync(int userId, int companyId, int? anio)
        {
            var user = await GetEmpleadoAsync(userId, companyId);
            return await CalcularSaldoAsync(user, anio ?? DateTime.UtcNow.Year);
        }

        public async Task<List<SaldoVacacionesDTO>> GetSaldosEmpresaAsync(int companyId, int? anio)
        {
            var empleados = (await _userRepository.GetAllByCompanyAsync(companyId))
                .Where(u => u.role == Roles.Empleado && u.IsActive)
                .OrderBy(u => u.Name)
                .ToList();

            var resultado = new List<SaldoVacacionesDTO>();
            foreach (var u in empleados)
                resultado.Add(await CalcularSaldoAsync(u, anio ?? DateTime.UtcNow.Year));
            return resultado;
        }

        // Un día con licencia no admite jornada (se pagaría dos veces): hay que corregir las jornadas antes.
        private async Task EnsureSinJornadasAsync(int userId, DateTime desde, DateTime hasta)
        {
            var fechas = (await _workdayRepository.GetByUserAsync(userId))
                .Where(w => w.Estado != StatusDay.Desaprobada && w.DateEntry.Date >= desde.Date && w.DateEntry.Date <= hasta.Date)
                .Select(w => w.DateEntry.Date)
                .Distinct()
                .OrderBy(d => d)
                .ToList();
            if (fechas.Any())
                throw new OperationNotAllowedException($"Hay jornadas cargadas en esas fechas ({string.Join(", ", fechas.Take(5).Select(d => d.ToString("dd/MM/yyyy")))}{(fechas.Count > 5 ? ", ..." : "")}): rechazá o editá esas jornadas antes.");
        }

        // El empleado tiene que existir y ser de la empresa (la del token); si no, 404.
        private async Task<User> GetEmpleadoAsync(int userId, int companyId)
        {
            var user = await _userRepository.GetByIdAsync(userId);
            if (user == null || user.IdCompany != companyId)
                throw new EntityNotFoundException("Empleado", userId);
            return user;
        }

        private async Task<Licencia> GetPendienteDeLaEmpresaAsync(int id, int companyId)
        {
            var licencia = await _licenciaRepository.GetByIdAsync(id);
            if (licencia == null || licencia.IdCompany != companyId)
                throw new EntityNotFoundException("Licencia", id);
            if (licencia.Estado != EstadoLicencia.Pendiente)
                throw new InvalidOperationException("Solo se pueden resolver licencias pendientes.");
            return licencia;
        }

        private async Task<SaldoVacacionesDTO> CalcularSaldoAsync(User user, int anio)
        {
            var licencias = await _licenciaRepository.GetActivasDelAnioAsync(user.Id, user.IdCompany ?? 0, anio);
            var inicio = new DateTime(anio, 1, 1);
            var fin = new DateTime(anio, 12, 31);

            int DiasDelAnio(EstadoLicencia estado) => licencias
                .Where(l => l.Tipo == TipoLicencia.Vacaciones && l.Estado == estado)
                .Sum(l => VacacionesRules.DiasEnComun(l.Desde, l.Hasta, inicio, fin));

            // Las jornadas solo se cuentan cuando el saldo es proporcional.
            var jornadas = 0;
            if (user.FechaIngreso.HasValue && user.FechaIngreso.Value.Date.Year <= anio && VacacionesRules.EsProporcional(user.FechaIngreso.Value, anio))
            {
                jornadas = (await _workdayRepository.GetByUserAsync(user.Id))
                    .Count(w => w.Estado == StatusDay.Aprobada && w.DateEntry.Year == anio);
            }

            var saldo = VacacionesRules.Calcular(user.FechaIngreso, anio, jornadas, DiasDelAnio(EstadoLicencia.Aprobada), DiasDelAnio(EstadoLicencia.Pendiente));
            saldo.IdUser = user.Id;
            saldo.NombreEmpleado = user.Name;
            return saldo;
        }
    }
}
