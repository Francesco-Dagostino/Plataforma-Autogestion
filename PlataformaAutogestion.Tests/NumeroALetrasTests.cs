using PlataformaAutogestion.Application.Services;
using Xunit;

namespace PlataformaAutogestion.Tests
{
    public class NumeroALetrasTests
    {
        [Theory]
        [InlineData(0, "cero pesos con 00/100")]
        [InlineData(1, "un peso con 00/100")]
        [InlineData(2, "dos pesos con 00/100")]
        [InlineData(10, "diez pesos con 00/100")]
        [InlineData(15, "quince pesos con 00/100")]
        [InlineData(16, "dieciséis pesos con 00/100")]
        [InlineData(21, "veintiún pesos con 00/100")]
        [InlineData(22, "veintidós pesos con 00/100")]
        [InlineData(31, "treinta y un pesos con 00/100")]
        [InlineData(99, "noventa y nueve pesos con 00/100")]
        [InlineData(100, "cien pesos con 00/100")]
        [InlineData(101, "ciento un pesos con 00/100")]
        [InlineData(115, "ciento quince pesos con 00/100")]
        [InlineData(500, "quinientos pesos con 00/100")]
        [InlineData(999, "novecientos noventa y nueve pesos con 00/100")]
        [InlineData(1000, "mil pesos con 00/100")]
        [InlineData(1001, "mil un pesos con 00/100")]
        [InlineData(2000, "dos mil pesos con 00/100")]
        [InlineData(21000, "veintiún mil pesos con 00/100")]
        [InlineData(100000, "cien mil pesos con 00/100")]
        [InlineData(101000, "ciento un mil pesos con 00/100")]
        [InlineData(1000000, "un millón de pesos con 00/100")]
        [InlineData(1000001, "un millón un pesos con 00/100")]
        [InlineData(2000000, "dos millones de pesos con 00/100")]
        [InlineData(21000000, "veintiún millones de pesos con 00/100")]
        [InlineData(1000000000, "mil millones de pesos con 00/100")]
        public void ConvierteEnterosEnLetras(long entero, string esperado)
        {
            Assert.Equal(esperado, NumeroALetras.ImporteEnLetras(entero));
        }

        [Fact]
        public void ConvierteImportesConCentavos()
        {
            Assert.Equal("dos millones trescientos cuarenta y cinco mil seiscientos setenta y ocho pesos con 90/100",
                NumeroALetras.ImporteEnLetras(2345678.90m));
            Assert.Equal("cero pesos con 50/100", NumeroALetras.ImporteEnLetras(0.5m));
            Assert.Equal("un peso con 05/100", NumeroALetras.ImporteEnLetras(1.05m));
            Assert.Equal("seis mil seiscientos cuarenta pesos con 00/100", NumeroALetras.ImporteEnLetras(6640m));
        }

        [Fact]
        public void RedondeaALosCentavos()
        {
            // 0,995 redondea a 1,00 sin dejar "100/100".
            Assert.Equal("un peso con 00/100", NumeroALetras.ImporteEnLetras(0.995m));
            Assert.Equal("diez pesos con 13/100", NumeroALetras.ImporteEnLetras(10.125m));
        }

        [Fact]
        public void RechazaNegativosYDemasiadoGrandes()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => NumeroALetras.ImporteEnLetras(-1m));
            Assert.Throws<ArgumentOutOfRangeException>(() => NumeroALetras.ImporteEnLetras(NumeroALetras.ImporteMaximo + 1m));
        }
    }
}
