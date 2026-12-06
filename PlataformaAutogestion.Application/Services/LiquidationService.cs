using PlataformaAutogestion.Application.Interfaces;
using PlataformaAutogestion.Application.Models;
using PlataformaAutogestion.Application.Models.Request;
using PlataformaAutogestion.Application.Models.Response;
using PlataformaAutogestion.Domain.Entities;
using PlataformaAutogestion.Domain.Enums;
using PlataformaAutogestion.Domain.Exceptions;
using PlataformaAutogestion.Domain.Interfaces;
using System;
using System.Linq;
using System.Threading.Tasks;
using static PlataformaAutogestion.Domain.Enums.QuestionState;

namespace PlataformaAutogestion.Application.Services
{
    public class LiquidationService : ILiquidationService
    {
        private readonly ILiquidationRepository _liquidationRepository;
        private readonly IWorkdayRepository _workdayRepository;
        private readonly ICompanyRepository _companyRepository;
        private readonly IUserRepository _userRepository;
        private readonly IConceptoLiquidacionRepository _conceptoRepository;
        private readonly ILicenciaRepository _licenciaRepository;

        public LiquidationService(
            ILiquidationRepository liquidationRepository,
            IWorkdayRepository workdayRepository,
            ICompanyRepository companyRepository,
            IUserRepository userRepository,
            IConceptoLiquidacionRepository conceptoRepository,
            ILicenciaRepository licenciaRepository)
        {
            _licenciaRepository = licenciaRepository;
            _conceptoRepository = conceptoRepository;
            _liquidationRepository = liquidationRepository;
            _workdayRepository = workdayRepository;
            _companyRepository = companyRepository;
            _userRepository = userRepository;
        }

        public async Task<Liquidation> CerrarMesAsync(int companyId, LiquidationRequest request)
        {
            if (await _liquidationRepository.ExistsLiquidationForPeriodAsync(companyId, request.Month, request.Year))
                throw new InvalidOperationException("Ya existe una liquidación cerrada para este período. Si deseas generarla de nuevo, primero debes anular la actual.");

            // Si el SAC de su semestre ya está cerrado, esta mensual lo habría alimentado: hay que anular el SAC antes.
            var ultimoMesDelSemestre = request.Month <= 6 ? 6 : 12;
            if (await _liquidationRepository.ExistsLiquidationForPeriodAsync(companyId, ultimoMesDelSemestre, request.Year, TipoLiquidacion.Sac))
                throw new InvalidOperationException($"El SAC del {PeriodoFormato.Semestre(request.Year, request.Month <= 6 ? 1 : 2)} ya está cerrado: anulalo, cerrá este mes y volvé a cerrar el SAC.");

            // Una jornada incompleta no se liquida: hay que resolverla (completar o rechazar) antes de cerrar.
            var incompletas = request.Month is >= 1 and <= 12 ? await DescribirIncompletasAsync(companyId, request.Month, request.Year) : null;
            if (incompletas != null)
                throw new InvalidOperationException($"Hay jornadas incompletas en el período ({incompletas}): el empleado tiene que completarlas o vos rechazarlas antes de cerrar el mes.");

            // El recibo tiene que informar el último depósito de aportes (art. 12 Decreto-Ley 17.250/67).
            if (!request.FechaPago.HasValue || !request.FechaUltimoDeposito.HasValue || string.IsNullOrWhiteSpace(request.PeriodoUltimoDeposito))
                throw new InvalidOperationException("Para cerrar el mes cargá la fecha de pago y la fecha y el período del último depósito de aportes.");

            return await GenerarLiquidacionCoreAsync(companyId, request, true);
        }

