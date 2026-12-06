using PlataformaAutogestion.Domain.Entities;

namespace PlataformaAutogestion.Domain.Interfaces
{
    public interface IConceptoLiquidacionRepository : IBaseRepository<ConceptoLiquidacion>
    {
        Task<List<ConceptoLiquidacion>> GetAllByCompanyAsync(int companyId);
        // Borra todos los conceptos de la empresa (se usa al eliminar una empresa vacía).
        Task DeleteAllByCompanyAsync(int companyId);
    }
}
