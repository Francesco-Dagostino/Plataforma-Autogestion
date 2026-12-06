using PlataformaAutogestion.Application.Models;
using PlataformaAutogestion.Application.Models.Request;

namespace PlataformaAutogestion.Application.Interfaces
{
    public interface IConceptoService
    {
        Task<List<ConceptoDTO>> GetAllByCompanyAsync(int companyId);
        Task<ConceptoDTO> CreateAsync(ConceptoRequest request, int companyId);
        Task<ConceptoDTO> UpdateAsync(int id, ConceptoRequest request, int companyId);
        Task SetActiveAsync(int id, bool isActive, int companyId);
    }
}