        private async Task<Liquidation> GenerarLiquidacionCoreAsync(int companyId, LiquidationRequest request, bool guardarEnBd)
        {
            if (request.Month < 1 || request.Month > 12)
                throw new InvalidOperationException("Mes inválido.");

            var company = await _companyRepository.GetByIdAsync(companyId)
                ?? throw new EntityNotFoundException("Company", companyId);

            var allWorkdays = await _workdayRepository.GetAllByCompanyAsync(companyId);

            var jornadasDelMes = allWorkdays
                .Where(w => w.Estado == StatusDay.Aprobada
                         && w.DateEntry.Month == request.Month
                         && w.DateEntry.Year == request.Year)
                .ToList();

            var finDePeriodo = new DateTime(request.Year, request.Month, DateTime.DaysInMonth(request.Year, request.Month));
            var inicioDePeriodo = new DateTime(request.Year, request.Month, 1);
            var conceptos = await _conceptoRepository.GetAllByCompanyAsync(companyId);

            // Licencias pagas aprobadas que tocan el mes: un empleado que solo tuvo licencias también se liquida.
            var codigosPagos = new Dictionary<TipoLicencia, int>
            {
                [TipoLicencia.Vacaciones] = ConceptoLiquidacion.CodigoVacaciones,
                [TipoLicencia.Enfermedad] = ConceptoLiquidacion.CodigoLicenciaEnfermedad,
                [TipoLicencia.Estudio] = ConceptoLiquidacion.CodigoLicenciaEstudio,
            };
            var inicioUtc = DateTime.SpecifyKind(inicioDePeriodo, DateTimeKind.Utc);
            var finUtc = DateTime.SpecifyKind(finDePeriodo, DateTimeKind.Utc);

            // Al cerrar no puede quedar ninguna licencia sin resolver que toque el mes: después no se podría aprobar.
            if (guardarEnBd)
            {
                var pendientes = await _licenciaRepository.GetPendientesEnRangoAsync(companyId, inicioUtc, finUtc);
                if (pendientes.Any())
                {
                    var detalle = new List<string>();
                    foreach (var l in pendientes.Take(5))
                        detalle.Add($"{(await _userRepository.GetByIdAsync(l.IdUser))?.Name ?? $"Usuario {l.IdUser}"} {l.Desde:dd/MM} al {l.Hasta:dd/MM}");
                    throw new InvalidOperationException($"Hay licencias pendientes en el período ({string.Join(", ", detalle)}{(pendientes.Count > 5 ? ", ..." : "")}): aprobalas o rechazalas antes de cerrar.");
                }
            }

            var licenciasAprobadas = await _licenciaRepository.GetAprobadasEnRangoAsync(companyId, inicioUtc, finUtc);

            // Red de seguridad: una jornada aprobada en un día de licencia aprobada se pagaría dos veces.
            foreach (var grupo in jornadasDelMes.GroupBy(w => w.IdUser))
            {
                var dobles = grupo.Where(w => licenciasAprobadas.Any(l => l.IdUser == grupo.Key && l.Desde.Date <= w.DateEntry.Date && l.Hasta.Date >= w.DateEntry.Date))
                    .Select(w => w.DateEntry.Date).Distinct().OrderBy(d => d).ToList();
                if (dobles.Any())
                {
                    var nombre = (await _userRepository.GetByIdAsync(grupo.Key))?.Name ?? $"Usuario {grupo.Key}";
                    throw new InvalidOperationException($"{nombre} tiene jornadas aprobadas en días de licencia ({string.Join(", ", dobles.Take(5).Select(d => d.ToString("dd/MM/yyyy")))}): corregilo antes de liquidar.");
                }
            }

            var licenciasPagas = licenciasAprobadas
                .Where(l => codigosPagos.TryGetValue(l.Tipo, out var codigo) && conceptos.Any(c => c.Codigo == codigo && c.IsActive))
                .ToList();

            // Una licencia paga sin valor diario congelado no se puede liquidar (se pagaría 0 sin avisar).
            var sinValorDiario = licenciasPagas.FirstOrDefault(l => l.ValorDiarioAplicado <= 0);
            if (sinValorDiario != null)
                throw new InvalidOperationException($"Hay una licencia aprobada del {sinValorDiario.Desde:dd/MM/yyyy} al {sinValorDiario.Hasta:dd/MM/yyyy} sin valor diario congelado (el empleado no tenía cargo al aprobarla): asignale un cargo y corregí el valor de la licencia en la base antes de liquidar.");

            if (!jornadasDelMes.Any() && !licenciasPagas.Any())
                throw new InvalidOperationException("No hay jornadas aprobadas para liquidar.");

            // Una jornada sin valor hora congelado no se puede liquidar: se evita pagar 0 sin avisar.
            var sinValor = jornadasDelMes.Where(w => w.ValorHoraAplicado <= 0).Select(w => w.IdUser).Distinct().ToList();
            if (sinValor.Any())
            {
                var nombres = new List<string>();
                foreach (var idUser in sinValor)
                    nombres.Add((await _userRepository.GetByIdAsync(idUser))?.Name ?? $"Usuario {idUser}");
                throw new InvalidOperationException($"Hay jornadas aprobadas sin valor hora asignado de: {string.Join(", ", nombres)}. Asignales un cargo en la sección Empleados: sus jornadas sin valor se recalculan al guardar.");
            }

            var liquidation = new Liquidation
            {
                LiquidationDate = DateTime.SpecifyKind(
                    new DateTime(request.Year, request.Month, DateTime.DaysInMonth(request.Year, request.Month)),
                    DateTimeKind.Utc),
                ExecutionDate = DateTime.UtcNow, // <-- SOLUCIÓN A FRAN: Fecha exacta del clic
                IdCompany = companyId,
                IsClosed = guardarEnBd,
                FechaUltimoDeposito = request.FechaUltimoDeposito.HasValue
                    ? DateTime.SpecifyKind(request.FechaUltimoDeposito.Value.Date, DateTimeKind.Utc)
                    : null,
                PeriodoUltimoDeposito = string.IsNullOrWhiteSpace(request.PeriodoUltimoDeposito) ? null : request.PeriodoUltimoDeposito.Trim(),
                BancoUltimoDeposito = string.IsNullOrWhiteSpace(request.BancoUltimoDeposito) ? null : request.BancoUltimoDeposito.Trim(),
                detailLiquidations = new()
            };

            var periodo = $"{request.Year:0000}-{request.Month:00}";
            decimal totalLiquidacionEmpresa = 0;
            var jornadasPorUsuario = jornadasDelMes.GroupBy(w => w.IdUser).ToDictionary(g => g.Key, g => g.ToList());
            var idsAliquidar = jornadasPorUsuario.Keys.Union(licenciasPagas.Select(l => l.IdUser)).ToList();

            foreach (var idEmpleado in idsAliquidar)
            {
                var jornadasDelEmpleado = jornadasPorUsuario.GetValueOrDefault(idEmpleado) ?? new List<Workday>();
                var empleado = await _userRepository.GetByIdAsync(idEmpleado)
                    ?? throw new EntityNotFoundException("User", idEmpleado);

                var licenciasDelEmpleado = licenciasPagas.Where(l => l.IdUser == idEmpleado).ToList();

                // Motor: horas con el valor hora congelado de cada jornada, antigüedad, descuentos y contribuciones.
                var recibo = LiquidationEngine.Calcular(jornadasDelEmpleado, empleado, company, conceptos, finDePeriodo, licenciasDelEmpleado);
                if (recibo.Neto < 0)
                    throw new InvalidOperationException($"El neto de {empleado.Name} da negativo ({recibo.Neto:0.00}): revisá los descuentos y montos fijos configurados antes de liquidar.");

                liquidation.detailLiquidations.Add(new DetailLiquidation
                {
                    IdUser = idEmpleado,
                    IdCompany = companyId,
                    TotalHours = recibo.TotalHoras,
                    // Amount = neto: es lo que se paga (lote bancario y recibos).
                    Amount = recibo.Neto,
                    Periodo = periodo,
                    Bruto = recibo.Bruto,
                    TotalNoRemunerativo = recibo.TotalNoRemunerativo,
                    TotalDescuentos = recibo.TotalDescuentos,
                    Neto = recibo.Neto,
                    TotalContribuciones = recibo.TotalContribuciones,
                    FechaPago = request.FechaPago.HasValue ? DateTime.SpecifyKind(request.FechaPago.Value.Date, DateTimeKind.Utc) : null,
                    Lineas = recibo.Lineas,
                    // Solo en la simulación: el nombre para la vista previa (al guardar no se adjunta el usuario).
                    User = guardarEnBd ? null! : empleado
                });

                totalLiquidacionEmpresa += recibo.Neto;
            }

            liquidation.Total = totalLiquidacionEmpresa;

            if (guardarEnBd)
                await _liquidationRepository.AddAsync(liquidation);

            return liquidation;
        }

