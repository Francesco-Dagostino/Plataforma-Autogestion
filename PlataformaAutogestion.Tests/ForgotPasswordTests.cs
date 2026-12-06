using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PlataformaAutogestion.Domain.Entities;
using PlataformaAutogestion.Domain.Interfaces;
using PlataformaAutogestion.Infrastructure.Services;
using Xunit;
using static PlataformaAutogestion.Domain.Enums.QuestionState;

namespace PlataformaAutogestion.Tests
{
    public class FakeResetRepo : IPasswordResetRepository
    {
        public List<PasswordResetToken> Tokens { get; } = new();
        public Task AddAsync(PasswordResetToken token) { Tokens.Add(token); return Task.CompletedTask; }
        public Task<PasswordResetToken?> GetByTokenHashAsync(string tokenHash) => Task.FromResult(Tokens.FirstOrDefault(t => t.TokenHash == tokenHash));
        public Task UpdateAsync(PasswordResetToken token) => Task.CompletedTask;
        public Task InvalidateAllForUserAsync(int userId) => Task.CompletedTask;
    }

    public class FakeEmailQueue : IEmailQueue
    {
        public List<(string To, string Subject, string Body)> Queued { get; } = new();
        public bool TryEnqueue(string to, string subject, string htmlBody) { Queued.Add((to, subject, htmlBody)); return true; }
    }

    public class FakeEmail : IEmailService
    {
        public int FailFirst { get; set; }
        public List<(string To, string Body)> Sent { get; } = new();
        public Task SendEmailAsync(string to, string subject, string htmlBody)
        {
            if (FailFirst-- > 0) throw new InvalidOperationException("El proveedor de correo no responde");
            Sent.Add((to, htmlBody));
            return Task.CompletedTask;
        }
    }

    // "Olvidé mi contraseña" es un endpoint público: no puede revelar qué correos están registrados.
    public class ForgotPasswordTests
    {
        private readonly FakeUserRepo _users = new();
        private readonly FakeCompanyRepo _companies = new();
        private readonly FakeResetRepo _resets = new();
        private readonly FakeEmailQueue _email = new();
        private readonly AuthService _service;

        public ForgotPasswordTests()
        {
            _companies.Items.Add(new Company { Id = 1, Name = "Activa", IsActive = true });
            _companies.Items.Add(new Company { Id = 2, Name = "Inactiva", IsActive = false });
            _users.Items.Add(new User { Id = 1, Name = "Ema <b>", Email = "ema@example.com", UserName = "ema", IdCompany = 1, IsActive = true, role = Roles.Empleado });
            _users.Items.Add(new User { Id = 2, Name = "Baja", Email = "baja@example.com", UserName = "baja", IdCompany = 1, IsActive = false, role = Roles.Empleado });
            _users.Items.Add(new User { Id = 3, Name = "EmpresaOff", Email = "off@example.com", UserName = "off", IdCompany = 2, IsActive = true, role = Roles.Empleado });

            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Mfa:EncryptionKey"] = Convert.ToBase64String(Enumerable.Range(1, 32).Select(i => (byte)i).ToArray()),
                ["FrontendUrl"] = "https://app.test"
            }).Build();
            // El contexto de EF no se usa en este flujo.
            _service = new AuthService(null!, Options.Create(new AuthServiceOptions()), _email, _users, _resets, config,
                new MfaSecretProtector(config), _companies, NullLogger<AuthService>.Instance);
        }

        [Theory]
        [InlineData("desconocido@example.com")]
        [InlineData("baja@example.com")]
        [InlineData("off@example.com")]
        public async Task UnCorreoDesconocidoUnUsuarioInactivoOUnaEmpresaInactivaTerminanSinErrorNiCorreo(string correo)
        {
            await _service.ForgotPasswordAsync(correo);

            Assert.Empty(_email.Queued);
            Assert.Empty(_resets.Tokens);
        }

        [Fact]
        public async Task UnCorreoRegistradoTerminaSinErrorYEnviaElLinkConElNombreEscapado()
        {
            await _service.ForgotPasswordAsync("ema@example.com");

            var (to, _, body) = Assert.Single(_email.Queued);
            Assert.Equal("ema@example.com", to);
            Assert.Contains("https://app.test/reset-password?token=", body);
            Assert.DoesNotContain("<b>", body);
            Assert.Contains("Ema &lt;b&gt;", body);
            Assert.Single(_resets.Tokens);
        }

        [Fact]
        public async Task ElCorreoSeEncolaYElPedidoNoEsperaAlProveedor()
        {
            await _service.ForgotPasswordAsync("ema@example.com");
            await _service.ForgotPasswordAsync("desconocido@example.com");

            // Solo el registrado encola; el envío real lo hace el worker (ver EmailQueueWorkerTests).
            Assert.Single(_email.Queued);
            Assert.Single(_resets.Tokens);
        }
    }

    public class EmailQueueWorkerTests
    {
        private static (EmailQueue, EmailQueueWorker, FakeEmail) Build()
        {
            var email = new FakeEmail();
            var services = new ServiceCollection();
            services.AddSingleton<IEmailService>(email);
            var provider = services.BuildServiceProvider();
            var queue = new EmailQueue(NullLogger<EmailQueue>.Instance);
            return (queue, new EmailQueueWorker(queue, provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<EmailQueueWorker>.Instance), email);
        }

        private static async Task EsperarAsync(Func<bool> condicion)
        {
            for (var i = 0; i < 200 && !condicion(); i++) await Task.Delay(25);
            Assert.True(condicion(), "El worker no procesó la cola a tiempo.");
        }

        [Fact]
        public async Task ElWorkerEnviaLosCorreosEncolados()
        {
            var (queue, worker, email) = Build();
            await worker.StartAsync(CancellationToken.None);

            Assert.True(queue.TryEnqueue("a@example.com", "Asunto", "<p>uno</p>"));
            Assert.True(queue.TryEnqueue("b@example.com", "Asunto", "<p>dos</p>"));
            await EsperarAsync(() => email.Sent.Count == 2);
            await worker.StopAsync(CancellationToken.None);

            Assert.Equal(new[] { "a@example.com", "b@example.com" }, email.Sent.Select(x => x.To));
        }

        [Fact]
        public async Task UnProveedorQueFallaNoMataAlWorkerNiPropagaLaExcepcion()
        {
            var (queue, worker, email) = Build();
            email.FailFirst = 1;
            await worker.StartAsync(CancellationToken.None);

            queue.TryEnqueue("falla@example.com", "Asunto", "<p>uno</p>");
            queue.TryEnqueue("anda@example.com", "Asunto", "<p>dos</p>");
            await EsperarAsync(() => email.Sent.Count == 1);
            await worker.StopAsync(CancellationToken.None);

            Assert.Equal("anda@example.com", Assert.Single(email.Sent).To);
        }

        [Fact]
        public void UnaColaLlenaDescartaLosCorreosNuevosSinLanzar()
        {
            var queue = new EmailQueue(NullLogger<EmailQueue>.Instance);
            for (var i = 0; i < EmailQueue.Capacity + 20; i++)
                queue.TryEnqueue("x@example.com", "Asunto", "<p>x</p>");

            var guardados = 0;
            while (queue.Reader.TryRead(out _)) guardados++;
            Assert.Equal(EmailQueue.Capacity, guardados);
        }
    }
}
