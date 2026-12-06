using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PlataformaAutogestion.Domain.Interfaces;

namespace PlataformaAutogestion.Infrastructure.Services
{
    // Envía los correos de la cola uno por uno. Un fallo del proveedor no mata el worker y no se registra el contenido
    // del correo (puede llevar un link de recuperación, que es una credencial).
    public class EmailQueueWorker : BackgroundService
    {
        private readonly EmailQueue _queue;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<EmailQueueWorker> _logger;

        public EmailQueueWorker(EmailQueue queue, IServiceScopeFactory scopeFactory, ILogger<EmailQueueWorker> logger)
        {
            _queue = queue;
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            try
            {
                await foreach (var message in _queue.Reader.ReadAllAsync(stoppingToken))
                {
                    try
                    {
                        using var scope = _scopeFactory.CreateScope();
                        await scope.ServiceProvider.GetRequiredService<IEmailService>().SendEmailAsync(message.To, message.Subject, message.Html);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "No se pudo enviar un correo de la cola.");
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // apagado normal
            }
        }
    }
}