        public async Task<LiquidacionCierreResponse> GetCierreMesAsync(int companyId, int month, int year)
        {
            var liquidacion = await _liquidationRepository.GetByPeriodAsync(companyId, month, year)
                ?? throw new EntityNotFoundException("Liquidation", 0);

            return ToCierreResponse(liquidacion);
        }

        public async Task<LiquidacionCierreResponse> SimularLiquidacionResumenAsync(int companyId, LiquidationRequest request)
        {
            // Las jornadas incompletas no se liquidan: se avisa para que no pasen desapercibidas.
            var incompletas = request.Month is >= 1 and <= 12 ? await DescribirIncompletasAsync(companyId, request.Month, request.Year) : null;

            LiquidacionCierreResponse respuesta;
            try
            {
                respuesta = ToCierreResponse(await GenerarLiquidacionCoreAsync(companyId, request, false));
            }
            catch (InvalidOperationException ex) when (incompletas != null)
            {
                throw new InvalidOperationException($"{ex.Message} Ojo: hay jornadas incompletas en el período ({incompletas}) y no se liquidan hasta que se completen o se rechacen.");
            }

            if (incompletas != null)
                respuesta.Advertencias.Add($"Hay jornadas incompletas en el período ({incompletas}): no se liquidan. Pedile al empleado que las complete o rechazalas antes de cerrar el mes.");

            // Las pendientes tampoco se liquidan (solo cuentan las aprobadas) y cerrar el mes no las bloquea: se avisa para
            // que nadie quede sin cobrar horas sin darse cuenta.
            var pendientes = request.Month is >= 1 and <= 12 ? await DescribirJornadasAsync(companyId, request.Month, request.Year, StatusDay.Pendiente) : null;
            if (pendientes != null)
                respuesta.Advertencias.Add($"Hay jornadas pendientes de aprobación en el período ({pendientes}): no se liquidan. Aprobalas o rechazalas antes de cerrar el mes.");
            return respuesta;
        }

