using PlataformaAutogestion.Domain.Entities;

namespace PlataformaAutogestion.Domain.Interfaces
{
    public interface ICargoRepository : IBaseRepository<Cargo>
    {
        Task<List<Cargo>> GetAllByCompanyAsync(int companyId);
        Task<bool> HasActiveUsersAsync(int cargoId);
    }
}
