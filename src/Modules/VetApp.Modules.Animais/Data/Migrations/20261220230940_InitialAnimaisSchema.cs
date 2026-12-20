using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VetApp.Modules.Animais.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialAnimaisSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "animais");

            migrationBuilder.CreateTable(
                name: "Animais",
                schema: "animais",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProprietarioId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Nome = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Especie = table.Column<int>(type: "int", nullable: false),
                    Raca = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    IdadeMeses = table.Column<int>(type: "int", nullable: true),
                    TamanhoCm = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: true),
                    PesoKg = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: true),
                    Alimentacao = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    AmbienteVive = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Ativo = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    DataCadastroUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DataAtualizacaoUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Animais", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Animais_Especie",
                schema: "animais",
                table: "Animais",
                column: "Especie");

            migrationBuilder.CreateIndex(
                name: "IX_Animais_ProprietarioId",
                schema: "animais",
                table: "Animais",
                column: "ProprietarioId");

            migrationBuilder.CreateIndex(
                name: "IX_Animais_ProprietarioId_Ativo",
                schema: "animais",
                table: "Animais",
                columns: new[] { "ProprietarioId", "Ativo" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Animais",
                schema: "animais");
        }
    }
}
