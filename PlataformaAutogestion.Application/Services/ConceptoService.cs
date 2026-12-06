using PlataformaAutogestion.Application.Interfaces;
using PlataformaAutogestion.Application.Models;
using PlataformaAutogestion.Application.Models.Request;
using PlataformaAutogestion.Domain.Entities;
using PlataformaAutogestion.Domain.Enums;
using PlataformaAutogestion.Domain.Exceptions;
using PlataformaAutogestion.Domain.Interfaces;

namespace PlataformaAutogestion.Application.Services
{
    public class ConceptoService : IConceptoService
    {
        // Horas normales y feriado no se pueden desactivar: sin ellas no hay con qué pagar las jornadas.
        private static readonly int[] Obligatorios = { ConceptoLiquidacion.CodigoHorasNormales, ConceptoLiquidacion.CodigoHorasFeriado };
        // Códigos que interpreta el motor: conservan su tipo.
        private static readonly int[] DeSistema = { 100, 110, 120, 121, 130, 140, 150, 160, 180 };

        private readonly IConceptoLiquidacionRepository _repository;

        public ConceptoService(IConceptoLiquidacionRepository repository)
        {
            _repository = repository;
        }

        public async Task<List<ConceptoDTO>> GetAllByCompanyAsync(int companyId)
        {
            var items = await _repository.GetAllByCompanyAsync(companyId);
            return items.Select(ConceptoDTO.FromEntity).ToList();
        }

        public async Task<ConceptoDTO> CreateAsync(ConceptoRequest request, int companyId)
        {
            Validate(request, request.Codigo);

            var existing = await _repository.GetAllByCompanyAsync(companyId);
            if (existing.Any(c => c.Codigo == request.Codigo))
                throw new OperationNotAllowedException("Ya existe un concepto con ese código.");

            var concepto = new ConceptoLiquidacion { IdCompany = companyId, Codigo = request.Codigo, IsActive = true };
            Apply(concepto, request);
            await _repository.AddAsync(concepto);
            return ConceptoDTO.FromEntity(concepto);
        }

        public async Task<ConceptoDTO> UpdateAsync(int id, ConceptoRequest request, int companyId)
        {
            var concepto = await GetOwnedAsync(id, companyId);
            Validate(request, concepto.Codigo);
            Apply(concepto, request);
            await _repository.UpdateAsync(concepto);
            return ConceptoDTO.FromEntity(concepto);
        }

        public async Task SetActiveAsync(int id, bool isActive, int companyId)
        {
            var concepto = await GetOwnedAsync(id, companyId);
            if (!isActive && Obligatorios.Contains(concepto.Codigo))
                throw new OperationNotAllowedException("Las horas normales y de feriado no se pueden desactivar.");
            concepto.IsActive = isActive;
            await _repository.UpdateAsync(concepto);
        }

        private async Task<ConceptoLiquidacion> GetOwnedAsync(int id, int companyId)
        {
            var concepto = await _repository.GetByIdAsync(id) ?? throw new EntityNotFoundException("Concepto", id);
            if (concepto.IdCompany != companyId) throw new ForbiddenException();
            return concepto;
        }

        private static void Validate(ConceptoRequest r, int codigo)
        {
            if (r.Porcentaje.HasValue && r.MontoFijo.HasValue)
                throw new OperationNotAllowedException("Cargá un porcentaje o un monto fijo, no los dos.");
            if (r.BaseCalculo == BaseCalculo.Fijo && (!r.MontoFijo.HasValue || r.Porcentaje.HasValue))
                throw new OperationNotAllowedException("Un concepto de monto fijo necesita el monto y no lleva porcentaje.");
            if (r.BaseCalculo != BaseCalculo.Fijo && r.MontoFijo.HasValue)
                throw new OperationNotAllowedException("El monto fijo solo se usa cuando el concepto se calcula como \"Monto fijo\".");
            if (r.BaseMinima.HasValue && r.BaseMaxima.HasValue && r.BaseMinima > r.BaseMaxima)
                throw new OperationNotAllowedException("La base mínima no puede ser mayor que el tope.");
            if ((r.BaseMinima.HasValue || r.BaseMaxima.HasValue) && r.Tipo != TipoConcepto.Descuento && r.Tipo != TipoConcepto.ContribucionPatronal)
                throw new OperationNotAllowedException("El mínimo y el tope de base solo aplican a descuentos y contribuciones.");
            if ((r.Tipo == TipoConcepto.Remunerativo || r.Tipo == TipoConcepto.NoRemunerativo) && r.BaseCalculo != BaseCalculo.Horas
                && r.BaseCalculo != BaseCalculo.RemuneracionHoras && r.BaseCalculo != BaseCalculo.Fijo)
                throw new OperationNotAllowedException("Un haber solo puede calcularse sobre las horas o como monto fijo.");
            if ((r.Tipo == TipoConcepto.Descuento || r.Tipo == TipoConcepto.ContribucionPatronal) && r.BaseCalculo != BaseCalculo.BrutoRemunerativo
                && r.BaseCalculo != BaseCalculo.TotalHaberes && r.BaseCalculo != BaseCalculo.Fijo)
                throw new OperationNotAllowedException("Un descuento o contribución se calcula sobre el bruto remunerativo, el total de haberes o un monto fijo.");
            if (DeSistema.Contains(codigo) && r.Tipo != TipoConcepto.Remunerativo)
                throw new OperationNotAllowedException("Ese código lo usa el motor de liquidación y debe ser remunerativo.");
            if (DeSistema.Contains(codigo) && r.MontoFijo.HasValue)
                throw new OperationNotAllowedException("Ese código lo usa el motor de liquidación y solo admite porcentaje.");
            if ((codigo == 100 || codigo == 110 || codigo == 120 || codigo == 121 || codigo == 140 || codigo == 150 || codigo == 160 || codigo == 180) && r.BaseCalculo != BaseCalculo.Horas)
                throw new OperationNotAllowedException("Los conceptos de horas, licencias y SAC se calculan sobre las horas trabajadas.");
            if (codigo == ConceptoLiquidacion.CodigoAntiguedad && r.BaseCalculo != BaseCalculo.RemuneracionHoras)
                throw new OperationNotAllowedException("La antigüedad se calcula sobre la remuneración por horas.");
        }

        private static void Apply(ConceptoLiquidacion c, ConceptoRequest r)
        {
            c.Descripcion = r.Descripcion.Trim();
            c.Tipo = r.Tipo;
            c.Porcentaje = r.Porcentaje;
            c.MontoFijo = r.MontoFijo;
            c.BaseCalculo = r.BaseCalculo;
            c.BaseMinima = r.BaseMinima;
            c.BaseMaxima = r.BaseMaxima;
        }
    }
}
