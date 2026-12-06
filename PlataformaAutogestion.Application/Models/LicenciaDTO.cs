using PlataformaAutogestion.Domain.Entities;
using PlataformaAutogestion.Domain.Enums;

namespace PlataformaAutogestion.Application.Models
{
    public class LicenciaDTO
    {
        public int Id { get; set; }
        public int IdUser { get; set; }
        public string? NombreEmpleado { get; set; }
        public TipoLicencia Tipo { get; set; }
        public DateTime Desde { get; set; }
        public DateTime Hasta { get; set; }
        public int Dias { get; set; }
        public EstadoLicencia Estado { get; set; }
        public string? Motivo { get; set; }
        public string? MotivoRechazo { get; set; }
        public DateTime FechaSolicitud { get; set; }
        public DateTime? FechaResolucion { get; set; }

        public static LicenciaDTO FromEntity(Licencia l) => new()
        {
            Id = l.Id, IdUser = l.IdUser, NombreEmpleado = l.Usuario?.Name, Tipo = l.Tipo, Desde = l.Desde, Hasta = l.Hasta,
            Dias = l.Dias, Estado = l.Estado, Motivo = l.Motivo, MotivoRechazo = l.MotivoRechazo,
            FechaSolicitud = l.FechaSolicitud, FechaResolucion = l.FechaResolucion
        };
    }
}
