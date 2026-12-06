using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PlataformaAutogestion.Application.Interfaces;
using PlataformaAutogestion.Application.Models.Request;
using PlataformaAutogestion.Domain.Exceptions;
using System;
using System.Security.Claims;
using System.Threading.Tasks;

namespace PlataformaAutogestion.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class LiquidationController : ControllerBase
    {
        private readonly ILiquidationService _liquidationService;

        public LiquidationController(ILiquidationService liquidationService)
        {
            _liquidationService = liquidationService;
        }

        private int GetCompanyIdFromToken()
        {
            var claim = User.FindFirst("IdCompany")?.Value;
            if (!int.TryParse(claim, out var companyId))
                throw new UnauthorizedAccessException("El token no contiene una empresa válida.");
            return companyId;
        }

        [Authorize(Roles = "Admin")]
        [HttpPost("simular")]
        public async Task<IActionResult> SimularEmpresa([FromBody] LiquidationRequest request)
        {
            try
            {
                var companyId = GetCompanyIdFromToken();
                // Vista previa en DTO: nunca se serializan entidades (el User lleva el hash de la contraseña).
                var simulacion = await _liquidationService.SimularLiquidacionResumenAsync(companyId, request);
                return Ok(simulacion);
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        [Authorize(Roles = "Admin")]
        [HttpPost("cerrar-mes")]
        public async Task<IActionResult> CerrarMes([FromBody] LiquidationRequest request)
        {
            try
            {
                var companyId = GetCompanyIdFromToken();
                var liquidacion = await _liquidationService.CerrarMesAsync(companyId, request);

                return Ok(new
                {
                    mensaje = "Liquidación cerrada correctamente.",
                    data = new
                    {
                        liquidacionId = liquidacion.Id,
                        periodoLiquidado = liquidacion.LiquidationDate, // Ej: 30/06
                        fechaEjecucion = liquidacion.ExecutionDate,     // Ej: 18/06 20:15
                        total = liquidacion.Total,
                        fechaUltimoDeposito = liquidacion.FechaUltimoDeposito,
                        periodoUltimoDeposito = liquidacion.PeriodoUltimoDeposito,
                        bancoUltimoDeposito = liquidacion.BancoUltimoDeposito
                    }
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        // ----- Aguinaldo (SAC) -----

        [Authorize(Roles = "Admin")]
        [HttpPost("sac/simular")]
        public async Task<IActionResult> SimularSac([FromBody] SacRequest request)
        {
            try
            {
                return Ok(await _liquidationService.SimularSacAsync(GetCompanyIdFromToken(), request));
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        [Authorize(Roles = "Admin")]
        [HttpPost("sac/cerrar")]
        public async Task<IActionResult> CerrarSac([FromBody] SacRequest request)
        {
            try
            {
                var liquidacion = await _liquidationService.CerrarSacAsync(GetCompanyIdFromToken(), request);
                return Ok(new
                {
                    mensaje = "SAC cerrado correctamente.",
                    data = new
                    {
                        liquidacionId = liquidacion.Id,
                        periodoLiquidado = liquidacion.LiquidationDate,
                        fechaEjecucion = liquidacion.ExecutionDate,
                        total = liquidacion.Total,
                        fechaUltimoDeposito = liquidacion.FechaUltimoDeposito,
                        periodoUltimoDeposito = liquidacion.PeriodoUltimoDeposito,
                        bancoUltimoDeposito = liquidacion.BancoUltimoDeposito
                    }
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        [Authorize(Roles = "Admin")]
        [HttpGet("sac")]
        public async Task<IActionResult> GetSac([FromQuery] int anio, [FromQuery] int semestre)
        {
            try
            {
                return Ok(await _liquidationService.GetSacAsync(GetCompanyIdFromToken(), anio, semestre));
            }
            catch (EntityNotFoundException)
            {
                return NotFound(new { error = $"No se encontró ningún SAC cerrado para el {semestre}º semestre de {anio}." });
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        [Authorize(Roles = "Admin")]
        [HttpGet("cierre-mes")]
        public async Task<IActionResult> GetCierreMes([FromQuery] int month, [FromQuery] int year)
        {
            try
            {
                var companyId = GetCompanyIdFromToken();
                var cierre = await _liquidationService.GetCierreMesAsync(companyId, month, year);
                return Ok(cierre);
            }
            catch (EntityNotFoundException)
            {
                return NotFound(new { error = $"No se encontró ninguna liquidación procesada para el período {month}/{year}." });
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        // NUEVO ENDPOINT: Anula la liquidación
        [Authorize(Roles = "Admin")]
        [HttpDelete("{id}")]
        public async Task<IActionResult> AnularCierreMes(int id)
        {
            try
            {
                var companyId = GetCompanyIdFromToken();
                await _liquidationService.DeleteCierreMesAsync(companyId, id);
                return Ok(new { mensaje = "Liquidación anulada correctamente. Ahora puedes volver a simular o cerrar el mes." });
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }
    }
}