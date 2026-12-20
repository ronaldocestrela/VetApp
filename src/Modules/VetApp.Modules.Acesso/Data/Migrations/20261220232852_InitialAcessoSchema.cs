using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VetApp.Modules.Acesso.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialAcessoSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "acesso");

            migrationBuilder.CreateTable(
                name: "AcessosVeterinarios",
                schema: "acesso",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnimalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProprietarioId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VeterinarioId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DataConcessaoUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DataRevogacaoUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Ativo = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AcessosVeterinarios", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ConvitesAcesso",
                schema: "acesso",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnimalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProprietarioId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CodigoAcesso = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    DataCriacaoUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiraEmUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Utilizado = table.Column<bool>(type: "bit", nullable: false),
                    DataUtilizacaoUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConvitesAcesso", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AcessosVeterinarios_AnimalId_Ativo",
                schema: "acesso",
                table: "AcessosVeterinarios",
                columns: new[] { "AnimalId", "Ativo" });

            migrationBuilder.CreateIndex(
                name: "IX_AcessosVeterinarios_VeterinarioId_AnimalId_Ativo",
                schema: "acesso",
                table: "AcessosVeterinarios",
                columns: new[] { "VeterinarioId", "AnimalId", "Ativo" });

            migrationBuilder.CreateIndex(
                name: "IX_AcessosVeterinarios_VeterinarioId_Ativo",
                schema: "acesso",
                table: "AcessosVeterinarios",
                columns: new[] { "VeterinarioId", "Ativo" });

            migrationBuilder.CreateIndex(
                name: "IX_ConvitesAcesso_AnimalId_Utilizado_ExpiraEmUtc",
                schema: "acesso",
                table: "ConvitesAcesso",
                columns: new[] { "AnimalId", "Utilizado", "ExpiraEmUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_ConvitesAcesso_CodigoAcesso",
                schema: "acesso",
                table: "ConvitesAcesso",
                column: "CodigoAcesso",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AcessosVeterinarios",
                schema: "acesso");

            migrationBuilder.DropTable(
                name: "ConvitesAcesso",
                schema: "acesso");
        }
    }
}
