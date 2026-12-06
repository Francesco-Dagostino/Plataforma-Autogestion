using Microsoft.EntityFrameworkCore;
using PlataformaAutogestion.Domain.Entities;
using PlataformaAutogestion.Domain.Interfaces;
using System;
using System.Collections.Generic;
using System.Text;

namespace PlataformaAutogestion.Infrastructure.Data
{
    public class DetailLiquidationRepository : BaseRepository<DetailLiquidation>, IDetailLiquidationRepositoy
    {
        private readonly ApplicationDbContext _context;
        public DetailLiquidationRepository(ApplicationDbContext context) : base(context)
        {
            _context = context;
        }

        public async Task<List<DetailLiquidation>> GetByUserAsync(int userId)
        {
            return await _context.Details
                .Include(d => d.Liquidation)
                .Include(d => d.Lineas)
                .Where(d => d.IdUser == userId)
                .Where(d => d.Liquidation.IsClosed)
                .OrderByDescending(d => d.Liquidation.LiquidationDate)
                .ToListAsync();
        }

        public async Task<DetailLiquidation?> GetByIdWithLiquidationAsync(int id)
        {
            return await _context.Details
                .Include(d => d.Liquidation)
                .FirstOrDefaultAsync(d => d.Id == id);
        }

        public async Task<List<DetailLiquidation>> GetByLiquidationAsync(int idLiquidation, int idCompany)
        {
            return await _context.Details
                .Include(d => d.Liquidation)
                .Include(d => d.Lineas)
                .Where(d => d.IdLiquidation == idLiquidation && d.IdCompany == idCompany)
                .ToListAsync();
        }
    }
}
