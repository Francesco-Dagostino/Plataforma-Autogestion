using System.ComponentModel.DataAnnotations;

namespace PlataformaAutogestion.Domain.Entities
{
    // Puesto o categoría de la empresa. Es la única fuente del valor hora que se le paga a quien lo ocupa.
    public class Cargo
    {
        public int Id { get; set; }

        [Required]
        public int IdCompany { get; set; }

        public Company Company { get; set; } = null!;

        [Required]
        [MaxLength(100)]
        public string Nombre { get; set; } = string.Empty;

        // Categoría dentro del convenio colectivo (texto libre).
        [MaxLength(100)]
        public string? Categoria { get; set; }

        [Required]
        [Range(typeof(decimal), "0.01", "999999999")]
        public decimal ValorHora { get; set; }

        // Valor hora en feriados y fines de semana. Si es null se paga el doble del valor hora normal.
        [Range(typeof(decimal), "0.01", "999999999")]
        public decimal? ValorHoraFeriado { get; set; }

        // Baja lógica: un cargo con historial no se borra.
        public bool IsActive { get; set; } = true;

        public List<User> users { get; set; } = new();

        public Cargo() { }
    }
}
