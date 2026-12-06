using PlataformaAutogestion.Application.Models.Request;
using PlataformaAutogestion.Application.Models.Requests;
using PlataformaAutogestion.Domain.Entities;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Xunit;

namespace PlataformaAutogestion.Tests
{
    [CollectionDefinition("Cultura", DisableParallelization = true)]
    public class CulturaCollection { }

    // Bug de las pruebas de punta a punta: un Range(typeof(decimal), "0.5", ...) interpreta el texto con la cultura del
    // servidor y con una cultura regional española ("0,5") tiraba una excepción (500) en vez de validar.
    [Collection("Cultura")]
    public class CultureTests
    {
        private static void ConCultura(string nombre, Action prueba)
        {
            var anterior = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = new CultureInfo(nombre);
                prueba();
            }
            finally
            {
                (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = anterior;
            }
        }

        private static bool Valida(object obj) => Validator.TryValidateObject(obj, new ValidationContext(obj), new List<ValidationResult>(), validateAllProperties: true);

        [Theory]
        [InlineData("es-AR")]
        [InlineData("en-US")]
        [InlineData("fr-FR")]
        public void LasValidacionesDecimalesNoDependenDeLaCulturaDelServidor(string cultura)
        {
            ConCultura(cultura, () =>
            {
                // Horas de la carga manual: mínimo 0,5.
                Assert.False(Valida(new WorkdayCreateRequest { HoursWorked = 0.25m, DateEntry = new DateTime(2026, 11, 24), MotivoCorreccion = "Motivo" }));
                Assert.True(Valida(new WorkdayCreateRequest { HoursWorked = 0.5m, DateEntry = new DateTime(2026, 11, 24), MotivoCorreccion = "Motivo" }));

                // Cargo.ValorHora y Cargo.ValorHoraFeriado: mínimo 0,01.
                Assert.False(Valida(new Cargo { Nombre = "C", ValorHora = 0.001m, IdCompany = 1 }));
                Assert.False(Valida(new Cargo { Nombre = "C", ValorHora = 10m, ValorHoraFeriado = 0.001m, IdCompany = 1 }));
                Assert.True(Valida(new Cargo { Nombre = "C", ValorHora = 0.01m, ValorHoraFeriado = 0.01m, IdCompany = 1 }));

                // Company.DailyHoursLimit: mínimo 0,5 (entidad y request que lo edita).
                Assert.False(Valida(new Company { Name = "A", Cuit = 30711000001, DateHigh = DateTime.UtcNow, DailyHoursLimit = 0.1m }));
                Assert.True(Valida(new Company { Name = "A", Cuit = 30711000001, DateHigh = DateTime.UtcNow, DailyHoursLimit = 0.5m }));
                Assert.False(Valida(new CompanyDailyLimitRequest { DailyHoursLimit = 0.1m }));
                Assert.True(Valida(new CompanyDailyLimitRequest { DailyHoursLimit = 12m }));
            });
        }

        [Fact]
        public void UnValorFueraDeLosEnumsSeRechazaConUnMensajeClaro()
        {
            var concepto = new ConceptoRequest { Codigo = 500, Descripcion = "X", Tipo = (PlataformaAutogestion.Domain.Enums.TipoConcepto)99, BaseCalculo = PlataformaAutogestion.Domain.Enums.BaseCalculo.Horas };
            Assert.False(Valida(concepto));
            concepto.Tipo = PlataformaAutogestion.Domain.Enums.TipoConcepto.Remunerativo;
            Assert.True(Valida(concepto));
            concepto.BaseCalculo = (PlataformaAutogestion.Domain.Enums.BaseCalculo)99;
            Assert.False(Valida(concepto));

            var usuario = new UserCreateRequest { Name = "N", Email = "n@example.com", UserName = "n", Password = "Clave123", Role = (PlataformaAutogestion.Domain.Enums.QuestionState.Roles)99 };
            Assert.False(Valida(usuario));
            usuario.Role = PlataformaAutogestion.Domain.Enums.QuestionState.Roles.Admin;
            Assert.True(Valida(usuario));

            Assert.False(Valida(new UserUpdateRoleRequest { Role = (PlataformaAutogestion.Domain.Enums.QuestionState.Roles)99 }));
            Assert.True(Valida(new UserUpdateRoleRequest { Role = PlataformaAutogestion.Domain.Enums.QuestionState.Roles.Empleado }));
        }
    }
}
