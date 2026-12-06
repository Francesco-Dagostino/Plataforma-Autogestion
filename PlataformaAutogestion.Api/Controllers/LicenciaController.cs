using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PlataformaAutogestion.Application.Interfaces;
using PlataformaAutogestion.Application.Models.Request;
using PlataformaAutogestion.Domain.Enums;
using System.Security.Claims;

namespace PlataformaAutogestion.Api.Controllers
{
    // La empresa y el usuario salen siempre del token, nunca del cuerpo ni de la URL.
    [Route("api/[controller]")]
    [ApiController]
    public class LicenciaController : ControllerBase
    {
        private readonly ILicenciaService _licenciaService;

        public LicenciaController(ILicenciaService licenciaService)
        {
            _licenciaService = licenciaService;
        }

        private int UserId => int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        private int CompanyId => int.Parse(User.FindFirst("IdCompany")!.Value);

        // ----- Empleado -----

        [Authorize(Roles = "Empleado")]
        [HttpPost]
        public async Task<IActionResult> Solicitar([FromBody] LicenciaRequest request)
        {
            return Ok(await _licenciaService.SolicitarAsync(UserId, CompanyId, request));
        }

        [Authorize(Roles = "Empleado")]
        [HttpGet("mis-licencias")]
        public async Task<IActionResult> GetMias()
        {
            return Ok(await _licenciaService.GetMisAsync(UserId, CompanyId));
        }

        [Authorize(Roles = "Empleado")]
        [HttpPut("{id:int}/cancelar")]
        public async Task<IActionResult> Cancelar(int id)
        {
            await _licenciaService.CancelarAsync(id, UserId);
            return NoContent();
        }

        [Authorize(Roles = "Empleado")]
        [HttpGet("mi-saldo")]
        public async Task<IActionResult> GetMiSaldo([FromQuery] int? anio)
        {
            return Ok(await _licenciaService.GetSaldoAsync(UserId, CompanyId, anio));
        }

        // ----- Admin -----

        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> GetDeLaEmpresa([FromQuery] EstadoLicencia? estado, [FromQuery] int? idUser)
        {
            return Ok(await _licenciaService.GetByCompanyAsync(CompanyId, estado, idUser));
        }

        [Authorize(Roles = "Admin")]
        [HttpPut("{id:int}/aprobar")]
        public async Task<IActionResult> Aprobar(int id)
        {
            await _licenciaService.AprobarAsync(id, CompanyId);
            return NoContent();
        }

        [Authorize(Roles = "Admin")]
        [HttpPut("{id:int}/rechazar")]
        public async Task<IActionResult> Rechazar(int id, [FromBody] RejectLicenciaRequest request)
        {
            await _licenciaService.RechazarAsync(id, CompanyId, request.MotivoRechazo);
            return NoContent();
        }

        [Authorize(Roles = "Admin")]
        [HttpGet("saldos")]
        public async Task<IActionResult> GetSaldos([FromQuery] int? anio)
        {
            return Ok(await _licenciaService.GetSaldosEmpresaAsync(CompanyId, anio));
        }

        [Authorize(Roles = "Admin")]
        [HttpGet("saldo/{idUser:int}")]
        public async Task<IActionResult> GetSaldoDeEmpleado(int idUser, [FromQuery] int? anio)
        {
            return Ok(await _licenciaService.GetSaldoAsync(idUser, CompanyId, anio));
        }
    }
}
