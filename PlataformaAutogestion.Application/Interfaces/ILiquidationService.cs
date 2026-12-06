using PlataformaAutogestion.Application.Models.Request;
using PlataformaAutogestion.Application.Models.Response;
using PlataformaAutogestion.Domain.Entities;
using System.Threading.Tasks;

namespace PlataformaAutogestion.Application.Interfaces
{
    public interface ILiquidationService
    {
        // Vista previa de los recibos del período, sin guardar.
        Task<LiquidacionCierreResponse> SimularLiquidacionResumenAsync(int companyId, LiquidationRequest request);
        Task<Liquidation> CerrarMesAsync(int companyId, LiquidationRequest request);
        // Aguinaldo (SAC): vista previa, cierre y consulta del semestre.
        Task<LiquidacionCierreResponse> SimularSacAsync(int companyId, SacRequest request);
        Task<Liquidation> CerrarSacAsync(int companyId, SacRequest request);
        Task<LiquidacionCierreResponse> GetSacAsync(int companyId, int anio, int semestre);
        Task<LiquidacionCierreResponse> GetCierreMesAsync(int companyId, int month, int year);

        Task DeleteCierreMesAsync(int companyId, int liquidationId);
    }
}