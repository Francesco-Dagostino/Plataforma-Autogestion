using PlataformaAutogestion.Domain.Entities;
using PlataformaAutogestion.Domain.Enums;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System.Globalization;

namespace PlataformaAutogestion.Application.Services
{
    // Arma el PDF del recibo de sueldo con el contenido del art. 140 LCT: una hoja A4 por empleado.
    // Revisar contra el modelo oficial del Decreto 407/2026 antes de dar por cerrado el diseño.
    public static class ReciboPdfGenerator
    {
        private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-AR");
        private const string GrisBorde = "#bdbdbd";
        private const string GrisFondo = "#eeeeee";

        public static byte[] Generar(Liquidation liquidation, IList<DetailLiquidation> detalles)
        {
            QuestPDF.Settings.License = LicenseType.Community;
            var empresa = liquidation.Company;

            var documento = Document.Create(container =>
            {
                foreach (var detalle in detalles)
                {
                    container.Page(page =>
                    {
                        page.Size(PageSizes.A4);
                        page.Margin(28);
                        page.DefaultTextStyle(x => x.FontSize(8.5f));

                        page.Header().Column(h =>
                        {
                            h.Item().Text(liquidation.Tipo == TipoLiquidacion.Sac
                                ? $"Recibo de sueldo — SAC {PeriodoFormato.Semestre(liquidation.LiquidationDate.Year, PeriodoFormato.SemestreDe(liquidation.LiquidationDate))}"
                                : "RECIBO DE HABERES").FontSize(15).Bold().AlignCenter();
                            h.Item().Text("Art. 140 Ley de Contrato de Trabajo").FontSize(7.5f).FontColor(Colors.Grey.Darken1).AlignCenter();
                            h.Item().PaddingBottom(6);
                        });

                        page.Content().Column(col => ContenidoRecibo(col, liquidation, empresa, detalle));

                        page.Footer().AlignCenter().Text(t =>
                        {
                            t.DefaultTextStyle(x => x.FontSize(7).FontColor(Colors.Grey.Darken1));
                            t.Span("Documento generado por Jornada. Emitido el ");
                            t.Span($"{AHoraLocal(DateTime.UtcNow):dd/MM/yyyy}");
                        });
                    });
                }
            });

            return documento.GeneratePdf();
        }

