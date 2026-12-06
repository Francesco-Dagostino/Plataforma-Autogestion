using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace PlataformaAutogestion.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddLicencias : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Licencias",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    IdCompany = table.Column<int>(type: "integer", nullable: false),
                    IdUser = table.Column<int>(type: "integer", nullable: false),
                    Tipo = table.Column<int>(type: "integer", nullable: false),
                    Desde = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Hasta = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Dias = table.Column<int>(type: "integer", nullable: false),
                    Estado = table.Column<int>(type: "integer", nullable: false),
                    Motivo = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true),
                    MotivoRechazo = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true),
                    FechaSolicitud = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    FechaResolucion = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Licencias", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Licencias_Companys_IdCompany",
                        column: x => x.IdCompany,
                        principalTable: "Companys",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Licencias_Users_IdUser",
                        column: x => x.IdUser,
                        principalTable: "Users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_Licencias_IdCompany_Estado",
                table: "Licencias",
                columns: new[] { "IdCompany", "Estado" });

            migrationBuilder.CreateIndex(
                name: "IX_Licencias_IdUser_Desde",
                table: "Licencias",
                columns: new[] { "IdUser", "Desde" });

            // Si una empresa ya tenía un concepto propio con código 140, 150 o 160 (Tipo 0 = Remunerativo, BaseCalculo 0 = Horas),
            // se lo mueve a 9140/9150/9160 para que no choque con los de licencias.
            migrationBuilder.Sql(@"UPDATE ""Conceptos"" x SET ""Codigo"" = x.""Codigo"" + 9000
                WHERE x.""Codigo"" IN (140,150,160) AND NOT (x.""Tipo"" = 0 AND x.""BaseCalculo"" = 0 AND x.""MontoFijo"" IS NULL)
                  AND NOT EXISTS (SELECT 1 FROM ""Conceptos"" y WHERE y.""IdCompany"" = x.""IdCompany"" AND y.""Codigo"" = x.""Codigo"" + 9000);");

            // Conceptos de licencias pagas (140, 150 y 160) para cada empresa existente. Editables por el admin.
            migrationBuilder.Sql(@"INSERT INTO ""Conceptos"" (""IdCompany"", ""Codigo"", ""Descripcion"", ""Tipo"", ""BaseCalculo"", ""Porcentaje"", ""IsActive"")
                SELECT c.""Id"", v.cod, v.d, 0, 0, NULL, true
                FROM ""Companys"" c
                CROSS JOIN (VALUES
                  (140, 'Vacaciones'),
                  (150, 'Licencia por enfermedad'),
                  (160, 'Licencia por estudio')
                ) AS v(cod, d)
                WHERE NOT EXISTS (SELECT 1 FROM ""Conceptos"" x WHERE x.""IdCompany"" = c.""Id"" AND x.""Codigo"" = v.cod);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"DELETE FROM ""Conceptos"" WHERE ""Codigo"" IN (140,150,160) AND ""Tipo"" = 0 AND ""BaseCalculo"" = 0;");

            migrationBuilder.DropTable(
                name: "Licencias");
        }
    }
}
