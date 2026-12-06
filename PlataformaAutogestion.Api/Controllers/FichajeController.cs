using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PlataformaAutogestion.Application.Interfaces;

namespace PlataformaAutogestion.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class FichajeController : ControllerBase
    {
        private readonly IFichajeCodeService _fichajeCodes;

        public FichajeController(IFichajeCodeService fichajeCodes)
        {
            _fichajeCodes = fichajeCodes;
        }

        // QR del fichador de la empresa (la del token). El código rota cada 30 s: el front pide uno nuevo antes de que venza.
        // Nunca se devuelve el secreto, solo la URL con el código vigente.
        [Authorize(Roles = "Admin")]
        [HttpGet("qr")]
        public async Task<IActionResult> GetQr()
        {
            var companyId = int.Parse(User.FindFirst("IdCompany")!.Value);
            return Ok(await _fichajeCodes.GenerarQrAsync(companyId));
        }
    }
}