        private static void ContenidoRecibo(ColumnDescriptor col, Liquidation liq, Company? empresa, DetailLiquidation d)
        {
            col.Spacing(7);
            var usuario = d.User;
            var lineas = d.Lineas.OrderBy(l => l.Orden).ToList();
            var legado = lineas.Count == 0;

            // Liquidaciones anteriores a la Fase 3 no tienen renglones: se muestra uno solo con horas x monto.
            var haberes = legado
                ? new List<ReciboLinea>
                {
                    new()
                    {
                        Codigo = 100, Descripcion = "Horas trabajadas (liquidación anterior)", Tipo = TipoConcepto.Remunerativo,
                        Cantidad = d.TotalHours, Base = d.TotalHours > 0 ? Math.Round(d.Amount / d.TotalHours, 2) : null, Importe = d.Amount
                    }
                }
                : lineas.Where(l => l.Tipo != TipoConcepto.ContribucionPatronal).ToList();
            var contribuciones = lineas.Where(l => l.Tipo == TipoConcepto.ContribucionPatronal).ToList();

            var bruto = legado ? d.Amount : d.Bruto;
            var noRem = legado ? 0m : d.TotalNoRemunerativo;
            var descuentos = legado ? 0m : d.TotalDescuentos;
            var neto = legado ? d.Amount : d.Neto;

            var periodo = ObtenerPeriodo(d, liq);

            // Empleador y trabajador, lado a lado.
            col.Item().Row(row =>
            {
                row.Spacing(6);
                row.RelativeItem().Element(c => Caja(c, "EMPLEADOR", new (string, string?)[]
                {
                    ("Razón social", empresa?.Name),
                    ("CUIT", empresa != null ? FormatoCuit(empresa.Cuit) : null),
                    ("Domicilio", empresa?.Domicilio),
                    ("Actividad", empresa?.ActividadPrincipal),
                    ("Convenio", empresa?.ConvenioColectivo),
                    ("Lugar de pago", empresa?.LugarDePago),
                }));
                row.RelativeItem().Element(c => Caja(c, "TRABAJADOR", new (string, string?)[]
                {
                    ("Nombre", usuario?.Name),
                    ("CUIL", usuario?.Cuil != null ? FormatoCuit(usuario.Cuil.Value) : null),
                    ("Legajo", usuario?.Legajo),
                    ("Fecha de ingreso", usuario?.FechaIngreso?.ToString("dd/MM/yyyy")),
                    ("Cargo / categoría", CargoYCategoria(usuario?.Cargo)),
                    ("Modalidad", usuario != null ? usuario.Modalidad.ToString() : null),
                }));
            });

            col.Item().Row(row =>
            {
                row.RelativeItem().Text(t => { t.Span("Período liquidado: ").Bold(); t.Span(periodo); });
                row.RelativeItem().Text(t => { t.Span("Fecha de pago: ").Bold(); t.Span(d.FechaPago?.ToString("dd/MM/yyyy") ?? "No informada"); });
                // El aguinaldo no se calcula sobre horas.
                if (liq.Tipo == TipoLiquidacion.Sac) row.RelativeItem().Text("");
                else row.RelativeItem().AlignRight().Text(t => { t.Span("Horas: ").Bold(); t.Span(d.TotalHours.ToString("0.##", Cultura)); });
            });

            // Detalle de haberes y descuentos.
            col.Item().Table(tabla =>
            {
                tabla.ColumnsDefinition(c =>
                {
                    c.ConstantColumn(32);
                    c.RelativeColumn(3);
                    c.ConstantColumn(40);
                    c.ConstantColumn(58);
                    c.ConstantColumn(30);
                    c.ConstantColumn(62);
                    c.ConstantColumn(62);
                    c.ConstantColumn(62);
                });

                tabla.Header(h =>
                {
                    foreach (var (titulo, derecha) in new[]
                    {
                        ("Cód.", false), ("Concepto", false), ("Cant.", true), ("Base", true), ("%", true),
                        ("Remunerativo", true), ("No remun.", true), ("Descuentos", true)
                    })
                    {
                        var celda = h.Cell().Background(GrisFondo).Element(Celda);
                        (derecha ? celda.AlignRight() : celda).Text(titulo).Bold();
                    }
                });

                foreach (var l in haberes)
                {
                    tabla.Cell().Element(Celda).Text(l.Codigo.ToString());
                    tabla.Cell().Element(Celda).Text(l.Descripcion);
                    tabla.Cell().Element(Celda).AlignRight().Text(l.Cantidad.HasValue ? l.Cantidad.Value.ToString("0.##", Cultura) : "");
                    tabla.Cell().Element(Celda).AlignRight().Text(l.Base.HasValue ? Importe(l.Base.Value) : "");
                    tabla.Cell().Element(Celda).AlignRight().Text(l.Porcentaje.HasValue ? l.Porcentaje.Value.ToString("0.##", Cultura) : "");
                    tabla.Cell().Element(Celda).AlignRight().Text(l.Tipo == TipoConcepto.Remunerativo ? Importe(l.Importe) : "");
                    tabla.Cell().Element(Celda).AlignRight().Text(l.Tipo == TipoConcepto.NoRemunerativo ? Importe(l.Importe) : "");
                    tabla.Cell().Element(Celda).AlignRight().Text(l.Tipo == TipoConcepto.Descuento ? Importe(l.Importe) : "");
                }

                tabla.Cell().ColumnSpan(5).Background(GrisFondo).Element(Celda).AlignRight().Text("TOTALES").Bold();
                tabla.Cell().Background(GrisFondo).Element(Celda).AlignRight().Text(Importe(bruto)).Bold();
                tabla.Cell().Background(GrisFondo).Element(Celda).AlignRight().Text(Importe(noRem)).Bold();
                tabla.Cell().Background(GrisFondo).Element(Celda).AlignRight().Text(Importe(descuentos)).Bold();
            });

            // Neto en números y en letras.
            col.Item().Border(0.8f).BorderColor(Colors.Black).Padding(6).Column(n =>
            {
                n.Spacing(2);
                n.Item().Row(r =>
                {
                    r.RelativeItem().Text("NETO A COBRAR").Bold().FontSize(10);
                    r.ConstantItem(140).AlignRight().Text($"$ {Importe(neto)}").Bold().FontSize(12);
                });
                n.Item().Text(t =>
                {
                    t.Span("Son: ").Bold();
                    t.Span(Capitalizar(NumeroALetras.ImporteEnLetras(neto)) + ".");
                });
            });

            // Contribuciones patronales: informadas aparte, no se descuentan del trabajador.
            if (contribuciones.Count > 0)
            {
                col.Item().Column(c =>
                {
                    c.Spacing(2);
                    c.Item().Text("CONTRIBUCIONES PATRONALES (informativo)").Bold();
                    c.Item().Table(t =>
                    {
                        t.ColumnsDefinition(cd =>
                        {
                            cd.ConstantColumn(32);
                            cd.RelativeColumn(3);
                            cd.ConstantColumn(70);
                            cd.ConstantColumn(40);
                            cd.ConstantColumn(70);
                        });
                        foreach (var x in contribuciones)
                        {
                            t.Cell().Element(Celda).Text(x.Codigo.ToString());
                            t.Cell().Element(Celda).Text(x.Descripcion);
                            t.Cell().Element(Celda).AlignRight().Text(x.Base.HasValue ? Importe(x.Base.Value) : "");
                            t.Cell().Element(Celda).AlignRight().Text(x.Porcentaje.HasValue ? $"{x.Porcentaje.Value.ToString("0.##", Cultura)}%" : "");
                            t.Cell().Element(Celda).AlignRight().Text(Importe(x.Importe));
                        }
                        t.Cell().ColumnSpan(4).Element(Celda).AlignRight().Text("Total contribuciones").Bold();
                        t.Cell().Element(Celda).AlignRight().Text(Importe(d.TotalContribuciones)).Bold();
                    });
                    c.Item().Text("Las contribuciones patronales están a cargo del empleador: no se descuentan de la remuneración del trabajador.")
                        .FontSize(7.5f).Italic().FontColor(Colors.Grey.Darken2);
                });
            }

            // Último depósito de aportes (art. 12 Decreto-Ley 17.250/67).
            col.Item().Text(t =>
            {
                t.Span("Último depósito de aportes y contribuciones: ").Bold();
                t.Span(liq.FechaUltimoDeposito.HasValue
                    ? $"{liq.FechaUltimoDeposito.Value:dd/MM/yyyy}, período {PeriodoLegible(liq.PeriodoUltimoDeposito)}" +
                      (string.IsNullOrWhiteSpace(liq.BancoUltimoDeposito) ? "" : $", banco {liq.BancoUltimoDeposito}")
                    : "no informado");
            });

            // Firmas y conformidad.
            col.Item().PaddingTop(30).Row(r =>
            {
                r.Spacing(30);
                r.RelativeItem().Column(f =>
                {
                    f.Item().LineHorizontal(0.6f);
                    f.Item().AlignCenter().Text("Firma del empleador");
                });
                r.RelativeItem().Column(f =>
                {
                    f.Item().LineHorizontal(0.6f);
                    f.Item().AlignCenter().Text("Firma del trabajador");
                });
            });

            col.Item().Text(d.ConformidadEmpleado.HasValue
                ? $"Conformidad digital del trabajador: {AHoraLocal(d.ConformidadEmpleado.Value):dd/MM/yyyy HH:mm}"
                : "Conformidad digital del trabajador: pendiente")
                .Italic();
        }

        private static void Caja(IContainer c, string titulo, (string Etiqueta, string? Valor)[] campos)
        {
            c.Border(0.6f).BorderColor(GrisBorde).Column(col =>
            {
                col.Item().Background(GrisFondo).Padding(3).Text(titulo).Bold();
                col.Item().Padding(4).Column(datos =>
                {
                    datos.Spacing(1.5f);
                    foreach (var (etiqueta, valor) in campos)
                    {
                        datos.Item().Text(t =>
                        {
                            t.Span($"{etiqueta}: ").Bold();
                            t.Span(string.IsNullOrWhiteSpace(valor) ? "—" : valor);
                        });
                    }
                });
            });
        }

        private static IContainer Celda(IContainer c) =>
            c.BorderBottom(0.4f).BorderColor(GrisBorde).PaddingVertical(2).PaddingHorizontal(3);

        public static string Importe(decimal valor) => valor.ToString("N2", Cultura);

        // CUIT/CUIL con guiones: XX-XXXXXXXX-X.
        public static string FormatoCuit(long cuit)
        {
            var s = cuit.ToString("00000000000");
            return s.Length == 11 ? $"{s[..2]}-{s[2..10]}-{s[10]}" : s;
        }

        private static string? CargoYCategoria(Cargo? cargo) =>
            cargo == null ? null : string.IsNullOrWhiteSpace(cargo.Categoria) ? cargo.Nombre : $"{cargo.Nombre} ({cargo.Categoria})";

        // "2026-10" -> "10/2026"; si el recibo es viejo y no guardó el período, sale de la fecha de la liquidación.
        private static string ObtenerPeriodo(DetailLiquidation d, Liquidation liq) =>
            liq.Tipo == TipoLiquidacion.Sac ? PeriodoFormato.Semestre(liq.LiquidationDate.Year, PeriodoFormato.SemestreDe(liq.LiquidationDate))
            : string.IsNullOrWhiteSpace(d.Periodo) ? liq.LiquidationDate.ToString("MM/yyyy") : PeriodoLegible(d.Periodo);

        private static string PeriodoLegible(string? periodo)
        {
            if (!string.IsNullOrWhiteSpace(periodo) && periodo.Length == 7 && periodo[4] == '-')
                return $"{periodo[5..]}/{periodo[..4]}";
            return periodo ?? "no informado";
        }

        private static string Capitalizar(string s) => s.Length == 0 ? s : char.ToUpper(s[0], Cultura) + s[1..];

        // La fecha se guarda en UTC; se muestra en hora de Argentina.
        private static DateTime AHoraLocal(DateTime utc)
        {
            var u = utc.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(utc, DateTimeKind.Utc) : utc.ToUniversalTime();
            try
            {
                var zona = TimeZoneInfo.FindSystemTimeZoneById("America/Argentina/Buenos_Aires");
                return TimeZoneInfo.ConvertTimeFromUtc(u, zona);
            }
            catch (TimeZoneNotFoundException)
            {
                return u.AddHours(-3);
            }
        }
    }
}
