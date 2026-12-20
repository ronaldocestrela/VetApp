using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VetApp.Modules.Vacinacao.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialVacinacaoSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "vacinacao");

            migrationBuilder.CreateTable(
                name: "RegistrosVacinasVermifugos",
                schema: "vacinacao",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnimalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Tipo = table.Column<int>(type: "int", nullable: false),
                    NomeProduto = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    DataAplicacao = table.Column<DateOnly>(type: "date", nullable: false),
                    ProximaDose = table.Column<DateOnly>(type: "date", nullable: true),
                    Observacoes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RegistradoPorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DataCadastroUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegistrosVacinasVermifugos", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RegistrosVacinasVermifugos_AnimalId",
                schema: "vacinacao",
                table: "RegistrosVacinasVermifugos",
                column: "AnimalId");

            migrationBuilder.CreateIndex(
                name: "IX_RegistrosVacinasVermifugos_AnimalId_DataAplicacao",
                schema: "vacinacao",
                table: "RegistrosVacinasVermifugos",
                columns: new[] { "AnimalId", "DataAplicacao" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RegistrosVacinasVermifugos",
                schema: "vacinacao");
        }
    }
}
