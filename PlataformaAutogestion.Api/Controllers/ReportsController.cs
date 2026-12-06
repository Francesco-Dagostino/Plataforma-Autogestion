using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PlataformaAutogestion.Application.Interfaces;
using System.Security.Claims;

namespace PlataformaAutogestion.Api.Controllers
{
    [ApiController]
    [Route("api/reports")]
    public class ReportsController : ControllerBase
    {
        private readonly IReporteService _reporteService;

        public ReportsController(IReporteService reporteService)
        {
            _reporteService = reporteService;
        }

        // La empresa sale del token, nunca de la URL: un admin no puede pedir liquidaciones de otra empresa.
        // Si no existe (o es de otra empresa) responde 404 y si no tiene detalles 400, vía ExceptionMiddleware.
        private int GetCompanyIdFromToken()
        {
            if (!int.TryParse(User.FindFirst("IdCompany")?.Value, out var companyId))
                throw new UnauthorizedAccessException("El token no contiene una empresa válida.");
            return companyId;
        }

        [Authorize(Roles = "Admin")]
        [HttpGet("recibos/{id:int}")]
        public async Task<IActionResult> GenerarRecibos(int id)
        {
            var pdf = await _reporteService.GenerarPdfRecibosEmpresaAsync(id, GetCompanyIdFromToken());

            return File(
                pdf,
                "application/pdf",
                $"recibos_{id}.pdf"
            );
        }

        [Authorize(Roles = "Empleado")]
        [HttpGet("mi-recibo/{detailId:int}")]
        public async Task<IActionResult> GenerarMiRecibo(int detailId)
        {
            var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
            var pdf = await _reporteService.GenerarPdfReciboEmpleadoAsync(detailId, userId);

            return File(pdf, "application/pdf", $"recibo_{detailId}.pdf");
        }

        [Authorize(Roles = "Admin")]
        [HttpGet("banco/{id:int}")]
        public async Task<IActionResult> GenerarLoteBanco(int id)
        {
            var txt = await _reporteService.GenerarTxtBancoEmpresaAsync(id, GetCompanyIdFromToken());

            return File(
                txt,
                "text/plain",
                $"lote_banco_{id}.txt"
            );
        }

    }
}
