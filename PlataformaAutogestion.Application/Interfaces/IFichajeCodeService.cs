using PlataformaAutogestion.Application.Models;

namespace PlataformaAutogestion.Application.Interfaces
{
    // Códigos TOTP de 30 s del QR de fichaje de cada empresa.
    public interface IFichajeCodeService
    {
        // Código vigente de la empresa (genera su secreto la primera vez) y la URL que va en el QR.
        Task<FichajeQrDTO> GenerarQrAsync(int companyId);

        // Valido (con su paso TOTP, tolerancia de ±1 paso), Vencido (un código de la empresa de hace unos minutos) o Invalido.
        Task<FichajeCodigoResultado> ValidarCodigoAsync(int companyId, string codigo);
    }
}
