using Microsoft.Extensions.Logging;
using PlataformaAutogestion.Domain.Interfaces;
using System.Threading.Channels;

namespace PlataformaAutogestion.Infrastructure.Services
{
    public readonly record struct EmailMessage(string To, string Subject, string Html);

    // Cola en memoria acotada (singleton). Si se llena, el correo nuevo se descarta con un aviso en el log. Limitación: si la
    // API se reinicia con correos en cola, se pierden (para "olvidé mi contraseña", el usuario vuelve a pedirlo).
    public class EmailQueue : IEmailQueue
    {
        public const int Capacity = 100;

        private readonly Channel<EmailMessage> _channel;

        public EmailQueue(ILogger<EmailQueue> logger)
        {
            _channel = Channel.CreateBounded<EmailMessage>(
                new BoundedChannelOptions(Capacity) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true },
                // No se registra el contenido (puede llevar un link de recuperación).
                dropped => logger.LogWarning("La cola de correos está llena ({Capacity}): se descartó un correo.", Capacity));
        }

        public ChannelReader<EmailMessage> Reader => _channel.Reader;

        public bool TryEnqueue(string to, string subject, string htmlBody) =>
            _channel.Writer.TryWrite(new EmailMessage(to, subject, htmlBody));
    }
}