        // Jornadas fichadas con QR sin hora de salida del mes (empleado y día), o null si no hay. No tienen horas
        // aprobables: cerrar el mes sin resolverlas las dejaría afuera sin que nadie lo note.
        private Task<string?> DescribirIncompletasAsync(int companyId, int month, int year) =>
            DescribirJornadasAsync(companyId, month, year, StatusDay.Incompleta);

        private async Task<string?> DescribirJornadasAsync(int companyId, int month, int year, StatusDay estado)
        {
            var incompletas = (await _workdayRepository.GetAllByCompanyAsync(companyId))
                .Where(w => w.Estado == estado && w.DateEntry.Month == month && w.DateEntry.Year == year)
                .OrderBy(w => w.DateEntry)
                .ToList();
            if (!incompletas.Any())
                return null;

            var detalle = new List<string>();
            foreach (var w in incompletas.Take(5))
                detalle.Add($"{(await _userRepository.GetByIdAsync(w.IdUser))?.Name ?? $"Usuario {w.IdUser}"} {w.DateEntry:dd/MM}");
            return $"{string.Join(", ", detalle)}{(incompletas.Count > 5 ? ", ..." : "")}";
        }

        // ---------------------------------------------------------------- Aguinaldo (SAC)

        public async Task<LiquidacionCierreResponse> SimularSacAsync(int companyId, SacRequest request)
        {
            var (liquidacion, advertencias) = await GenerarSacCoreAsync(companyId, request, false);
            var respuesta = ToCierreResponse(liquidacion);
            respuesta.Advertencias = advertencias;
            return respuesta;
        }

