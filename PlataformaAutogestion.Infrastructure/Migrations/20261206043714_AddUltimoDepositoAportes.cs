using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PlataformaAutogestion.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddUltimoDepositoAportes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BancoUltimoDeposito",
                table: "Liquidations",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "FechaUltimoDeposito",
                table: "Liquidations",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PeriodoUltimoDeposito",
                table: "Liquidations",
                type: "character varying(7)",
                maxLength: 7,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BancoUltimoDeposito",
                table: "Liquidations");

            migrationBuilder.DropColumn(
                name: "FechaUltimoDeposito",
                table: "Liquidations");

            migrationBuilder.DropColumn(
                name: "PeriodoUltimoDeposito",
                table: "Liquidations");
        }
    }
}
