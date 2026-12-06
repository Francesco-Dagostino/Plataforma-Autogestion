using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace PlataformaAutogestion.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddLegalDataCargosAndFrozenRate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Users_IdCompany",
                table: "Users");

            migrationBuilder.AddColumn<bool>(
                name: "EsFeriado",
                table: "Workdays",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "ValorHoraAplicado",
                table: "Workdays",
                type: "numeric",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<long>(
                name: "Cuil",
                table: "Users",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "FechaIngreso",
                table: "Users",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "IdCargo",
                table: "Users",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Legajo",
                table: "Users",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Modalidad",
                table: "Users",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "ObraSocial",
                table: "Users",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "IdCargo",
                table: "RateHistories",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ActividadPrincipal",
                table: "Companys",
                type: "character varying(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ConvenioColectivo",
                table: "Companys",
                type: "character varying(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Domicilio",
                table: "Companys",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LugarDePago",
                table: "Companys",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TipoEmpleador",
                table: "Companys",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Cargos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    IdCompany = table.Column<int>(type: "integer", nullable: false),
                    Nombre = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Categoria = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ValorHora = table.Column<decimal>(type: "numeric", nullable: false),
                    ValorHoraFeriado = table.Column<decimal>(type: "numeric", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cargos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Cargos_Companys_IdCompany",
                        column: x => x.IdCompany,
                        principalTable: "Companys",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_Users_IdCargo",
                table: "Users",
                column: "IdCargo");

            migrationBuilder.CreateIndex(
                name: "IX_Users_IdCompany_Cuil",
                table: "Users",
                columns: new[] { "IdCompany", "Cuil" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RateHistories_IdCargo",
                table: "RateHistories",
                column: "IdCargo");

            migrationBuilder.CreateIndex(
                name: "IX_Cargos_IdCompany",
                table: "Cargos",
                column: "IdCompany");

            migrationBuilder.AddForeignKey(
                name: "FK_RateHistories_Cargos_IdCargo",
                table: "RateHistories",
                column: "IdCargo",
                principalTable: "Cargos",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Users_Cargos_IdCargo",
                table: "Users",
                column: "IdCargo",
                principalTable: "Cargos",
                principalColumn: "Id");

            // ---- Migración de datos (Fase 2: valor hora congelado) ----
            // Antes el valor hora era de la empresa (ParameterSystem / HolidayHourlyRate). Ahora sale del cargo.

            // 1) Cada empresa con valor hora definido recibe un cargo "General" con sus valores actuales
            //    (feriado vacío = se sigue pagando el doble, igual que antes).
            migrationBuilder.Sql(@"INSERT INTO ""Cargos"" (""IdCompany"", ""Nombre"", ""Categoria"", ""ValorHora"", ""ValorHoraFeriado"", ""IsActive"")
                SELECT c.""Id"", 'General', NULL, c.""ParameterSystem"", c.""HolidayHourlyRate"", true
                FROM ""Companys"" c
                WHERE c.""ParameterSystem"" > 0
                  AND NOT EXISTS (SELECT 1 FROM ""Cargos"" g WHERE g.""IdCompany"" = c.""Id"");");

            // 2) Los empleados existentes quedan con ese cargo; el admin después los reasigna.
            migrationBuilder.Sql(@"UPDATE ""Users"" u SET ""IdCargo"" = g.""Id""
                FROM ""Cargos"" g
                WHERE g.""IdCompany"" = u.""IdCompany"" AND g.""Nombre"" = 'General'
                  AND u.role = 0 AND u.""IdCargo"" IS NULL;");

            // 3) El historial de valores existente pertenece a ese cargo.
            migrationBuilder.Sql(@"UPDATE ""RateHistories"" r SET ""IdCargo"" = g.""Id""
                FROM ""Cargos"" g
                WHERE g.""IdCompany"" = r.""IdCompany"" AND g.""Nombre"" = 'General' AND r.""IdCargo"" IS NULL;");

            // 4) Jornadas viejas: ValorHoraAplicado según RateHistory a la fecha de la jornada.
            //    Fin de semana (UTC, igual que el cálculo en la aplicación) = EsFeriado.
            //    Feriados en día de semana: SQL no puede consultar la API externa, así que se usa una lista FIJA de feriados
            //    nacionales no puente de 2025-2026 (api.argentinadatos.com, consultada el 2026-12-05). Fechas fuera de esa lista
            //    (otros años) solo detectan fin de semana.
            //    Si la jornada es anterior al primer registro del historial se usa el valor previo a ese primer cambio.
            migrationBuilder.Sql(BackfillWorkdayRateSql);
        }

        // Mismo SQL en deploy/supabase-migrations.sql y en los seeds (Esquemas/seed-*.sql).
        private const string BackfillWorkdayRateSql = @"UPDATE ""Workdays"" w
            SET ""EsFeriado"" = d.es,
                ""ValorHoraAplicado"" = COALESCE(
                    CASE WHEN d.es THEN
                        COALESCE(
                            (SELECT r.""Value"" FROM ""RateHistories"" r
                              WHERE r.""IdCompany"" = w.""IdCompany"" AND r.""RateType"" = 'Feriado' AND r.""Value"" IS NOT NULL AND r.""ChangedAt"" <= w.""DateEntry""
                              ORDER BY r.""ChangedAt"" DESC, r.""Id"" DESC LIMIT 1),
                            (SELECT COALESCE(r.""PreviousValue"", r.""Value"") FROM ""RateHistories"" r
                              WHERE r.""IdCompany"" = w.""IdCompany"" AND r.""RateType"" = 'Feriado' AND COALESCE(r.""PreviousValue"", r.""Value"") IS NOT NULL
                              ORDER BY r.""ChangedAt"" ASC, r.""Id"" ASC LIMIT 1),
                            COALESCE(c.""HolidayHourlyRate"", c.""ParameterSystem"" * 2))
                    ELSE
                        COALESCE(
                            (SELECT r.""Value"" FROM ""RateHistories"" r
                              WHERE r.""IdCompany"" = w.""IdCompany"" AND r.""RateType"" = 'Normal' AND r.""Value"" IS NOT NULL AND r.""ChangedAt"" <= w.""DateEntry""
                              ORDER BY r.""ChangedAt"" DESC, r.""Id"" DESC LIMIT 1),
                            (SELECT COALESCE(r.""PreviousValue"", r.""Value"") FROM ""RateHistories"" r
                              WHERE r.""IdCompany"" = w.""IdCompany"" AND r.""RateType"" = 'Normal' AND COALESCE(r.""PreviousValue"", r.""Value"") IS NOT NULL
                              ORDER BY r.""ChangedAt"" ASC, r.""Id"" ASC LIMIT 1),
                            c.""ParameterSystem"")
                    END, 0)
            FROM ""Companys"" c,
                 (SELECT x.""Id"" AS id, (EXTRACT(DOW FROM x.""DateEntry"" AT TIME ZONE 'UTC') IN (0, 6) OR (x.""DateEntry"" AT TIME ZONE 'UTC')::date IN (DATE '2025-01-01', DATE '2025-03-03', DATE '2025-03-04', DATE '2025-03-24', DATE '2025-04-02', DATE '2025-04-18', DATE '2025-05-01', DATE '2025-05-25', DATE '2025-06-16', DATE '2025-06-20', DATE '2025-07-09', DATE '2025-08-17', DATE '2025-10-12', DATE '2025-11-24', DATE '2025-12-08', DATE '2025-12-25', DATE '2026-01-01', DATE '2026-02-16', DATE '2026-02-17', DATE '2026-03-24', DATE '2026-04-02', DATE '2026-04-03', DATE '2026-05-01', DATE '2026-05-25', DATE '2026-06-15', DATE '2026-06-20', DATE '2026-07-09', DATE '2026-08-17', DATE '2026-10-12', DATE '2026-11-09', DATE '2026-11-23', DATE '2026-12-08', DATE '2026-12-25')) AS es FROM ""Workdays"" x) d
            WHERE d.id = w.""Id"" AND c.""Id"" = w.""IdCompany"" AND w.""ValorHoraAplicado"" = 0;";

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_RateHistories_Cargos_IdCargo",
                table: "RateHistories");

            migrationBuilder.DropForeignKey(
                name: "FK_Users_Cargos_IdCargo",
                table: "Users");

            migrationBuilder.DropTable(
                name: "Cargos");

            migrationBuilder.DropIndex(
                name: "IX_Users_IdCargo",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Users_IdCompany_Cuil",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_RateHistories_IdCargo",
                table: "RateHistories");

            migrationBuilder.DropColumn(
                name: "EsFeriado",
                table: "Workdays");

            migrationBuilder.DropColumn(
                name: "ValorHoraAplicado",
                table: "Workdays");

            migrationBuilder.DropColumn(
                name: "Cuil",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "FechaIngreso",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "IdCargo",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "Legajo",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "Modalidad",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "ObraSocial",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "IdCargo",
                table: "RateHistories");

            migrationBuilder.DropColumn(
                name: "ActividadPrincipal",
                table: "Companys");

            migrationBuilder.DropColumn(
                name: "ConvenioColectivo",
                table: "Companys");

            migrationBuilder.DropColumn(
                name: "Domicilio",
                table: "Companys");

            migrationBuilder.DropColumn(
                name: "LugarDePago",
                table: "Companys");

            migrationBuilder.DropColumn(
                name: "TipoEmpleador",
                table: "Companys");

            migrationBuilder.CreateIndex(
                name: "IX_Users_IdCompany",
                table: "Users",
                column: "IdCompany");
        }
    }
}
