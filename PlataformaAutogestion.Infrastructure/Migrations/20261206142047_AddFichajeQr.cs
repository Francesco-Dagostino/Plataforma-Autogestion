using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PlataformaAutogestion.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddFichajeQr : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "HoraEntrada",
                table: "Workdays",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "HoraSalida",
                table: "Workdays",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MotivoCorreccion",
                table: "Workdays",
                type: "character varying(250)",
                maxLength: 250,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Origen",
                table: "Workdays",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<long>(
                name: "UltimoPasoFichaje",
                table: "Users",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FichajeSecret",
                table: "Companys",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "HoraEntrada",
                table: "Workdays");

            migrationBuilder.DropColumn(
                name: "HoraSalida",
                table: "Workdays");

            migrationBuilder.DropColumn(
                name: "MotivoCorreccion",
                table: "Workdays");

            migrationBuilder.DropColumn(
                name: "Origen",
                table: "Workdays");

            migrationBuilder.DropColumn(
                name: "UltimoPasoFichaje",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "FichajeSecret",
                table: "Companys");
        }
    }
}
