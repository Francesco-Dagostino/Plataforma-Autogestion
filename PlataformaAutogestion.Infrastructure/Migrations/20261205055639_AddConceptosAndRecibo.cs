using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace PlataformaAutogestion.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddConceptosAndRecibo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "Bruto",
                table: "Details",
                type: "numeric",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateTime>(
                name: "ConformidadEmpleado",
                table: "Details",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "FechaPago",
                table: "Details",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Neto",
                table: "Details",
                type: "numeric",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "Periodo",
                table: "Details",
                type: "character varying(7)",
                maxLength: 7,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TotalContribuciones",
                table: "Details",
                type: "numeric",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "TotalDescuentos",
                table: "Details",
                type: "numeric",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "TotalNoRemunerativo",
                table: "Details",
                type: "numeric",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "HorasOrdinariasDia",
                table: "Companys",
                type: "numeric",
                nullable: false,
                defaultValue: 8m);

            migrationBuilder.CreateTable(
                name: "Conceptos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    IdCompany = table.Column<int>(type: "integer", nullable: false),
                    Codigo = table.Column<int>(type: "integer", nullable: false),
                    Descripcion = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Tipo = table.Column<int>(type: "integer", nullable: false),
                    Porcentaje = table.Column<decimal>(type: "numeric", nullable: true),
                    MontoFijo = table.Column<decimal>(type: "numeric", nullable: true),
                    BaseCalculo = table.Column<int>(type: "integer", nullable: false),
                    BaseMinima = table.Column<decimal>(type: "numeric", nullable: true),
                    BaseMaxima = table.Column<decimal>(type: "numeric", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Conceptos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Conceptos_Companys_IdCompany",
                        column: x => x.IdCompany,
                        principalTable: "Companys",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ReciboLineas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    IdDetailLiquidation = table.Column<int>(type: "integer", nullable: false),
                    Orden = table.Column<int>(type: "integer", nullable: false),
                    Codigo = table.Column<int>(type: "integer", nullable: false),
                    Descripcion = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Tipo = table.Column<int>(type: "integer", nullable: false),
                    Cantidad = table.Column<decimal>(type: "numeric", nullable: true),
                    Base = table.Column<decimal>(type: "numeric", nullable: true),
                    Porcentaje = table.Column<decimal>(type: "numeric", nullable: true),
                    Importe = table.Column<decimal>(type: "numeric", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReciboLineas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReciboLineas_Details_IdDetailLiquidation",
                        column: x => x.IdDetailLiquidation,
                        principalTable: "Details",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_Conceptos_IdCompany_Codigo",
                table: "Conceptos",
                columns: new[] { "IdCompany", "Codigo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReciboLineas_IdDetailLiquidation",
                table: "ReciboLineas",
                column: "IdDetailLiquidation");

            // ---- Migración de datos (Fase 3) ----
            // 1) Conceptos de liquidación precargados para cada empresa existente (editables por el admin).
            //    Los porcentajes de las contribuciones que el plan no da quedan vacíos e inactivos: a confirmar con el contador.
            migrationBuilder.Sql(@"INSERT INTO ""Conceptos"" (""IdCompany"", ""Codigo"", ""Descripcion"", ""Tipo"", ""BaseCalculo"", ""Porcentaje"", ""IsActive"")
                SELECT c.""Id"", v.cod, v.d, v.t, v.b, v.p, v.a
                FROM ""Companys"" c
                CROSS JOIN (VALUES
                  (100, 'Horas normales', 0, 0, NULL::numeric, true),
                  (110, 'Horas feriado / fin de semana', 0, 0, NULL::numeric, true),
                  (120, 'Horas extra 50%', 0, 0, 50::numeric, true),
                  (121, 'Horas extra 100%', 0, 0, NULL::numeric, true),
                  (130, 'Antigüedad', 0, 1, 1::numeric, true),
                  (200, 'Jubilación (SIPA, Ley 24.241)', 2, 2, 11::numeric, true),
                  (210, 'Ley 19.032 (PAMI)', 2, 2, 3::numeric, true),
                  (220, 'Obra social (Ley 23.660)', 2, 2, 3::numeric, true),
                  (230, 'Cuota sindical', 2, 2, NULL::numeric, false),
                  (300, 'Contribución SIPA', 3, 2, NULL::numeric, false),
                  (301, 'Contribución PAMI', 3, 2, NULL::numeric, false),
                  (302, 'Contribución Fondo Nacional de Empleo', 3, 2, NULL::numeric, false),
                  (303, 'Contribución Asignaciones Familiares', 3, 2, NULL::numeric, false),
                  (304, 'Contribución Obra social', 3, 2, 6::numeric, true),
                  (305, 'ART (Riesgos del trabajo)', 3, 2, NULL::numeric, false)
                ) AS v(cod, d, t, b, p, a)
                WHERE NOT EXISTS (SELECT 1 FROM ""Conceptos"" x WHERE x.""IdCompany"" = c.""Id"" AND x.""Codigo"" = v.cod);");

            // 2) Los recibos ya cerrados (anteriores al motor) no tienen renglones: se completan los totales
            //    con lo que se pagó (Bruto = Neto = Amount) y el período de la liquidación.
            migrationBuilder.Sql(@"UPDATE ""Details"" d SET ""Bruto"" = d.""Amount"", ""Neto"" = d.""Amount"",
                    ""Periodo"" = to_char(l.""LiquidationDate"" AT TIME ZONE 'UTC', 'YYYY-MM')
                FROM ""Liquidations"" l
                WHERE l.""Id"" = d.""IdLiquidation"" AND d.""Periodo"" IS NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Conceptos");

            migrationBuilder.DropTable(
                name: "ReciboLineas");

            migrationBuilder.DropColumn(
                name: "Bruto",
                table: "Details");

            migrationBuilder.DropColumn(
                name: "ConformidadEmpleado",
                table: "Details");

            migrationBuilder.DropColumn(
                name: "FechaPago",
                table: "Details");

            migrationBuilder.DropColumn(
                name: "Neto",
                table: "Details");

            migrationBuilder.DropColumn(
                name: "Periodo",
                table: "Details");

            migrationBuilder.DropColumn(
                name: "TotalContribuciones",
                table: "Details");

            migrationBuilder.DropColumn(
                name: "TotalDescuentos",
                table: "Details");

            migrationBuilder.DropColumn(
                name: "TotalNoRemunerativo",
                table: "Details");

            migrationBuilder.DropColumn(
                name: "HorasOrdinariasDia",
                table: "Companys");
        }
    }
}
