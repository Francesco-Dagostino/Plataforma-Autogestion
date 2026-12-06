using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PlataformaAutogestion.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class FreezeValorDiarioLicencia : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "ValorDiarioAplicado",
                table: "Licencias",
                type: "numeric",
                nullable: false,
                defaultValue: 0m);

            // Licencias pagas ya aprobadas (de una base que tenía AddLicencias): se les congela el valor con el cargo actual.
            migrationBuilder.Sql(@"UPDATE ""Licencias"" l SET ""ValorDiarioAplicado"" = round(co.""HorasOrdinariasDia"" * cg.""ValorHora"", 2)
                FROM ""Users"" u JOIN ""Cargos"" cg ON cg.""Id"" = u.""IdCargo"" JOIN ""Companys"" co ON co.""Id"" = u.""IdCompany""
                WHERE l.""IdUser"" = u.""Id"" AND l.""Estado"" = 1 AND l.""Tipo"" <> 3 AND l.""ValorDiarioAplicado"" = 0;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ValorDiarioAplicado",
                table: "Licencias");
        }
    }
}
