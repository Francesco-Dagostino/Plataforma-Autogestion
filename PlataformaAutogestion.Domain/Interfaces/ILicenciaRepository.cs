using PlataformaAutogestion.Domain.Entities;
using PlataformaAutogestion.Domain.Enums;

namespace PlataformaAutogestion.Domain.Interfaces
{
    public interface ILicenciaRepository : IBaseRepository<Licencia>
    {
        // Todas las del empleado dentro de su empresa, las más recientes primero.
        Task<List<Licencia>> GetByUserAsync(int userId, int companyId);
        // Las de la empresa, filtrables por estado y por empleado (con el nombre del empleado).
        Task<List<Licencia>> GetByCompanyAsync(int companyId, EstadoLicencia? estado, int? userId);
        // Pendientes o aprobadas del empleado que se pisan con el rango (inclusive).
        Task<List<Licencia>> GetActivasQueSePisanAsync(int userId, int companyId, DateTime desde, DateTime hasta, int? excluirId = null);
        // Pendientes o aprobadas del empleado que tocan el año (para el saldo de vacaciones).
        Task<List<Licencia>> GetActivasDelAnioAsync(int userId, int companyId, int anio);
        // Pendientes de la empresa que tocan el rango (impiden cerrar el mes).
        Task<List<Licencia>> GetPendientesEnRangoAsync(int companyId, DateTime desde, DateTime hasta);
        // Aprobadas de la empresa que tocan el rango (las usa la liquidación).
        Task<List<Licencia>> GetAprobadasEnRangoAsync(int companyId, DateTime desde, DateTime hasta);
    }
}
