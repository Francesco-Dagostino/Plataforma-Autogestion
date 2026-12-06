namespace PlataformaAutogestion.Application.Models
{
    public class FichajeQrDTO
    {
        // URL del front que se codifica en el QR: {FrontendUrl}/fichar?c={idCompany}&t={codigo}.
        public string Url { get; set; } = string.Empty;

        // Instante (UTC) en que vence el código actual: el front tiene que pedir otro antes.
        public DateTime ExpiraEn { get; set; }

        // Segundos que le quedan al código según el reloj del servidor: el front no tiene que fiarse del reloj de la tablet.
        public int SegundosRestantes { get; set; }
    }

    public enum FichajeCodigoEstado
    {
        Valido,
        // Fue un código bueno hace un rato (QR viejo): no es un intento de adivinar, no cuenta para el bloqueo.
        Vencido,
        Invalido
    }

    public record FichajeCodigoResultado(FichajeCodigoEstado Estado, long? Paso = null);

    public class FichajeResponseDTO
    {
        public string IdWorkday { get; set; } = string.Empty;

        // "Entrada" o "Salida".
        public string Tipo { get; set; } = string.Empty;

        // Instante (UTC) en que quedó registrada la fichada.
        public DateTime Hora { get; set; }

        // Solo en la salida: horas de la jornada.
        public decimal? HoursWorked { get; set; }
    }
}
