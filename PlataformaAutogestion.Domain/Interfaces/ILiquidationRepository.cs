using PlataformaAutogestion.Domain.Entities;
using PlataformaAutogestion.Domain.Enums;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace PlataformaAutogestion.Domain.Interfaces
{
    public interface ILiquidationRepository : IBaseRepository<Liquidation>
    {
        Task<List<Liquidation>> GetAllByCompanyAsync(int companyId);
        // Las búsquedas por mes y año filtran por Tipo (por defecto la mensual): el SAC de junio comparte fecha con la mensual de junio.
        Task<bool> ExistsLiquidationForPeriodAsync(int companyId, int month, int year, TipoLiquidacion tipo = TipoLiquidacion.Mensual);
        Task<Liquidation?> GetByPeriodAsync(int companyId, int month, int year, TipoLiquidacion tipo = TipoLiquidacion.Mensual);
        // Mensuales cerradas cuyo mes cae en el rango (con sus recibos, sin renglones): base del SAC.
        Task<List<Liquidation>> GetMensualesCerradasEnRangoAsync(int companyId, DateTime desdeUtc, DateTime hastaUtc);
        Task<Liquidation?> GetByIdWithDetailsAsync(int id);
        Task<Liquidation?> GetByIdWithDetailsForCompanyAsync(int id, int companyId);
        Task<bool> HasConformidadAsync(int liquidationId);
        Task DeleteWithDetailsAsync(Liquidation liquidation);

    }
}
