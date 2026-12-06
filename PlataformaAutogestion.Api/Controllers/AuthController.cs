using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PlataformaAutogestion.Application.Models.Request;
using PlataformaAutogestion.Domain.Interfaces;
using PlataformaAutogestion.Infrastructure.Services;
using System.Security.Claims;

namespace PlataformaAutogestion.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private const string MfaScheme = "MfaBearer";

        private readonly IAuthService _authService;

        public AuthController(IAuthService authService)
        {
            _authService = authService;
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login(LoginRequest request)
        {
            var result = await _authService.LoginAsync(
                request.UserName,
                request.Password);

            return Ok(new { token = result.Token, mfaRequired = result.MfaRequired, mfaSetupRequired = result.MfaSetupRequired });
        }

        // Solo con el token temporal de configuración: genera el secreto y devuelve la URI para el QR.
        [HttpPost("mfa/setup")]
        [Authorize(AuthenticationSchemes = MfaScheme)]
        public async Task<IActionResult> MfaSetup()
        {
            if (GetMfaPurpose() != AuthService.MfaPurposeSetup)
                return Unauthorized();

            var result = await _authService.MfaSetupAsync(GetMfaUserId());
            return Ok(new { otpAuthUri = result.OtpAuthUri, secret = result.Secret });
        }

        // Valida el código de 6 dígitos y recién ahí entrega el JWT real.
        [HttpPost("mfa/verify")]
        [Authorize(AuthenticationSchemes = MfaScheme)]
        public async Task<IActionResult> MfaVerify(MfaVerifyRequest request)
        {
            var purpose = GetMfaPurpose();
            if (purpose != AuthService.MfaPurposeSetup && purpose != AuthService.MfaPurposeVerify)
                return Unauthorized();

            var token = await _authService.MfaVerifyAsync(
                GetMfaUserId(),
                request.Code,
                purpose == AuthService.MfaPurposeSetup);

            return Ok(new { token });
        }

        private string? GetMfaPurpose() => User.FindFirstValue(AuthService.MfaPurposeClaim);

        private int GetMfaUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        // Piso de tiempo de la respuesta: un correo registrado tarda más (token, mail) que uno desconocido, y esa diferencia
        // también serviría para saber si existe. Todas las respuestas tardan al menos esto (si el proveedor de correo tarda
        // más, la diferencia sigue siendo visible).
        private static readonly TimeSpan ForgotPasswordMinDuration = TimeSpan.FromMilliseconds(1500);

        [HttpPost("forgot-password")]
        [EnableRateLimiting("forgot")]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request)
        {
            var timer = System.Diagnostics.Stopwatch.StartNew();
            await _authService.ForgotPasswordAsync(request.Email);

            var remaining = ForgotPasswordMinDuration - timer.Elapsed;
            if (remaining > TimeSpan.Zero)
                await Task.Delay(remaining);

            return Ok(new { message = "Si el correo está registrado, te enviamos un link para restablecer la contraseña." });
        }

        [HttpPost("reset-password")]
        public async Task<IActionResult> ResetPassword(ResetPasswordRequest request)
        {
            await _authService.ResetPasswordAsync(request.Email, request.Token, request.NewPassword);
            return Ok(new { message = "Tu contraseña fue actualizada correctamente." });
        }
    }
}