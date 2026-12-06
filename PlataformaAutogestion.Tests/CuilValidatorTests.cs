using PlataformaAutogestion.Domain.Security;
using Xunit;

namespace PlataformaAutogestion.Tests
{
    public class CuilValidatorTests
    {
        [Theory]
        [InlineData(20123456786L)]   // 20-12345678-6
        [InlineData(27123456780L)]   // 27-12345678-0 (resto 0 => digito 0)
        [InlineData(20300000208L)]   // CUIL generado por los seeds
        [InlineData(20300000518L)]   // CUIL generado por los seeds
        [InlineData(23123456769L)]   // caso especial: 20-12345676 daria resto 1 => prefijo 23 y digito 9
        [InlineData(23123456734L)]   // caso especial: 27-12345673 daria resto 1 => prefijo 23 y digito 4
        public void AceptaCuilsConDigitoVerificadorCorrecto(long cuil)
        {
            Assert.True(CuilValidator.IsValid(cuil));
        }

        [Theory]
        [InlineData(20123456787L)]   // digito verificador incorrecto
        [InlineData(20123456780L)]
        [InlineData(30123456786L)]   // prefijo de empresa, no de persona
        [InlineData(2012345678L)]    // 10 digitos
        [InlineData(0L)]
        [InlineData(23123456761L)]   // prefijo 23 con digito que no corresponde
        public void RechazaCuilsInvalidos(long cuil)
        {
            Assert.False(CuilValidator.IsValid(cuil));
        }
    }
}
