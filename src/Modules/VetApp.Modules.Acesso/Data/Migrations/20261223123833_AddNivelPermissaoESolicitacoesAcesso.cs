using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VetApp.Modules.Acesso.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddNivelPermissaoESolicitacoesAcesso : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "NivelPermissao",
                schema: "acesso",
                table: "ConvitesAcesso",
                type: "int",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.AddColumn<int>(
                name: "NivelPermissao",
                schema: "acesso",
                table: "AcessosVeterinarios",
                type: "int",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.CreateTable(
                name: "SolicitacoesAcesso",
                schema: "acesso",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnimalId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ProprietarioId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VeterinarioId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NivelSolicitado = table.Column<int>(type: "int", nullable: false, defaultValue: 2),
                    Status = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    DataSolicitacaoUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DataDecisaoUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SolicitacoesAcesso", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SolicitacoesAcesso_ProprietarioId_Status_DataSolicitacaoUtc",
                schema: "acesso",
                table: "SolicitacoesAcesso",
                columns: new[] { "ProprietarioId", "Status", "DataSolicitacaoUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_SolicitacoesAcesso_VeterinarioId_ProprietarioId_AnimalId_Status",
                schema: "acesso",
                table: "SolicitacoesAcesso",
                columns: new[] { "VeterinarioId", "ProprietarioId", "AnimalId", "Status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SolicitacoesAcesso",
                schema: "acesso");

            migrationBuilder.DropColumn(
                name: "NivelPermissao",
                schema: "acesso",
                table: "ConvitesAcesso");

            migrationBuilder.DropColumn(
                name: "NivelPermissao",
                schema: "acesso",
                table: "AcessosVeterinarios");
        }
    }
}
