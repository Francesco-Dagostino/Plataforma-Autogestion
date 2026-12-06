using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using OtpNet;
using PlataformaAutogestion.Application.Interfaces;
using PlataformaAutogestion.Application.Models;
using PlataformaAutogestion.Domain.Exceptions;
using PlataformaAutogestion.Domain.Interfaces;

namespace PlataformaAutogestion.Infrastructure.Services
{
    // Mismo esquema TOTP que el MFA (Otp.NET, SHA-1, 6 dígitos, 30 s), pero con un secreto por empresa:
    // se genera la primera vez que el Admin pide el QR, se guarda cifrado con MfaSecretProtector y no sale de la API.
    public class FichajeCodeService : IFichajeCodeService
    {
        public const int StepSeconds = 30;

        private readonly ICompanyRepository _companyRepository;
        private readonly MfaSecretProtector _protector;
        private readonly IConfiguration _configuration;
        private readonly TimeProvider _time;
        private readonly bool _isDevelopment;

        // Cuántos pasos hacia atrás todavía se reconocen como "un QR vencido" (20 pasos = 10 minutos).
        private const int PasosVencidos = 20;

        public FichajeCodeService(ICompanyRepository companyRepository, MfaSecretProtector protector, IConfiguration configuration, TimeProvider? time = null, IHostEnvironment? environment = null)
        {
            _isDevelopment = environment?.IsDevelopment() ?? false;
            _companyRepository = companyRepository;
            _protector = protector;
            _configuration = configuration;
            _time = time ?? TimeProvider.System;
        }

        // true si FrontendUrl sirve para el QR: URL absoluta https que no sea localhost (un celular no la podría abrir).
        public static bool FrontendUrlEsValida(string? frontendUrl) =>
            Uri.TryCreate(frontendUrl, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && !uri.IsLoopback
            && !string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase);

        public async Task<FichajeQrDTO> GenerarQrAsync(int companyId)
        {
            var frontendUrl = _configuration["FrontendUrl"];
            // Sin valor por defecto: en Development sale de appsettings.Development.json; fuera de Development tiene que ser una URL https pública.
            if (string.IsNullOrWhiteSpace(frontendUrl) || (!_isDevelopment && !FrontendUrlEsValida(frontendUrl)))
                throw new OperationNotAllowedException("Falta configurar FrontendUrl en el servidor (URL https pública del front, no localhost): sin eso el QR no se puede generar.");
            frontendUrl = frontendUrl.TrimEnd('/');

            var company = await _companyRepository.GetByIdAsync(companyId)
                ?? throw new EntityNotFoundException("Company", companyId);

            if (string.IsNullOrEmpty(company.FichajeSecret))
            {
                company.FichajeSecret = _protector.Protect(Base32Encoding.ToString(KeyGeneration.GenerateRandomKey(20)));
                await _companyRepository.UpdateAsync(company);
            }

            // El reloj se lee una sola vez: código, paso y vencimiento salen del mismo instante.
            var ahora = _time.GetUtcNow();
            var codigo = BuildTotp(company.FichajeSecret).ComputeTotp(ahora.UtcDateTime);
            var paso = ahora.ToUnixTimeSeconds() / StepSeconds;
            var expiraEn = DateTimeOffset.FromUnixTimeSeconds((paso + 1) * StepSeconds);

            return new FichajeQrDTO
            {
                Url = $"{frontendUrl}/fichar?c={companyId}&t={codigo}",
                ExpiraEn = DateTime.SpecifyKind(expiraEn.UtcDateTime, DateTimeKind.Utc),
                SegundosRestantes = (int)Math.Ceiling((expiraEn - ahora).TotalSeconds)
            };
        }

        public async Task<FichajeCodigoResultado> ValidarCodigoAsync(int companyId, string codigo)
        {
            var company = await _companyRepository.GetByIdAsync(companyId);
            // Sin secreto todavía: nadie pidió nunca el QR, no hay código que pueda ser válido.
            if (company == null || string.IsNullOrEmpty(company.FichajeSecret) || string.IsNullOrWhiteSpace(codigo))
                return new FichajeCodigoResultado(FichajeCodigoEstado.Invalido);

            var totp = BuildTotp(company.FichajeSecret);
            var ahora = _time.GetUtcNow().UtcDateTime;
            var limpio = codigo.Trim();

            if (totp.VerifyTotp(ahora, limpio, out var paso, new VerificationWindow(previous: 1, future: 1)))
                return new FichajeCodigoResultado(FichajeCodigoEstado.Valido, paso);

            // Falla la ventana normal pero fue un código de esta empresa hace unos minutos: un QR vencido.
            return totp.VerifyTotp(ahora, limpio, out _, new VerificationWindow(previous: PasosVencidos, future: 0))
                ? new FichajeCodigoResultado(FichajeCodigoEstado.Vencido)
                : new FichajeCodigoResultado(FichajeCodigoEstado.Invalido);
        }

        private Totp BuildTotp(string storedSecret) =>
            new(Base32Encoding.ToBytes(_protector.Unprotect(storedSecret)), step: StepSeconds);
    }
}
