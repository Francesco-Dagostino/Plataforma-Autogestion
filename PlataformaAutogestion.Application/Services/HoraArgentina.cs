namespace PlataformaAutogestion.Application.Services
{
    // Argentina está en UTC-3 todo el año (sin horario de verano). Todo se guarda en UTC; la hora local y el día de
    // la jornada se calculan acá, así no depende de la zona horaria del servidor.
    public static class HoraArgentina
    {
        public static readonly TimeSpan Offset = TimeSpan.FromHours(-3);

        // Instante UTC -> hora de pared argentina (Kind sin especificar).
        public static DateTime ALocal(DateTime utc) =>
            DateTime.SpecifyKind(DateTime.SpecifyKind(utc, DateTimeKind.Utc).Add(Offset), DateTimeKind.Unspecified);

        // Hora de pared argentina -> instante UTC.
        public static DateTime AUtc(DateTime local) =>
            DateTime.SpecifyKind(DateTime.SpecifyKind(local, DateTimeKind.Unspecified).Subtract(Offset), DateTimeKind.Utc);

        // Día de calendario de ese instante, con el mismo formato que la carga manual (medianoche argentina en UTC).
        public static DateTime DiaDeJornada(DateTime utc) => AUtc(ALocal(utc).Date);
    }
}