        public async Task<Liquidation> CerrarSacAsync(int companyId, SacRequest request)
        {
            var (_, _, ultimoMes) = LimitesDelSemestre(request);

            // Un solo SAC por empresa y semestre.
            if (await _liquidationRepository.ExistsLiquidationForPeriodAsync(companyId, ultimoMes, request.Anio, TipoLiquidacion.Sac))
                throw new InvalidOperationException("Ya existe un SAC cerrado para este semestre. Si querés generarlo de nuevo, primero tenés que anular el actual.");

            // Mismos datos obligatorios que en la mensual (art. 12 Decreto-Ley 17.250/67).
            if (!request.FechaPago.HasValue || !request.FechaUltimoDeposito.HasValue || string.IsNullOrWhiteSpace(request.PeriodoUltimoDeposito))
                throw new InvalidOperationException("Para cerrar el SAC cargá la fecha de pago y la fecha y el período del último depósito de aportes.");

            // El SAC se calcula sobre las mensuales: tiene que estar cerrada la del último mes del semestre.
            if (!await _liquidationRepository.ExistsLiquidationForPeriodAsync(companyId, ultimoMes, request.Anio, TipoLiquidacion.Mensual))
                throw new InvalidOperationException($"Para cerrar el SAC primero cerrá la liquidación mensual de {(ultimoMes == 6 ? "junio" : "diciembre")} de {request.Anio}.");

            return (await GenerarSacCoreAsync(companyId, request, true)).Liquidacion;
        }

        public async Task<LiquidacionCierreResponse> GetSacAsync(int companyId, int anio, int semestre)
        {
            if (semestre is < 1 or > 2)
                throw new InvalidOperationException("El semestre tiene que ser 1 o 2.");
            var liquidacion = await _liquidationRepository.GetByPeriodAsync(companyId, semestre == 1 ? 6 : 12, anio, TipoLiquidacion.Sac)
                ?? throw new EntityNotFoundException("Liquidation", 0);
            return ToCierreResponse(liquidacion);
        }

        private static (DateTime Inicio, DateTime Fin, int UltimoMes) LimitesDelSemestre(SacRequest request)
        {
            if (request.Semestre is < 1 or > 2)
                throw new InvalidOperationException("El semestre tiene que ser 1 o 2.");
            var ultimoMes = request.Semestre == 1 ? 6 : 12;
            return (new DateTime(request.Anio, request.Semestre == 1 ? 1 : 7, 1),
                    new DateTime(request.Anio, ultimoMes, DateTime.DaysInMonth(request.Anio, ultimoMes)), ultimoMes);
        }

