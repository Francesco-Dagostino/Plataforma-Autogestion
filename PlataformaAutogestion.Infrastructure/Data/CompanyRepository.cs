using Microsoft.EntityFrameworkCore;
using PlataformaAutogestion.Domain.Entities;
using PlataformaAutogestion.Domain.Interfaces;
using System;
using System.Collections.Generic;
using System.Text;

namespace PlataformaAutogestion.Infrastructure.Data
{
    public class CompanyRepository : BaseRepository<Company>, ICompanyRepository
    {
        private readonly ApplicationDbContext _context;

        public CompanyRepository(ApplicationDbContext context) : base(context)
        {
            _context = context;
        }

        public async Task<bool> CuitExistsAsync(long cuit, int? excludeId = null)
        {
            return await _context.Companys.AnyAsync(c => c.Cuit == cuit && c.Id != excludeId);
        }

        public async Task<bool> HasRelatedDataAsync(int id)
        {
            // Ignora filtros de tenant: el SuperAdmin no pertenece a ninguna empresa
            return await _context.Users.IgnoreQueryFilters().AnyAsync(u => u.IdCompany == id)
                || await _context.Workdays.IgnoreQueryFilters().AnyAsync(w => w.IdCompany == id)
                || await _context.Liquidations.IgnoreQueryFilters().AnyAsync(l => l.IdCompany == id)
                || await _context.Details.IgnoreQueryFilters().AnyAsync(d => d.IdCompany == id)
                || await _context.Cargos.IgnoreQueryFilters().AnyAsync(c => c.IdCompany == id)
                || await _context.RateHistories.IgnoreQueryFilters().AnyAsync(r => r.IdCompany == id);
        }
    }
}
