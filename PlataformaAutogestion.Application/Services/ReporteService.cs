using PlataformaAutogestion.Application.Interfaces;
using PlataformaAutogestion.Domain.Exceptions;
using PlataformaAutogestion.Domain.Interfaces;
using PlataformaAutogestion.Domain.Entities;
using QuestPDF.Infrastructure;
using System.Globalization;
using System.Text;

namespace PlataformaAutogestion.Application.Services
{
    public class ReporteService : IReporteService
    {
        private readonly ILiquidationRepository _liquidationRepository;
        private readonly IDetailLiquidationRepositoy _detailLiquidationRepository;

        public ReporteService(ILiquidationRepository liquidationRepository, IDetailLiquidationRepositoy detailLiquidationRepository)
        {
            _liquidationRepository = liquidationRepository;
            _detailLiquidationRepository = detailLiquidationRepository;
            QuestPDF.Settings.License = LicenseType.Community;
        }

        public async Task<byte[]> GenerarPdfRecibosEmpresaAsync(int liquidationId, int companyId)
        {
            var liquidation = await _liquidationRepository.GetByIdWithDetailsForCompanyAsync(liquidationId, companyId)
                ?? throw new EntityNotFoundException("Liquidation", liquidationId);

            return GenerateLiquidationPdf(liquidation);
        }

        private static byte[] GenerateLiquidationPdf(Liquidation liquidation)
        {

            if (liquidation.detailLiquidations == null || !liquidation.detailLiquidations.Any())
                throw new InvalidOperationException("La liquidación no tiene detalles para generar recibos.");

            return ReciboPdfGenerator.Generar(liquidation, liquidation.detailLiquidations.ToList());
        }

        public async Task<byte[]> GenerarPdfReciboEmpleadoAsync(int detailId, int userId)
        {
            var detail = await _detailLiquidationRepository.GetByIdAsync(detailId);
            if (detail == null || detail.IdUser != userId)
                throw new EntityNotFoundException("Recibo", detailId);

            var liquidation = await _liquidationRepository.GetByIdWithDetailsAsync(detail.IdLiquidation)
                ?? throw new EntityNotFoundException("Liquidation", detail.IdLiquidation);

            if (!liquidation.IsClosed)
                throw new InvalidOperationException("El recibo solo está disponible para liquidaciones cerradas.");

            var employeeDetail = liquidation.detailLiquidations
                .SingleOrDefault(item => item.Id == detailId && item.IdUser == userId)
                ?? throw new EntityNotFoundException("Recibo", detailId);

            return ReciboPdfGenerator.Generar(liquidation, new List<DetailLiquidation> { employeeDetail });
        }

        public async Task<byte[]> GenerarTxtBancoEmpresaAsync(int liquidationId, int companyId)
        {
            var liquidation = await _liquidationRepository.GetByIdWithDetailsForCompanyAsync(liquidationId, companyId)
                ?? throw new EntityNotFoundException("Liquidation", liquidationId);

            return GenerateBankTxt(liquidation);
        }

        private static byte[] GenerateBankTxt(Liquidation liquidation)
        {

            if (liquidation.detailLiquidations == null || !liquidation.detailLiquidations.Any())
                throw new InvalidOperationException("La liquidación no tiene detalles para generar el lote bancario.");

            var sb = new StringBuilder();
            sb.AppendLine("CBU;Nombre;Monto");

            foreach (var detalle in liquidation.detailLiquidations)
            {
                var cbuFicticio = $"000{detalle.IdUser:D17}";
                var nombre = detalle.User?.Name ?? "N/A";
                var monto = detalle.Amount.ToString("0.00", CultureInfo.InvariantCulture);

                sb.AppendLine($"{cbuFicticio};{nombre};{monto}");
            }

            return Encoding.UTF8.GetBytes(sb.ToString());
        }
    }
}
