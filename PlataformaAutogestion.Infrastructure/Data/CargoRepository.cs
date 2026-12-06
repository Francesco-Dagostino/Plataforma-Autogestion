using Microsoft.EntityFrameworkCore;
using PlataformaAutogestion.Domain.Entities;
using PlataformaAutogestion.Domain.Interfaces;

namespace PlataformaAutogestion.Infrastructure.Data
{
    public class CargoRepository : BaseRepository<Cargo>, ICargoRepository
    {
        private readonly ApplicationDbContext _context;

        public CargoRepository(ApplicationDbContext context) : base(context)
        {
            _context = context;
        }

        public async Task<List<Cargo>> GetAllByCompanyAsync(int companyId)
        {
            return await _context.Cargos
                .Where(c => c.IdCompany == companyId)
                .OrderBy(c => c.Nombre)
                .ToListAsync();
        }

        public async Task<bool> HasActiveUsersAsync(int cargoId)
        {
            return await _context.Users.AnyAsync(u => u.IdCargo == cargoId && u.IsActive);
        }
    }
}
