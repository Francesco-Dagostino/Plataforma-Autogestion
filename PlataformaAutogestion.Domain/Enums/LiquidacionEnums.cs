namespace PlataformaAutogestion.Domain.Enums
{
    public enum TipoConcepto
    {
        Remunerativo,
        NoRemunerativo,
        Descuento,
        ContribucionPatronal
    }

    // Una liquidación es la mensual de haberes o el aguinaldo (SAC) de un semestre.
    public enum TipoLiquidacion
    {
        Mensual = 0,
        Sac = 1
    }

    // Sobre qué se calcula el concepto.
    public enum BaseCalculo
    {
        // Horas trabajadas por su valor hora congelado (conceptos 100, 110, 120 y 121).
        Horas,
        // Suma de los conceptos por hora (100 a 121) y de licencias pagas (140 a 160), sin antigüedad.
        RemuneracionHoras,
        // Total de conceptos remunerativos (base de aportes y contribuciones).
        BrutoRemunerativo,
        // Remunerativo más no remunerativo.
        TotalHaberes,
        // Monto fijo, sin base.
        Fijo
    }
}
