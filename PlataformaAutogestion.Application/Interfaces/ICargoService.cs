using PlataformaAutogestion.Application.Models;
using PlataformaAutogestion.Application.Models.Request;

namespace PlataformaAutogestion.Application.Interfaces
{
    public interface ICargoService
    {
        Task<List<CargoDTO>> GetAllByCompanyAsync(int companyId);
        Task<CargoDTO> CreateAsync(CargoRequest request, int companyId, int? userId, string? userName);
        Task<CargoDTO> UpdateAsync(int id, CargoRequest request, int companyId, int? userId, string? userName);
        Task SetActiveAsync(int id, bool isActive, int companyId);
    }
}
