using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PlataformaAutogestion.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddSacTipoLiquidacion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Tipo",
                table: "Liquidations",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // Si una empresa ya tenía un concepto propio con código 180 (Tipo 0 = Remunerativo, BaseCalculo 0 = Horas), se lo mueve
            // a 9180 para que no choque con el del SAC.
            migrationBuilder.Sql(@"UPDATE ""Conceptos"" x SET ""Codigo"" = x.""Codigo"" + 9000
                WHERE x.""Codigo"" = 180 AND NOT (x.""Tipo"" = 0 AND x.""BaseCalculo"" = 0 AND x.""MontoFijo"" IS NULL)
                  AND NOT EXISTS (SELECT 1 FROM ""Conceptos"" y WHERE y.""IdCompany"" = x.""IdCompany"" AND y.""Codigo"" = x.""Codigo"" + 9000);");

            // Concepto del aguinaldo para cada empresa existente. Editable (solo se activa o desactiva: el 50% lo fija la ley).
            migrationBuilder.Sql(@"INSERT INTO ""Conceptos"" (""IdCompany"", ""Codigo"", ""Descripcion"", ""Tipo"", ""BaseCalculo"", ""Porcentaje"", ""IsActive"")
                SELECT c.""Id"", 180, 'SAC (Ley 23.041)', 0, 0, NULL, true
                FROM ""Companys"" c
                WHERE NOT EXISTS (SELECT 1 FROM ""Conceptos"" x WHERE x.""IdCompany"" = c.""Id"" AND x.""Codigo"" = 180);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"DELETE FROM ""Conceptos"" WHERE ""Codigo"" = 180 AND ""Tipo"" = 0 AND ""BaseCalculo"" = 0;");

            migrationBuilder.DropColumn(
                name: "Tipo",
                table: "Liquidations");
        }
    }
}
