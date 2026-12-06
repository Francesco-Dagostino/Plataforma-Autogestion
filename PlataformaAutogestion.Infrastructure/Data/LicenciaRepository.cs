using Microsoft.EntityFrameworkCore;
using PlataformaAutogestion.Domain.Entities;
using PlataformaAutogestion.Domain.Enums;
using PlataformaAutogestion.Domain.Interfaces;

namespace PlataformaAutogestion.Infrastructure.Data
{
    public class LicenciaRepository : BaseRepository<Licencia>, ILicenciaRepository
    {
        private readonly ApplicationDbContext _context;

        public LicenciaRepository(ApplicationDbContext context) : base(context)
        {
            _context = context;
        }

        public async Task<List<Licencia>> GetByUserAsync(int userId, int companyId)
        {
            return await _context.Licencias
                .Where(l => l.IdUser == userId && l.IdCompany == companyId)
                .OrderByDescending(l => l.Desde)
                .ToListAsync();
        }

        public async Task<List<Licencia>> GetByCompanyAsync(int companyId, EstadoLicencia? estado, int? userId)
        {
            var query = _context.Licencias.Include(l => l.Usuario).Where(l => l.IdCompany == companyId);
            if (estado.HasValue) query = query.Where(l => l.Estado == estado.Value);
            if (userId.HasValue) query = query.Where(l => l.IdUser == userId.Value);
            return await query.OrderByDescending(l => l.FechaSolicitud).ToListAsync();
        }

        public async Task<List<Licencia>> GetActivasQueSePisanAsync(int userId, int companyId, DateTime desde, DateTime hasta, int? excluirId = null)
        {
            return await _context.Licencias
                .Where(l => l.IdUser == userId && l.IdCompany == companyId
                         && (l.Estado == EstadoLicencia.Pendiente || l.Estado == EstadoLicencia.Aprobada)
                         && l.Desde <= hasta && l.Hasta >= desde
                         && (excluirId == null || l.Id != excluirId))
                .ToListAsync();
        }

        public async Task<List<Licencia>> GetActivasDelAnioAsync(int userId, int companyId, int anio)
        {
            var inicio = DateTime.SpecifyKind(new DateTime(anio, 1, 1), DateTimeKind.Utc);
            var fin = DateTime.SpecifyKind(new DateTime(anio, 12, 31), DateTimeKind.Utc);
            return await GetActivasQueSePisanAsync(userId, companyId, inicio, fin);
        }

        public async Task<List<Licencia>> GetPendientesEnRangoAsync(int companyId, DateTime desde, DateTime hasta)
        {
            return await _context.Licencias
                .Where(l => l.IdCompany == companyId && l.Estado == EstadoLicencia.Pendiente && l.Desde <= hasta && l.Hasta >= desde)
                .ToListAsync();
        }

        public async Task<List<Licencia>> GetAprobadasEnRangoAsync(int companyId, DateTime desde, DateTime hasta)
        {
            return await _context.Licencias
                .Where(l => l.IdCompany == companyId && l.Estado == EstadoLicencia.Aprobada && l.Desde <= hasta && l.Hasta >= desde)
                .ToListAsync();
        }
    }
}