        private async Task<(Liquidation Liquidacion, List<string> Advertencias)> GenerarSacCoreAsync(int companyId, SacRequest request, bool guardarEnBd)
        {
            var (inicio, fin, ultimoMes) = LimitesDelSemestre(request);
            var advertencias = new List<string>();

            _ = await _companyRepository.GetByIdAsync(companyId) ?? throw new EntityNotFoundException("Company", companyId);
            var conceptos = await _conceptoRepository.GetAllByCompanyAsync(companyId);

            // Mayor remuneración mensual del semestre: máximo del bruto (solo remunerativo) de las mensuales cerradas.
            var mensuales = await _liquidationRepository.GetMensualesCerradasEnRangoAsync(companyId,
                DateTime.SpecifyKind(inicio, DateTimeKind.Utc), DateTime.SpecifyKind(fin, DateTimeKind.Utc));
            var mejorPorEmpleado = mensuales.SelectMany(l => l.detailLiquidations)
                .GroupBy(d => d.IdUser)
                .ToDictionary(g => g.Key, g => g.Max(d => d.Bruto));
            if (!mejorPorEmpleado.Any())
                throw new InvalidOperationException($"No hay liquidaciones mensuales cerradas en el {PeriodoFormato.Semestre(request.Anio, request.Semestre)}: no hay sobre qué calcular el SAC.");

            if (!guardarEnBd)
            {
                var primerMes = request.Semestre == 1 ? 1 : 7;
                var sinMensual = Enumerable.Range(primerMes, 6).Where(m => !mensuales.Any(l => l.LiquidationDate.Month == m)).ToList();
                if (sinMensual.Any())
                    advertencias.Add($"Meses del semestre sin liquidación mensual cerrada: {string.Join(", ", sinMensual.Select(PeriodoFormato.NombreMes))}.");
            }

            if (!guardarEnBd && !mensuales.Any(l => l.LiquidationDate.Month == ultimoMes))
                advertencias.Add($"Todavía no está cerrada la liquidación mensual de {(ultimoMes == 6 ? "junio" : "diciembre")}: el SAC definitivo solo se puede cerrar cuando lo esté.");

            var liquidation = new Liquidation
            {
                Tipo = TipoLiquidacion.Sac,
                LiquidationDate = DateTime.SpecifyKind(fin, DateTimeKind.Utc),
                ExecutionDate = DateTime.UtcNow,
                IdCompany = companyId,
                IsClosed = guardarEnBd,
                FechaUltimoDeposito = request.FechaUltimoDeposito.HasValue ? DateTime.SpecifyKind(request.FechaUltimoDeposito.Value.Date, DateTimeKind.Utc) : null,
                PeriodoUltimoDeposito = string.IsNullOrWhiteSpace(request.PeriodoUltimoDeposito) ? null : request.PeriodoUltimoDeposito.Trim(),
                BancoUltimoDeposito = string.IsNullOrWhiteSpace(request.BancoUltimoDeposito) ? null : request.BancoUltimoDeposito.Trim(),
                detailLiquidations = new()
            };

            var periodo = $"{request.Anio:0000}-S{request.Semestre}";
            decimal total = 0;
            foreach (var idEmpleado in mejorPorEmpleado.Keys.OrderBy(id => id))
            {
                var empleado = await _userRepository.GetByIdAsync(idEmpleado) ?? throw new EntityNotFoundException("User", idEmpleado);

                if (mejorPorEmpleado[idEmpleado] <= 0)
                {
                    advertencias.Add($"{empleado.Name}: la mejor remuneración del semestre es 0, no tiene SAC.");
                    continue;
                }
                if (!empleado.FechaIngreso.HasValue)
                    advertencias.Add($"{empleado.Name}: no tiene fecha de ingreso, se toma el semestre completo.");

                // Dado de baja (no hay fecha de egreso): se computa hasta el último mes que se le liquidó en el semestre.
                DateTime? finComputado = null;
                if (!empleado.IsActive)
                {
                    var ultimaMensual = mensuales.Where(l => l.detailLiquidations.Any(d => d.IdUser == idEmpleado)).Max(l => l.LiquidationDate).Date;
                    finComputado = new DateTime(ultimaMensual.Year, ultimaMensual.Month, DateTime.DaysInMonth(ultimaMensual.Year, ultimaMensual.Month));
                    advertencias.Add($"{empleado.Name}: está dado de baja, se toma el SAC proporcional hasta {finComputado.Value:dd/MM/yyyy} (último mes liquidado).");
                }

                var recibo = LiquidationEngine.CalcularSac(empleado, inicio, fin, mejorPorEmpleado[idEmpleado], conceptos, finComputado);
                if (recibo.Neto < 0)
                    throw new InvalidOperationException($"El neto del SAC de {empleado.Name} da negativo ({recibo.Neto:0.00}): revisá los descuentos de monto fijo y los mínimos de base.");
                if (recibo.Lineas.Count == 0 || recibo.Bruto <= 0)
                {
                    advertencias.Add($"{empleado.Name}: ingresó después del fin del semestre, no tiene SAC.");
                    continue;
                }

                liquidation.detailLiquidations.Add(new DetailLiquidation
                {
                    IdUser = idEmpleado,
                    IdCompany = companyId,
                    TotalHours = 0,
                    Amount = recibo.Neto,
                    Periodo = periodo,
                    Bruto = recibo.Bruto,
                    TotalNoRemunerativo = recibo.TotalNoRemunerativo,
                    TotalDescuentos = recibo.TotalDescuentos,
                    Neto = recibo.Neto,
                    TotalContribuciones = recibo.TotalContribuciones,
                    FechaPago = request.FechaPago.HasValue ? DateTime.SpecifyKind(request.FechaPago.Value.Date, DateTimeKind.Utc) : null,
                    Lineas = recibo.Lineas,
                    User = guardarEnBd ? null! : empleado
                });
                total += recibo.Neto;
            }

            if (!liquidation.detailLiquidations.Any())
                throw new InvalidOperationException("Ningún empleado tiene SAC para liquidar en ese semestre.");

            liquidation.Total = total;
            if (guardarEnBd)
                await _liquidationRepository.AddAsync(liquidation);
            return (liquidation, advertencias);
        }

