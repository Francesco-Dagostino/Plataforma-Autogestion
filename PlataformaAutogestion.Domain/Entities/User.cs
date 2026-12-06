using System.ComponentModel.DataAnnotations;
using static PlataformaAutogestion.Domain.Enums.QuestionState;

namespace PlataformaAutogestion.Domain.Entities;

public class User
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
    [MaxLength(255)]
    public string Password { get; set; } = string.Empty;

    [Required]
    public DateTime CreationDate { get; set; }

    [Required]
    public Roles role { get; set; }

    // Baja lógica: conserva el historial de jornadas y liquidaciones del empleado.
    public bool IsActive { get; set; } = true;

    // MFA (TOTP): obligatorio para el SuperAdmin. El secreto se guarda en Base32.
    [MaxLength(255)]
    public string? MfaSecret { get; set; }

    public bool MfaEnabled { get; set; } = false;

    // Datos laborales para el recibo de sueldo.
    // CUIL de 11 dígitos (se valida el dígito verificador en el servicio).
    [Range(10000000000L, 99999999999L, ErrorMessage = "El CUIL debe tener 11 dígitos")]
    public long? Cuil { get; set; }

    // Base de antigüedad, vacaciones e indemnización.
    public DateTime? FechaIngreso { get; set; }

    [MaxLength(30)]
    public string? Legajo { get; set; }

    [MaxLength(100)]
    public string? ObraSocial { get; set; }

    public Modalidades Modalidad { get; set; } = Modalidades.Jornalizado;

    // Último paso TOTP (30 s) del QR de fichaje que usó este empleado: evita reutilizar el mismo QR (anti-replay).
    public long? UltimoPasoFichaje { get; set; }

    public int? IdCargo { get; set; }

    public Cargo? Cargo { get; set; }

    public int? IdCompany { get; set; }

    public Company? Company { get; set; }

    public List<DetailLiquidation> detailLiquidations { get; set; } = new();
    public List<Workday> workdays { get; set; } = new();

    public User() { }
}