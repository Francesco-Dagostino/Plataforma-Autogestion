using Microsoft.EntityFrameworkCore;
using PlataformaAutogestion.Domain.Entities;
using PlataformaAutogestion.Domain.Interfaces;
using System;
using System.Collections.Generic;
using System.Text;

namespace PlataformaAutogestion.Infrastructure.Data
{
    public class UserRepository : BaseRepository<User>, IUserRepository
    {
        private readonly ApplicationDbContext _context;
        public async Task<bool> TryAvanzarPasoFichajeAsync(int userId, long paso)
        {
            // Un solo UPDATE condicionado: de dos pedidos simultáneos con el mismo paso, solo uno modifica la fila.
            var filas = await _context.Users.IgnoreQueryFilters()
                .Where(u => u.Id == userId && (u.UltimoPasoFichaje == null || u.UltimoPasoFichaje < paso))
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.UltimoPasoFichaje, paso));
            return filas == 1;
        }

        public UserRepository(ApplicationDbContext context) : base(context)
        {
            _context = context;
        }

        public async Task<User?> GetByUserNameAsync(string userName)
        {
            // Ignora filtros de tenant porque se llama antes de tener sesión/token
            return await _context.Users
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(u => u.UserName == userName);
        }

        public async Task<User?> GetByEmailAsync(string email)
        {
            // Ignora filtros de tenant porque la recuperación es pública
            return await _context.Users
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(u => u.Email == email);
        }

        public async Task<List<User>> GetAllByCompanyAsync(int companyId)
        {
            return await _context.Users
                .Include(u => u.Cargo)
                .Where(u => u.IdCompany == companyId)
                .ToListAsync();
        }

        public async Task<bool> CuilExistsInCompanyAsync(int companyId, long cuil, int? excludeUserId = null)
        {
            return await _context.Users
                .AnyAsync(u => u.IdCompany == companyId && u.Cuil == cuil && u.Id != excludeUserId);
        }

        public async Task<bool> HasRelatedDataAsync(int id)
        {
            // Ignora filtros de tenant: el SuperAdmin no pertenece a ninguna empresa
            return await _context.Workdays.IgnoreQueryFilters().AnyAsync(w => w.IdUser == id)
                || await _context.Details.IgnoreQueryFilters().AnyAsync(d => d.IdUser == id)
                || await _context.Licencias.IgnoreQueryFilters().AnyAsync(l => l.IdUser == id);
        }

        public async Task<User?> GetByIdWithDetailsAsync(int id)
        {
            return await _context.Users
                .Include(u => u.Company)
                .Include(u => u.workdays)
                .Include(u => u.detailLiquidations)
                .FirstOrDefaultAsync(u => u.Id == id);
        }

    }
}
