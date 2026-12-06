using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text;

namespace PlataformaAutogestion.Application.Models.Request
{
    public class UserCreateByAdminRequest
    {
        [Required]
        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        [MaxLength(150)]
        public string Email { get; set; } = string.Empty;

        [Required]
        [MaxLength(50)]
        public string UserName { get; set; } = string.Empty;

        [Required]
        [MinLength(6)]
        [MaxLength(100)]
        public string Password { get; set; } = string.Empty;

        [Required]
        [Range(10000000000L, 99999999999L, ErrorMessage = "El CUIL debe tener 11 dígitos")]
        public long Cuil { get; set; }

        [Required]
        [Range(typeof(DateTime), "1950-01-01", "2100-12-31", ErrorMessage = "La fecha de ingreso no es válida")]
        public DateTime FechaIngreso { get; set; }

        [Required]
        [Range(1, int.MaxValue, ErrorMessage = "Elegí un cargo")]
        public int IdCargo { get; set; }

        [MaxLength(30)]
        public string? Legajo { get; set; }

        [MaxLength(100)]
        public string? ObraSocial { get; set; }
    }
}
