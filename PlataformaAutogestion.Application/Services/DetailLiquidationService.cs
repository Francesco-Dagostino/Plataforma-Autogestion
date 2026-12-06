using PlataformaAutogestion.Application.Interfaces;
using PlataformaAutogestion.Application.Models;
using PlataformaAutogestion.Domain.Exceptions;
using PlataformaAutogestion.Domain.Interfaces;
using System;
using System.Collections.Generic;
using System.Text;

namespace PlataformaAutogestion.Application.Services
{
    public class DetailLiquidationService : IDetailLiquidationService
    {
        private readonly IDetailLiquidationRepositoy _detailLiquidationRepository;

        public DetailLiquidationService(IDetailLiquidationRepositoy detailLiquidationRepository)
        {
            _detailLiquidationRepository = detailLiquidationRepository;
        }

        public async Task<List<DetailLiquidationDTO>> GetByUserAsync(int userId)
        {
            var details = await _detailLiquidationRepository.GetByUserAsync(userId);
            return details.Select(DetailLiquidationDTO.FromEntity).ToList();
        }

        public async Task<List<DetailLiquidationDTO>> GetByLiquidationAsync(int idLiquidation, int idCompany)
        {
            var details = await _detailLiquidationRepository.GetByLiquidationAsync(idLiquidation, idCompany);
            return details.Select(DetailLiquidationDTO.FromEntity).ToList();
        }

        public async Task<DateTime> DarConformidadAsync(int detailId, int userId)
        {
            var detail = await _detailLiquidationRepository.GetByIdWithLiquidationAsync(detailId);
            // Un recibo ajeno se informa como inexistente para no revelar que existe.
            if (detail == null || detail.IdUser != userId)
                throw new EntityNotFoundException("Recibo", detailId);

            if (!detail.Liquidation.IsClosed)
                throw new InvalidOperationException("Solo se puede dar conformidad a recibos de liquidaciones cerradas.");

            // Idempotente: si ya dio conformidad se conserva la fecha original.
            if (!detail.ConformidadEmpleado.HasValue)
            {
                detail.ConformidadEmpleado = DateTime.UtcNow;
                await _detailLiquidationRepository.UpdateAsync(detail);
            }

            return detail.ConformidadEmpleado.Value;
        }
    }
}
