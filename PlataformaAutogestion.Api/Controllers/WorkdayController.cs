using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PlataformaAutogestion.Application.Interfaces;
using PlataformaAutogestion.Application.Models.Request;
using System.Security.Claims;

namespace PlataformaAutogestion.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class WorkdayController : ControllerBase
    {
        private readonly IWorkdayService _workdayService;

        public WorkdayController(IWorkdayService workdayService)
        {
            _workdayService = workdayService;
        }

        [Authorize]
        [HttpGet("mis-horas")]
        public async Task<IActionResult> GetByUser()
        {
            var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
            var workdays = await _workdayService.GetByUserAsync(userId);
            return Ok(workdays);
        }

        [Authorize(Roles = "Admin")]
        [HttpGet("PendientesDeAprobacion")]
        public async Task<IActionResult> GetPending()
        {
            var companyId = int.Parse(User.FindFirst("IdCompany")!.Value);
            var workdays = await _workdayService.GetPendingByCompanyAsync(companyId);
            return Ok(workdays);
        }

        [Authorize(Roles = "Admin")]
        [HttpGet("Historial")]
        public async Task<IActionResult> GetResolved()
        {
            var companyId = int.Parse(User.FindFirst("IdCompany")!.Value);
            var workdays = await _workdayService.GetResolvedByCompanyAsync(companyId);
            return Ok(workdays);
        }

        // Jornadas abiertas con QR a las que les falta la salida: no se aprueban, pero el Admin las tiene que poder ver y rechazar.
        [Authorize(Roles = "Admin")]
        [HttpGet("Incompletas")]
        public async Task<IActionResult> GetIncomplete()
        {
            var companyId = int.Parse(User.FindFirst("IdCompany")!.Value);
            var workdays = await _workdayService.GetIncompleteByCompanyAsync(companyId);
            return Ok(workdays);
        }

        // Fichaje con QR: el empleado escanea el QR del local y se registra su entrada o su salida.
        // Solo Empleado, igual que la carga manual (el Admin no carga jornadas propias).
        [Authorize(Roles = "Empleado")]
        [HttpPost("fichar")]
        public async Task<IActionResult> Fichar(FicharRequest request)
        {
            var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
            // La empresa del QR tiene que ser la del token; el servicio la vuelve a validar contra el usuario.
            if (!int.TryParse(User.FindFirst("IdCompany")?.Value, out var companyId) || companyId != request.IdCompany)
                throw new PlataformaAutogestion.Domain.Exceptions.OperationNotAllowedException("Ese QR es de otra empresa: no podés fichar con él.");
            var result = await _workdayService.FicharAsync(request, userId);
            return Ok(result);
        }

        [Authorize(Roles = "Empleado")]
        [HttpPut("{id}/completar")]
        public async Task<IActionResult> Complete(string id, CompletarJornadaRequest request)
        {
            var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
            var workday = await _workdayService.CompletarAsync(id, request, userId);
            return Ok(workday);
        }

        [Authorize(Roles = "Empleado")]
        [HttpPost("cargar")]
        public async Task<IActionResult> Add(WorkdayCreateRequest request)
        {
            var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
            var workday = await _workdayService.AddAsync(request, userId);
            return Ok(workday);
        }

        [Authorize(Roles = "Empleado")]
        [HttpPut("{id}")]
        public async Task<IActionResult> Edit(string id, WorkdayCreateRequest request)
        {
            var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
            var workday = await _workdayService.UpdateAsync(id, request, userId);
            return Ok(workday);
        }

        [Authorize(Roles = "Admin")]
        [HttpPut("aprobar/{id}")]
        public async Task<IActionResult> Approve(string id)
        {
            var companyId = int.Parse(User.FindFirst("IdCompany")!.Value);
            await _workdayService.ApproveAsync(id, companyId);
            return NoContent();
        }

        [Authorize(Roles = "Admin")]
        [HttpPut("rechazar/{id}")]
        public async Task<IActionResult> Reject(string id, [FromBody] RejectWorkdayRequest request)
        {
            var companyId = int.Parse(User.FindFirst("IdCompany")!.Value);
            await _workdayService.RejectAsync(id, companyId, request.MotivoRechazo.Trim());
            return NoContent();
        }
    }
}
