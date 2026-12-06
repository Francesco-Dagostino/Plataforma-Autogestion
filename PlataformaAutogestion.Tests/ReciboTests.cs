using PlataformaAutogestion.Application.Models;
using PlataformaAutogestion.Application.Services;
using PlataformaAutogestion.Domain.Entities;
using PlataformaAutogestion.Domain.Enums;
using PlataformaAutogestion.Domain.Exceptions;
using PlataformaAutogestion.Domain.Interfaces;
using Xunit;
using static PlataformaAutogestion.Domain.Enums.QuestionState;

namespace PlataformaAutogestion.Tests
{
    public class FakeDetailRepo : FakeRepo<DetailLiquidation>, IDetailLiquidationRepositoy
    {
        public Task<List<DetailLiquidation>> GetByUserAsync(int userId) =>
            Task.FromResult(Items.Where(d => d.IdUser == userId && d.Liquidation.IsClosed).ToList());
        public Task<List<DetailLiquidation>> GetByLiquidationAsync(int idLiquidation, int idCompany) =>
            Task.FromResult(Items.Where(d => d.IdLiquidation == idLiquidation && d.IdCompany == idCompany).ToList());
        public Task<DetailLiquidation?> GetByIdWithLiquidationAsync(int id) => GetByIdAsync(id);
    }

    public class ConformidadTests
    {
        private static (DetailLiquidationService, FakeDetailRepo) Build(bool cerrada)
        {
            var repo = new FakeDetailRepo();
            repo.Items.Add(new DetailLiquidation
            {
                Id = 1, IdUser = 7, IdCompany = 1, IdLiquidation = 1,
                Liquidation = new Liquidation { Id = 1, IsClosed = cerrada, IdCompany = 1 }
            });
            return (new DetailLiquidationService(repo), repo);
        }

        [Fact]
        public async Task GuardaLaFechaDeConformidadEnUnReciboPropioCerrado()
        {
            var (service, repo) = Build(cerrada: true);
            var antes = DateTime.UtcNow;

            var fecha = await service.DarConformidadAsync(1, 7);

            Assert.True(fecha >= antes);
            Assert.Equal(fecha, repo.Items[0].ConformidadEmpleado);
        }

        [Fact]
        public async Task EsIdempotenteYNoCambiaLaFecha()
        {
            var (service, repo) = Build(cerrada: true);
            var primera = await service.DarConformidadAsync(1, 7);
            await Task.Delay(20);

            var segunda = await service.DarConformidadAsync(1, 7);

            Assert.Equal(primera, segunda);
            Assert.Equal(primera, repo.Items[0].ConformidadEmpleado);
        }

        [Fact]
        public async Task RechazaUnReciboAjeno()
        {
            var (service, repo) = Build(cerrada: true);

            await Assert.ThrowsAsync<EntityNotFoundException>(() => service.DarConformidadAsync(1, 99));
            Assert.Null(repo.Items[0].ConformidadEmpleado);
        }

        [Fact]
        public async Task RechazaUnReciboInexistente()
        {
            var (service, _) = Build(cerrada: true);
            await Assert.ThrowsAsync<EntityNotFoundException>(() => service.DarConformidadAsync(55, 7));
        }

        [Fact]
        public async Task RechazaSiLaLiquidacionNoEstaCerrada()
        {
            var (service, repo) = Build(cerrada: false);

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.DarConformidadAsync(1, 7));
            Assert.Null(repo.Items[0].ConformidadEmpleado);
        }

