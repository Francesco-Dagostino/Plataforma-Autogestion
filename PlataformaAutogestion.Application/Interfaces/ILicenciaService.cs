using PlataformaAutogestion.Application.Models;
using PlataformaAutogestion.Application.Models.Request;
using PlataformaAutogestion.Domain.Enums;

namespace PlataformaAutogestion.Application.Interfaces
{
    public interface ILicenciaService
    {
        // Empleado
        Task<LicenciaDTO> SolicitarAsync(int userId, int companyId, LicenciaRequest request);
        Task<List<LicenciaDTO>> GetMisAsync(int userId, int companyId);
        Task CancelarAsync(int id, int userId);
        Task<SaldoVacacionesDTO> GetSaldoAsync(int userId, int companyId, int? anio);

        // Admin (siempre acotado a su empresa)
        Task<List<LicenciaDTO>> GetByCompanyAsync(int companyId, EstadoLicencia? estado, int? userId);
        Task AprobarAsync(int id, int companyId);
        Task RechazarAsync(int id, int companyId, string motivoRechazo);
        Task<List<SaldoVacacionesDTO>> GetSaldosEmpresaAsync(int companyId, int? anio);
    }
}
