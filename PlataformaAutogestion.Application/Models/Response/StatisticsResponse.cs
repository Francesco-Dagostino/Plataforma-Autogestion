namespace PlataformaAutogestion.Application.Models.Response
{
    public class EmployeeStatisticsResponse
    {
        public int IdUser { get; set; }
        public string Name { get; set; } = string.Empty;
        public decimal ApprovedHours { get; set; }
        public decimal PendingHours { get; set; }
        public decimal RejectedHours { get; set; }
        public int ApprovedDays { get; set; }
        // Promedio de horas aprobadas por día trabajado.
        public decimal AverageHoursPerDay { get; set; }
        // Aprobadas sobre las resueltas (aprobadas + rechazadas), en porcentaje; null si no hay resueltas.
        public decimal? ApprovalRate { get; set; }
        // "Haberes por horas": horas aprobadas por el valor hora congelado de cada jornada. NO incluye antigüedad, recargos de
        // horas extra, no remunerativos ni contribuciones patronales; el neto real sale del cierre de la liquidación.
        public decimal Cost { get; set; }
        // Porcentaje del costo total del período.
        public decimal CostShare { get; set; }
    }

    public class DailyStatisticsResponse
    {
        public string Date { get; set; } = string.Empty;
        public decimal ApprovedHours { get; set; }
        public decimal PendingHours { get; set; }
        public decimal RejectedHours { get; set; }
    }

    public class StatisticsResponse
    {
        public int Month { get; set; }
        public int Year { get; set; }
        public decimal TotalApprovedHours { get; set; }
        public decimal TotalPendingHours { get; set; }
        public decimal TotalRejectedHours { get; set; }
        public decimal TotalCost { get; set; }
        public decimal? ApprovalRate { get; set; }
        public List<EmployeeStatisticsResponse> Employees { get; set; } = new();
        public List<DailyStatisticsResponse> Daily { get; set; } = new();
    }
}
