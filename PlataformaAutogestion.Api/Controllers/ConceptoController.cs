using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PlataformaAutogestion.Application.Interfaces;
using PlataformaAutogestion.Application.Models.Request;

namespace PlataformaAutogestion.Api.Controllers
{
    // ABM de conceptos de liquidación de la empresa del Admin (haberes, descuentos y contribuciones).
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Admin")]
    public class ConceptoController : ControllerBase
    {
        private readonly IConceptoService _service;

        public ConceptoController(IConceptoService service)
        {
            _service = service;
        }

        private int CompanyId => int.Parse(User.FindFirst("IdCompany")!.Value);

        [HttpGet]
        public async Task<IActionResult> GetAll() => Ok(await _service.GetAllByCompanyAsync(CompanyId));

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] ConceptoRequest request) =>
            Ok(await _service.CreateAsync(request, CompanyId));

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, [FromBody] ConceptoRequest request) =>
            Ok(await _service.UpdateAsync(id, request, CompanyId));

        [HttpPut("{id:int}/estado")]
        public async Task<IActionResult> SetActive(int id, [FromBody] ConceptoActiveRequest request)
        {
            await _service.SetActiveAsync(id, request.IsActive, CompanyId);
            return NoContent();
        }
    }

    public class ConceptoActiveRequest
    {
        public bool IsActive { get; set; }
    }
}
