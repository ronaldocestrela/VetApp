using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VetApp.Modules.Manejo.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialManejo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "manejo");

            migrationBuilder.CreateTable(
                name: "Lotes",
                schema: "manejo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProprietarioId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Nome = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    PiqueteLocalizacao = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    EspeciePredominante = table.Column<int>(type: "int", nullable: true),
                    Observacoes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Ativo = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    DataCriacaoUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DataAtualizacaoUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Lotes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RegistrosPesagens",
                schema: "manejo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnimalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LoteId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PesoKg = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    DataPesagem = table.Column<DateOnly>(type: "date", nullable: false),
                    Observacoes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RegistradoPorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClientRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RegistradoEmUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegistrosPesagens", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LotesAnimais",
                schema: "manejo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LoteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnimalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DataEntradaUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DataSaidaUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LotesAnimais", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LotesAnimais_Lotes_LoteId",
                        column: x => x.LoteId,
                        principalSchema: "manejo",
                        principalTable: "Lotes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OperacoesManejoLote",
                schema: "manejo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LoteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TipoOperacao = table.Column<int>(type: "int", nullable: false),
                    ExecutadoPorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DataOperacao = table.Column<DateOnly>(type: "date", nullable: false),
                    TotalAnimaisAfetados = table.Column<int>(type: "int", nullable: false),
                    ResumoObservacoes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RegistradoEmUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OperacoesManejoLote", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OperacoesManejoLote_Lotes_LoteId",
                        column: x => x.LoteId,
                        principalSchema: "manejo",
                        principalTable: "Lotes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Lotes_ProprietarioId_Ativo",
                schema: "manejo",
                table: "Lotes",
                columns: new[] { "ProprietarioId", "Ativo" });

            migrationBuilder.CreateIndex(
                name: "IX_LotesAnimais_AnimalId",
                schema: "manejo",
                table: "LotesAnimais",
                column: "AnimalId",
                unique: true,
                filter: "[DataSaidaUtc] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_LotesAnimais_LoteId_DataSaidaUtc",
                schema: "manejo",
                table: "LotesAnimais",
                columns: new[] { "LoteId", "DataSaidaUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_OperacoesManejoLote_LoteId_DataOperacao",
                schema: "manejo",
                table: "OperacoesManejoLote",
                columns: new[] { "LoteId", "DataOperacao" });

            migrationBuilder.CreateIndex(
                name: "IX_RegistrosPesagens_AnimalId_DataPesagem",
                schema: "manejo",
                table: "RegistrosPesagens",
                columns: new[] { "AnimalId", "DataPesagem" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RegistrosPesagens_ClientRequestId",
                schema: "manejo",
                table: "RegistrosPesagens",
                column: "ClientRequestId",
                unique: true,
                filter: "[ClientRequestId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LotesAnimais",
                schema: "manejo");

            migrationBuilder.DropTable(
                name: "OperacoesManejoLote",
                schema: "manejo");

            migrationBuilder.DropTable(
                name: "RegistrosPesagens",
                schema: "manejo");

            migrationBuilder.DropTable(
                name: "Lotes",
                schema: "manejo");
        }
    }
}
