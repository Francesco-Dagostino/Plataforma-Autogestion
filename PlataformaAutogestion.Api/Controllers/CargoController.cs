using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PlataformaAutogestion.Application.Interfaces;
using PlataformaAutogestion.Application.Models.Request;
using System.Security.Claims;

namespace PlataformaAutogestion.Api.Controllers
{
    // ABM de cargos de la empresa del Admin. El valor hora de cada empleado sale de su cargo.
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Admin")]
    public class CargoController : ControllerBase
    {
        private readonly ICargoService _service;

        public CargoController(ICargoService service)
        {
            _service = service;
        }

        private int CompanyId => int.Parse(User.FindFirst("IdCompany")!.Value);

        private int? CurrentUserId =>
            int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : null;

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            return Ok(await _service.GetAllByCompanyAsync(CompanyId));
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CargoRequest request)
        {
            var cargo = await _service.CreateAsync(request, CompanyId, CurrentUserId, User.Identity?.Name);
            return Ok(cargo);
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, [FromBody] CargoRequest request)
        {
            var cargo = await _service.UpdateAsync(id, request, CompanyId, CurrentUserId, User.Identity?.Name);
            return Ok(cargo);
        }

        [HttpPut("{id:int}/estado")]
        public async Task<IActionResult> SetActive(int id, [FromBody] CargoActiveRequest request)
        {
            await _service.SetActiveAsync(id, request.IsActive, CompanyId);
            return NoContent();
        }
    }

    public class CargoActiveRequest
    {
        public bool IsActive { get; set; }
    }
}
