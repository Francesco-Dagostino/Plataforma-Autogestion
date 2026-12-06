using Microsoft.EntityFrameworkCore;
using PlataformaAutogestion.Domain.Entities;
using PlataformaAutogestion.Domain.Enums;
using PlataformaAutogestion.Domain.Interfaces;
using System;
using System.Collections.Generic;
using System.Text;

namespace PlataformaAutogestion.Infrastructure.Data
{
    public class LiquidationRepository : BaseRepository<Liquidation>, ILiquidationRepository
    {
        public readonly ApplicationDbContext _context;
        public LiquidationRepository(ApplicationDbContext context) : base(context)
        {
            _context = context;
        }

        public async Task<List<Liquidation>> GetAllByCompanyAsync(int companyId)
        {
            return await _context.Set<Liquidation>()
                 .Include(l => l.detailLiquidations)
                 .Where(l => l.IdCompany == companyId)
                 .ToListAsync();
        }

        public async Task<bool> ExistsLiquidationForPeriodAsync(int companyId, int month, int year, TipoLiquidacion tipo = TipoLiquidacion.Mensual)
        {
            return await _context.Set<Liquidation>()
                .AnyAsync(l => l.IdCompany == companyId
                            && l.Tipo == tipo
                            && l.LiquidationDate.Month == month
                            && l.LiquidationDate.Year == year);
        }

        public async Task<Liquidation?> GetByPeriodAsync(int companyId, int month, int year, TipoLiquidacion tipo = TipoLiquidacion.Mensual)
        {
            return await _context.Set<Liquidation>()
                .Include(l => l.detailLiquidations)
                    .ThenInclude(d => d.Lineas)
                .Include(l => l.detailLiquidations)
                    .ThenInclude(d => d.User)
                .FirstOrDefaultAsync(l =>
                    l.IdCompany == companyId &&
                    l.Tipo == tipo &&
                    l.LiquidationDate.Month == month &&
                    l.LiquidationDate.Year == year &&
                    l.IsClosed == true);
        }

        public async Task<List<Liquidation>> GetMensualesCerradasEnRangoAsync(int companyId, DateTime desdeUtc, DateTime hastaUtc)
        {
            return await _context.Set<Liquidation>()
                .Include(l => l.detailLiquidations)
                .Where(l => l.IdCompany == companyId && l.Tipo == TipoLiquidacion.Mensual && l.IsClosed
                         && l.LiquidationDate >= desdeUtc && l.LiquidationDate <= hastaUtc)
                .ToListAsync();
        }

        public async Task<Liquidation?> GetByIdWithDetailsAsync(int id)
        {
            // Trae todo lo que necesita el PDF del recibo: empresa, renglones, empleado y su cargo.
            return await _context.Set<Liquidation>()
                .Include(l => l.Company)
                .Include(l => l.detailLiquidations)
                    .ThenInclude(d => d.Lineas)
                .Include(l => l.detailLiquidations)
                    .ThenInclude(d => d.User)
                        .ThenInclude(u => u.Cargo)
                .AsSplitQuery()
                .FirstOrDefaultAsync(l => l.Id == id);
        }

        public async Task<Liquidation?> GetByIdWithDetailsForCompanyAsync(int id, int companyId)
        {
            // IgnoreQueryFilters porque el filtro por empresa depende del token; acá la empresa se valida por parámetro.
            // También ignora los filtros de los Include (Details, User, Cargo), por eso se refiltra por empresa a mano.
            return await _context.Set<Liquidation>()
                .IgnoreQueryFilters()
                .Include(l => l.Company)
                .Include(l => l.detailLiquidations.Where(detail => detail.IdCompany == companyId))
                    .ThenInclude(d => d.Lineas)
                .Include(l => l.detailLiquidations.Where(detail => detail.IdCompany == companyId))
                    .ThenInclude(d => d.User)
                        .ThenInclude(u => u.Cargo)
                .AsSplitQuery()
                .FirstOrDefaultAsync(l => l.Id == id && l.IdCompany == companyId);
        }

        public async Task<bool> HasConformidadAsync(int liquidationId)
        {
            return await _context.Details.AnyAsync(d => d.IdLiquidation == liquidationId && d.ConformidadEmpleado != null);
        }

        public async Task DeleteWithDetailsAsync(Liquidation liquidation)
        {
            var details = await _context.Set<DetailLiquidation>()
                .Where(d => d.IdLiquidation == liquidation.Id)
                .ToListAsync();

            var detailIds = details.Select(d => d.Id).ToList();
            var lineas = await _context.Set<ReciboLinea>()
                .Where(l => detailIds.Contains(l.IdDetailLiquidation))
                .ToListAsync();
            _context.Set<ReciboLinea>().RemoveRange(lineas);

            _context.Set<DetailLiquidation>().RemoveRange(details);
            _context.Set<Liquidation>().Remove(liquidation);

            await _context.SaveChangesAsync();
        }
    }
}
