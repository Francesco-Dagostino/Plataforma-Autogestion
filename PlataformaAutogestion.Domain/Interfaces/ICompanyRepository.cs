using PlataformaAutogestion.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace PlataformaAutogestion.Domain.Interfaces
{
    public interface ICompanyRepository : IBaseRepository<Company>
    {
        Task<bool> HasRelatedDataAsync(int id);

        // true si otra empresa (distinta de excludeId) ya usa ese CUIT.
        Task<bool> CuitExistsAsync(long cuit, int? excludeId = null);
    }
}
