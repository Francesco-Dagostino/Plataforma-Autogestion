using Microsoft.EntityFrameworkCore;
using PlataformaAutogestion.Domain.Entities;
using PlataformaAutogestion.Domain.Interfaces;

namespace PlataformaAutogestion.Infrastructure.Data
{
    public class ConceptoLiquidacionRepository : BaseRepository<ConceptoLiquidacion>, IConceptoLiquidacionRepository
    {
        private readonly ApplicationDbContext _context;

        public ConceptoLiquidacionRepository(ApplicationDbContext context) : base(context)
        {
            _context = context;
        }

        public async Task DeleteAllByCompanyAsync(int companyId)
        {
            await _context.Conceptos.IgnoreQueryFilters().Where(c => c.IdCompany == companyId).ExecuteDeleteAsync();
        }

        public async Task<List<ConceptoLiquidacion>> GetAllByCompanyAsync(int companyId)
        {
            return await _context.Conceptos
                .Where(c => c.IdCompany == companyId)
                .OrderBy(c => c.Codigo)
                .ToListAsync();
        }
    }
}
