using PlataformaAutogestion.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace PlataformaAutogestion.Domain.Interfaces
{
    public interface IDetailLiquidationRepositoy : IBaseRepository<DetailLiquidation>
    {
        Task<List<DetailLiquidation>> GetByUserAsync(int UserId);
        // Recibo con su liquidación (sin renglones), para validar estado y dueño antes de la conformidad.
        Task<DetailLiquidation?> GetByIdWithLiquidationAsync(int id);
        Task<List<DetailLiquidation>> GetByLiquidationAsync(int idLiquidation, int idCompany);
    }
}
