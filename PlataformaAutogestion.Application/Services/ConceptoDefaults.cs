using PlataformaAutogestion.Domain.Entities;
using PlataformaAutogestion.Domain.Enums;

namespace PlataformaAutogestion.Application.Services
{
    // Precarga de conceptos de cada empresa (tabla de la Fase 3 del plan). Los porcentajes de la tabla del plan se
    // respetan; los que el plan NO da quedan vacíos e inactivos: los completa el admin con su contador/convenio.
    // El mismo listado está replicado en SQL (migración, deploy/supabase-migrations.sql y seeds).
    public static class ConceptoDefaults
    {
        public static List<ConceptoLiquidacion> For(int companyId)
        {
            ConceptoLiquidacion C(int codigo, string desc, TipoConcepto tipo, BaseCalculo baseCalculo, decimal? pct, bool active) => new()
            {
                IdCompany = companyId, Codigo = codigo, Descripcion = desc, Tipo = tipo, BaseCalculo = baseCalculo, Porcentaje = pct, IsActive = active
            };

            return new List<ConceptoLiquidacion>
            {
                C(100, "Horas normales", TipoConcepto.Remunerativo, BaseCalculo.Horas, null, true),
                C(110, "Horas feriado / fin de semana", TipoConcepto.Remunerativo, BaseCalculo.Horas, null, true),
                // 120: recargo del 50% sobre el valor hora en días hábiles. 121: horas extra en feriado o fin de semana, que se
                // pagan al valor de feriado ya congelado en la jornada (el doble por defecto = el 100%), sin recargo adicional.
                C(120, "Horas extra 50%", TipoConcepto.Remunerativo, BaseCalculo.Horas, 50, true),
                C(121, "Horas extra 100%", TipoConcepto.Remunerativo, BaseCalculo.Horas, null, true),
                // Licencias pagas (Fase 5): importe = días del período x valor diario de la licencia (horas ordinarias x valor hora del cargo, congelado al aprobar).
                // Otra licencia no se paga. Desactivar uno de estos conceptos deja esa licencia sin pagar.
                C(140, "Vacaciones", TipoConcepto.Remunerativo, BaseCalculo.Horas, null, true),
                C(150, "Licencia por enfermedad", TipoConcepto.Remunerativo, BaseCalculo.Horas, null, true),
                C(160, "Licencia por estudio", TipoConcepto.Remunerativo, BaseCalculo.Horas, null, true),
                // Aguinaldo: 50% de la mejor remuneración mensual del semestre (Ley 23.041). El 50% lo fija la ley: el concepto solo se
                // activa o desactiva; sin él no se puede liquidar el SAC.
                C(180, "SAC (Ley 23.041)", TipoConcepto.Remunerativo, BaseCalculo.Horas, null, true),
                // 1% por año completo de antigüedad (ejemplo del plan): confirmar contra el convenio de la empresa.
                C(130, "Antigüedad", TipoConcepto.Remunerativo, BaseCalculo.RemuneracionHoras, 1, true),
                C(200, "Jubilación (SIPA, Ley 24.241)", TipoConcepto.Descuento, BaseCalculo.BrutoRemunerativo, 11, true),
                C(210, "Ley 19.032 (PAMI)", TipoConcepto.Descuento, BaseCalculo.BrutoRemunerativo, 3, true),
                C(220, "Obra social (Ley 23.660)", TipoConcepto.Descuento, BaseCalculo.BrutoRemunerativo, 3, true),
                // Opcional, según convenio: sin porcentaje ni activación hasta que el admin lo configure.
                C(230, "Cuota sindical", TipoConcepto.Descuento, BaseCalculo.BrutoRemunerativo, null, false),
                // Contribuciones patronales: A CONFIRMAR CON EL CONTADOR (dependen del tipo de empleador). Solo "OS 6%" figura en el plan.
                C(300, "Contribución SIPA", TipoConcepto.ContribucionPatronal, BaseCalculo.BrutoRemunerativo, null, false),
                C(301, "Contribución PAMI", TipoConcepto.ContribucionPatronal, BaseCalculo.BrutoRemunerativo, null, false),
                C(302, "Contribución Fondo Nacional de Empleo", TipoConcepto.ContribucionPatronal, BaseCalculo.BrutoRemunerativo, null, false),
                C(303, "Contribución Asignaciones Familiares", TipoConcepto.ContribucionPatronal, BaseCalculo.BrutoRemunerativo, null, false),
                C(304, "Contribución Obra social", TipoConcepto.ContribucionPatronal, BaseCalculo.BrutoRemunerativo, 6, true),
                C(305, "ART (Riesgos del trabajo)", TipoConcepto.ContribucionPatronal, BaseCalculo.BrutoRemunerativo, null, false),
            };
        }
    }
}
