using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VetApp.Modules.Identidade.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPixAndTrialFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ChavePix",
                schema: "identity",
                table: "VeterinariosPerfis",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CidadePix",
                schema: "identity",
                table: "VeterinariosPerfis",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NomeBeneficiarioPix",
                schema: "identity",
                table: "VeterinariosPerfis",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DataFimTrialUtc",
                schema: "identity",
                table: "AspNetUsers",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "DataInicioTrialUtc",
                schema: "identity",
                table: "AspNetUsers",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<int>(
                name: "StatusPlano",
                schema: "identity",
                table: "AspNetUsers",
                type: "int",
                nullable: false,
                defaultValue: 1);

            // Garante 14 dias de trial a partir da migração para contas pré-existentes no banco.
            migrationBuilder.Sql(
                "UPDATE [identity].[AspNetUsers] SET [DataInicioTrialUtc] = GETUTCDATE(), [DataFimTrialUtc] = DATEADD(day, 14, GETUTCDATE()) WHERE [DataFimTrialUtc] < '2000-01-01';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ChavePix",
                schema: "identity",
                table: "VeterinariosPerfis");

            migrationBuilder.DropColumn(
                name: "CidadePix",
                schema: "identity",
                table: "VeterinariosPerfis");

            migrationBuilder.DropColumn(
                name: "NomeBeneficiarioPix",
                schema: "identity",
                table: "VeterinariosPerfis");

            migrationBuilder.DropColumn(
                name: "DataFimTrialUtc",
                schema: "identity",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "DataInicioTrialUtc",
                schema: "identity",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "StatusPlano",
                schema: "identity",
                table: "AspNetUsers");
        }
    }
}
