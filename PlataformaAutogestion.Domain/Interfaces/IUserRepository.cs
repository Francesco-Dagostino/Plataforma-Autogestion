using PlataformaAutogestion.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace PlataformaAutogestion.Domain.Interfaces
{
    public interface IUserRepository : IBaseRepository<User>
    {
        Task<User?> GetByUserNameAsync(string userName);
        Task<User?> GetByEmailAsync(string email);
        Task<List<User>> GetAllByCompanyAsync(int companyId);
        Task<User?> GetByIdWithDetailsAsync(int id);
        Task<bool> HasRelatedDataAsync(int id);
        Task<bool> CuilExistsInCompanyAsync(int companyId, long cuil, int? excludeUserId = null);

        // Anti-replay atómico del fichaje: avanza UltimoPasoFichaje solo si es nulo o menor al paso. false = ya estaba usado.
        Task<bool> TryAvanzarPasoFichajeAsync(int userId, long paso);
    }
}
