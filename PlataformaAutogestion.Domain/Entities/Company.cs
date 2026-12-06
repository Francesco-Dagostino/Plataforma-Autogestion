using System.ComponentModel.DataAnnotations;

namespace PlataformaAutogestion.Domain.Entities
{
    public class Company
    {
        public int Id { get; set; }

        [Required]
        [MaxLength(150)]
        public string Name { get; set; } = string.Empty;

        [Required]
        [Range(10000000000L, 99999999999L, ErrorMessage = "El CUIT debe tener 11 dígitos")]
        public long Cuit { get; set; }

        [Required]
        public DateTime DateHigh { get; set; }

        // Baja lógica: conserva usuarios y registros para consulta del SuperAdmin.
        public bool IsActive { get; set; } = true;

        // Permite al Admin entrar en modo de solo lectura cuando la empresa está desactivada.
        public bool HistoryAccessEnabled { get; set; }

        // LEGADO: ya no se usa para calcular nada (el valor hora sale del Cargo, congelado en cada Workday).
        // Las columnas se conservan solo como origen de la migración de datos de las jornadas viejas.
        public decimal ParameterSystem { get; set; }

        // LEGADO: ver ParameterSystem.
        public decimal? HolidayHourlyRate { get; set; }

        // Horas ordinarias por día: lo que excede cada jornada se liquida como hora extra (conceptos 120 y 121).
        [Range(typeof(decimal), "1", "24")]
        public decimal HorasOrdinariasDia { get; set; } = 8;

        // Datos legales del empleador para el recibo de sueldo.
        [MaxLength(200)]
        public string? Domicilio { get; set; }

        [MaxLength(150)]
        public string? ActividadPrincipal { get; set; }

        // Texto libre, ej. "CCT 130/75 Comercio".
        [MaxLength(150)]
        public string? ConvenioColectivo { get; set; }

        // Tipo de empleador (define las alícuotas de contribuciones). Texto libre hasta definir el catálogo.
        [MaxLength(100)]
        public string? TipoEmpleador { get; set; }

        [MaxLength(200)]
        public string? LugarDePago { get; set; }

        // Máximo de horas que un empleado puede declarar en un solo día.
        [Required]
        [Range(typeof(decimal), "0.5", "24", ErrorMessage = "El tope diario debe estar entre 0,5 y 24 horas.")]
        public decimal DailyHoursLimit { get; set; } = 12;

        // Secreto TOTP del QR de fichaje, cifrado con MfaSecretProtector. Se genera la primera vez que se pide el QR
        // y nunca sale de la API.
        [MaxLength(200)]
        public string? FichajeSecret { get; set; }

        public List<Liquidation> liquidations { get; set; } = new();
        public List<User> users { get; set; } = new();
        public List<Workday> workdays { get; set; } = new();
        public List<DetailLiquidation> detailLiquidations { get; set; } = new();
        public List<Cargo> cargos { get; set; } = new();

        public Company() { }
    }
}