        private static LiquidacionCierreResponse ToCierreResponse(Liquidation liquidacion)
        {
            return new LiquidacionCierreResponse
            {
                LiquidationId = liquidacion.Id,
                Tipo = liquidacion.Tipo,
                PeriodoLegible = PeriodoFormato.Para(liquidacion.Tipo, null, liquidacion.LiquidationDate),
                IsClosed = liquidacion.IsClosed,
                FechaUltimoDeposito = liquidacion.FechaUltimoDeposito,
                PeriodoUltimoDeposito = liquidacion.PeriodoUltimoDeposito,
                BancoUltimoDeposito = liquidacion.BancoUltimoDeposito,
                LiquidationDate = liquidacion.LiquidationDate,
                Total = liquidacion.Total,
                Detalles = liquidacion.detailLiquidations.Select(d => new DetalleLiquidacionResponse
                {
                    IdUser = d.IdUser,
                    IdDetalle = d.Id,
                    // SOLUCIÓN BUG: Trae el nombre del usuario o avisa si está nulo
                    NombreEmpleado = d.User != null ? d.User.Name : "Desconocido",
                    TotalHoras = d.TotalHours,
                    Monto = d.Amount,
                    Bruto = d.Bruto,
                    TotalNoRemunerativo = d.TotalNoRemunerativo,
                    TotalDescuentos = d.TotalDescuentos,
                    TotalContribuciones = d.TotalContribuciones,
                    ConformidadEmpleado = d.ConformidadEmpleado,
                    Lineas = d.Lineas.OrderBy(l => l.Orden).Select(ReciboLineaDTO.FromEntity).ToList()
                }).ToList()
            };
        }

        // rehacer mes
        public async Task DeleteCierreMesAsync(int companyId, int liquidationId)
        {
            var liquidation = await _liquidationRepository.GetByIdAsync(liquidationId)
                ?? throw new EntityNotFoundException("Liquidation", liquidationId);

            if (liquidation.IdCompany != companyId)
                throw new UnauthorizedAccessException("La liquidación no pertenece a tu empresa.");

            // El SAC se calculó sobre las mensuales cerradas del semestre: anular una de ellas dejaría el aguinaldo sin base.
            if (liquidation.Tipo == TipoLiquidacion.Mensual)
            {
                var ultimoMes = liquidation.LiquidationDate.Month <= 6 ? 6 : 12;
                if (await _liquidationRepository.ExistsLiquidationForPeriodAsync(companyId, ultimoMes, liquidation.LiquidationDate.Year, TipoLiquidacion.Sac))
                    throw new InvalidOperationException($"No se puede anular: el SAC del {PeriodoFormato.Semestre(liquidation.LiquidationDate.Year, PeriodoFormato.SemestreDe(liquidation.LiquidationDate))} ya está cerrado y se calculó sobre esta liquidación. Anulá primero el SAC.");
            }

            // Con conformidades registradas el recibo ya es un acto del trabajador: no se puede anular.
            if (await _liquidationRepository.HasConformidadAsync(liquidationId))
                throw new InvalidOperationException("No se puede anular: hay empleados que ya dieron conformidad a sus recibos.");

            await _liquidationRepository.DeleteWithDetailsAsync(liquidation);
        }
    }
}