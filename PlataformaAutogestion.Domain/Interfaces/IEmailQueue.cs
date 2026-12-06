namespace PlataformaAutogestion.Domain.Interfaces
{
    // Cola de correos salientes: quien pide un envío no espera al proveedor de correo (ni se entera si falla).
    public interface IEmailQueue
    {
        // Encola el correo. false si no se pudo encolar (cola cerrada).
        bool TryEnqueue(string to, string subject, string htmlBody);
    }
}
