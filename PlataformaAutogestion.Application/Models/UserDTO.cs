using PlataformaAutogestion.Domain.Entities;
using System.ComponentModel.DataAnnotations;
using static PlataformaAutogestion.Domain.Enums.QuestionState;

namespace PlataformaAutogestion.Application.Models
{
    public class UserDTO
    {
        public int Id { get; set; }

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
        public DateTime CreationDate { get; set; }

        [Required]
        public Roles Role { get; set; }

        public int? IdCompany { get; set; }

        // Datos laborales (recibo de sueldo).
        public long? Cuil { get; set; }
        public DateTime? FechaIngreso { get; set; }
        public string? Legajo { get; set; }
        public string? ObraSocial { get; set; }
        public Modalidades Modalidad { get; set; }
        public int? IdCargo { get; set; }
        public string? CargoNombre { get; set; }

        public static UserDTO FromEntity(User user) => new UserDTO
        {
            Id = user.Id,
            Name = user.Name,
            Email = user.Email,
            UserName = user.UserName,
            CreationDate = user.CreationDate,
            Role = user.role,
            IdCompany = user.IdCompany,
            Cuil = user.Cuil,
            FechaIngreso = user.FechaIngreso,
            Legajo = user.Legajo,
            ObraSocial = user.ObraSocial,
            Modalidad = user.Modalidad,
            IdCargo = user.IdCargo,
            CargoNombre = user.Cargo?.Nombre
        };
    }
}