        [Fact]
        public async Task GetByUserAsyncDevuelveTotalesYRenglonesOrdenados()
        {
            var (service, repo) = Build(cerrada: true);
            repo.Items[0].Periodo = "2026-10";
            repo.Items[0].Neto = 6640m;
            repo.Items[0].Lineas.Add(new ReciboLinea { Orden = 2, Codigo = 200, Descripcion = "Jubilación", Tipo = TipoConcepto.Descuento, Importe = 880m });
            repo.Items[0].Lineas.Add(new ReciboLinea { Orden = 1, Codigo = 100, Descripcion = "Horas", Tipo = TipoConcepto.Remunerativo, Importe = 8000m });

            var dto = Assert.Single(await service.GetByUserAsync(7));

            Assert.Equal("2026-10", dto.Periodo);
            Assert.Equal(6640m, dto.Neto);
            Assert.Equal(new[] { 100, 200 }, dto.Lineas.Select(l => l.Codigo).ToArray());
        }
    }

    public class ReciboPdfTests
    {
        public static Liquidation Ejemplo(bool conLineas = true, DateTime? conformidad = null)
        {
            var empresa = new Company
            {
                Id = 1, Name = "Distribuidora Horizonte S.R.L.", Cuit = 30712345678, Domicilio = "Bv. Oroño 1234, Rosario, Santa Fe",
                ActividadPrincipal = "Comercio mayorista de alimentos", ConvenioColectivo = "CCT 130/75 Comercio", LugarDePago = "Domicilio del empleador"
            };
            var empleado = new User
            {
                Id = 7, Name = "María Belén Fernández", Cuil = 27234567891, Legajo = "0012", FechaIngreso = new DateTime(2022, 3, 14),
                Modalidad = Modalidades.Jornalizado, Cargo = new Cargo { Nombre = "Vendedor", Categoria = "Vendedor B" }
            };
            var detalle = new DetailLiquidation
            {
                Id = 1, IdUser = 7, User = empleado, IdCompany = 1, Periodo = "2026-10", TotalHours = 176, FechaPago = new DateTime(2026, 11, 4),
                ConformidadEmpleado = conformidad
            };
            if (conLineas)
            {
                detalle.Lineas.AddRange(new[]
                {
                    new ReciboLinea { Orden = 1, Codigo = 100, Descripcion = "Horas normales", Tipo = TipoConcepto.Remunerativo, Cantidad = 168, Base = 4500m, Importe = 756000m },
                    new ReciboLinea { Orden = 2, Codigo = 120, Descripcion = "Horas extra 50%", Tipo = TipoConcepto.Remunerativo, Cantidad = 8, Base = 4500m, Porcentaje = 50, Importe = 54000m },
                    new ReciboLinea { Orden = 3, Codigo = 130, Descripcion = "Antigüedad", Tipo = TipoConcepto.Remunerativo, Cantidad = 4, Base = 810000m, Porcentaje = 4, Importe = 32400m },
                    new ReciboLinea { Orden = 4, Codigo = 200, Descripcion = "Jubilación (SIPA, Ley 24.241)", Tipo = TipoConcepto.Descuento, Base = 842400m, Porcentaje = 11, Importe = 92664m },
                    new ReciboLinea { Orden = 5, Codigo = 210, Descripcion = "Ley 19.032 (PAMI)", Tipo = TipoConcepto.Descuento, Base = 842400m, Porcentaje = 3, Importe = 25272m },
                    new ReciboLinea { Orden = 6, Codigo = 220, Descripcion = "Obra social (Ley 23.660)", Tipo = TipoConcepto.Descuento, Base = 842400m, Porcentaje = 3, Importe = 25272m },
                    new ReciboLinea { Orden = 7, Codigo = 304, Descripcion = "Contribución Obra social", Tipo = TipoConcepto.ContribucionPatronal, Base = 842400m, Porcentaje = 6, Importe = 50544m },
                });
                detalle.Bruto = 842400m;
                detalle.TotalDescuentos = 143208m;   // 17% del bruto
                detalle.Neto = 699192m;
                detalle.Amount = detalle.Neto;
                detalle.TotalContribuciones = 50544m;
            }
            else
            {
                detalle.Amount = 612000m;
            }

            return new Liquidation
            {
                Id = 1, IdCompany = 1, Company = empresa, IsClosed = true, LiquidationDate = new DateTime(2026, 10, 31),
                FechaUltimoDeposito = new DateTime(2026, 10, 9), PeriodoUltimoDeposito = "2026-09", BancoUltimoDeposito = "Banco de la Nación Argentina",
                detailLiquidations = { detalle }
            };
        }

        [Fact]
        public void GeneraUnPdfConConformidad()
        {
            var liq = Ejemplo(conformidad: new DateTime(2026, 11, 5, 15, 30, 0, DateTimeKind.Utc));
            var pdf = ReciboPdfGenerator.Generar(liq, liq.detailLiquidations);

            Assert.True(pdf.Length > 1000);
            Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));

            // Si se define esta variable, deja el PDF de ejemplo para revisarlo a ojo.
            var salida = Environment.GetEnvironmentVariable("RECIBO_EJEMPLO_PDF");
            if (!string.IsNullOrWhiteSpace(salida)) File.WriteAllBytes(salida, pdf);
        }

        [Fact]
        public void ReciboConVacacionesCierraYGeneraElPdf()
        {
            var liq = Ejemplo(conLineas: false);
            var detalle = liq.detailLiquidations[0];
            var empleado = detalle.User;
            var jornadas = Enumerable.Range(0, 12).Select(_ => new Workday
            {
                HoursWorked = 8, ValorHoraAplicado = 4500m, Estado = StatusDay.Aprobada
            }).ToList();
            var vacaciones = new Licencia
            {
                Tipo = TipoLicencia.Vacaciones, Estado = EstadoLicencia.Aprobada,
                Desde = new DateTime(2026, 10, 19), Hasta = new DateTime(2026, 10, 23), ValorDiarioAplicado = 36000m   // 8 h x 4500
            };

            var r = LiquidationEngine.Calcular(jornadas, empleado, liq.Company, ConceptoDefaults.For(1), new DateTime(2026, 10, 31), new[] { vacaciones });

            Assert.Equal(180000m, r.Lineas.Single(l => l.Codigo == 140).Importe);   // 5 dias x 8 h x 4500
            Assert.Equal(432000m, r.Lineas.Single(l => l.Codigo == 100).Importe);   // 96 h x 4500
            Assert.Equal(24480m, r.Lineas.Single(l => l.Codigo == 130).Importe);    // 4 anios x 1% de 612000
            Assert.Equal(636480m, r.Bruto);                                      // 432000 + 180000 + 24480
            Assert.Equal(108201.60m, r.TotalDescuentos);                            // 17% de 636480
            Assert.Equal(528278.40m, r.Neto);

            detalle.Lineas.AddRange(r.Lineas);
            detalle.Bruto = r.Bruto; detalle.TotalDescuentos = r.TotalDescuentos; detalle.Neto = r.Neto; detalle.Amount = r.Neto;
            detalle.TotalContribuciones = r.TotalContribuciones; detalle.TotalHours = r.TotalHoras;
            var pdf = ReciboPdfGenerator.Generar(liq, liq.detailLiquidations);
            Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));

            var salida = Environment.GetEnvironmentVariable("RECIBO_FASE5_PDF");
            if (!string.IsNullOrWhiteSpace(salida)) File.WriteAllBytes(salida, pdf);
        }

        [Fact]
        public void LaLiquidacionVieja_SinRenglones_NoRompeElPdf()
        {
            var liq = Ejemplo(conLineas: false);
            var pdf = ReciboPdfGenerator.Generar(liq, liq.detailLiquidations);
            Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));
        }

        [Fact]
        public void LaLiquidacionSinDatosLegalesTampocoRompeElPdf()
        {
            var liq = Ejemplo();
            liq.Company = null!;
            liq.detailLiquidations[0].User = null!;
            liq.FechaUltimoDeposito = null;
            var pdf = ReciboPdfGenerator.Generar(liq, liq.detailLiquidations);
            Assert.True(pdf.Length > 1000);
        }

        [Fact]
        public void FormateaCuitYCuilConGuiones()
        {
            Assert.Equal("30-71234567-8", ReciboPdfGenerator.FormatoCuit(30712345678));
            Assert.Equal("20-12345678-6", ReciboPdfGenerator.FormatoCuit(20123456786));
        }
    }
}
