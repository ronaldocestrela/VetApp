using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VetApp.Modules.Reproducao.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialReproducao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "reproducao");

            migrationBuilder.CreateTable(
                name: "EventosReprodutivos",
                schema: "reproducao",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnimalFemeaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnimalReprodutorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    NomeSemenOuReprodutorExterno = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Tipo = table.Column<int>(type: "int", nullable: false),
                    DataEvento = table.Column<DateOnly>(type: "date", nullable: false),
                    MetodoDiagnostico = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ResultadoGestacao = table.Column<int>(type: "int", nullable: true),
                    DataPrevistaParto = table.Column<DateOnly>(type: "date", nullable: true),
                    AnimalCriaId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Observacoes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RegistradoPorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DataCriacaoUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EventosReprodutivos", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EventosReprodutivos_AnimalFemeaId_DataEvento",
                schema: "reproducao",
                table: "EventosReprodutivos",
                columns: new[] { "AnimalFemeaId", "DataEvento" });

            migrationBuilder.CreateIndex(
                name: "IX_EventosReprodutivos_DataPrevistaParto",
                schema: "reproducao",
                table: "EventosReprodutivos",
                column: "DataPrevistaParto");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EventosReprodutivos",
                schema: "reproducao");
        }
    }
}
