using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VetApp.Modules.Vacinacao.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddClientRequestIdToRegistroVacina : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ClientRequestId",
                schema: "vacinacao",
                table: "RegistrosVacinasVermifugos",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "UX_RegistrosVacinasVermifugos_AnimalId_ClientRequestId",
                schema: "vacinacao",
                table: "RegistrosVacinasVermifugos",
                columns: new[] { "AnimalId", "ClientRequestId" },
                unique: true,
                filter: "[ClientRequestId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_RegistrosVacinasVermifugos_AnimalId_ClientRequestId",
                schema: "vacinacao",
                table: "RegistrosVacinasVermifugos");

            migrationBuilder.DropColumn(
                name: "ClientRequestId",
                schema: "vacinacao",
                table: "RegistrosVacinasVermifugos");
        }
    }
}
