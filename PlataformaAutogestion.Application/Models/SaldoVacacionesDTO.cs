namespace PlataformaAutogestion.Application.Models
{
    // Saldo de vacaciones de un empleado en un año (días corridos).
    public class SaldoVacacionesDTO
    {
        public int IdUser { get; set; }
        public string? NombreEmpleado { get; set; }
        public int Anio { get; set; }
        // Años completos de antigüedad al 31/12 (null si no hay fecha de ingreso).
        public int? AniosAntiguedad { get; set; }
        // true si se calcula por proporción (ingresó en el año y no llega a 6 meses al 31/12).
        public bool Proporcional { get; set; }
        public int Corresponden { get; set; }
        // Vacaciones aprobadas dentro del año.
        public int Tomados { get; set; }
        // Vacaciones solicitadas y todavía sin resolver.
        public int Pendientes { get; set; }
        public int Disponibles { get; set; }
        // Aclaración para mostrar (sin fecha de ingreso, proporcional, etc.).
        public string? Mensaje { get; set; }
    }
}
