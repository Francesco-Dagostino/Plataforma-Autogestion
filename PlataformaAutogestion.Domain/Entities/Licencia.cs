using System.ComponentModel.DataAnnotations;
using PlataformaAutogestion.Domain.Enums;

namespace PlataformaAutogestion.Domain.Entities
{
    // Licencia o vacaciones de un empleado. El empleado la solicita y el admin de su empresa la aprueba o rechaza.
    public class Licencia
    {
        public int Id { get; set; }

        [Required]
        public int IdCompany { get; set; }

        public Company Company { get; set; } = null!;

        [Required]
        public int IdUser { get; set; }

        public User Usuario { get; set; } = null!;

        public TipoLicencia Tipo { get; set; }

        // Fechas inclusivas (día calendario), guardadas en UTC a medianoche.
        public DateTime Desde { get; set; }

        public DateTime Hasta { get; set; }

        // Días corridos entre Desde y Hasta, ambos incluidos (se calcula al solicitar).
        public int Dias { get; set; }

        // Valor de un día de licencia (horas ordinarias x valor hora del cargo), congelado al aprobar.
        public decimal ValorDiarioAplicado { get; set; }

        public EstadoLicencia Estado { get; set; } = EstadoLicencia.Pendiente;

        // Lo escribe el empleado al solicitar.
        [MaxLength(250)]
        public string? Motivo { get; set; }

        [MaxLength(250)]
        public string? MotivoRechazo { get; set; }

        public DateTime FechaSolicitud { get; set; }

        // Cuándo se aprobó, rechazó o canceló.
        public DateTime? FechaResolucion { get; set; }

        public Licencia() { }
    }
}
