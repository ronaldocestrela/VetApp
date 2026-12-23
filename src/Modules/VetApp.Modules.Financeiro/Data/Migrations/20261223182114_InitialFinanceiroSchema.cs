using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VetApp.Modules.Financeiro.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialFinanceiroSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "financeiro");

            migrationBuilder.CreateTable(
                name: "LancamentosCustos",
                schema: "financeiro",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProprietarioId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnimalId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LoteId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AtendimentoId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Categoria = table.Column<int>(type: "int", nullable: false),
                    Descricao = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Valor = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    DataLancamento = table.Column<DateOnly>(type: "date", nullable: false),
                    RatearPorLote = table.Column<bool>(type: "bit", nullable: false),
                    RegistradoPorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DataCriacaoUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LancamentosCustos", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ResumosFinanceirosVisitas",
                schema: "financeiro",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AtendimentoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VeterinarioId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ValorConsulta = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ValorMedicacoes = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ValorDeslocamento = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Desconto = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ValorTotal = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ObservacoesPagamento = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IncluirNoPdf = table.Column<bool>(type: "bit", nullable: false),
                    DataAtualizacaoUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResumosFinanceirosVisitas", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LancamentosCustos_AnimalId",
                schema: "financeiro",
                table: "LancamentosCustos",
                column: "AnimalId");

            migrationBuilder.CreateIndex(
                name: "IX_LancamentosCustos_LoteId",
                schema: "financeiro",
                table: "LancamentosCustos",
                column: "LoteId");

            migrationBuilder.CreateIndex(
                name: "IX_LancamentosCustos_ProprietarioId_DataLancamento",
                schema: "financeiro",
                table: "LancamentosCustos",
                columns: new[] { "ProprietarioId", "DataLancamento" });

            migrationBuilder.CreateIndex(
                name: "IX_ResumosFinanceirosVisitas_AtendimentoId",
                schema: "financeiro",
                table: "ResumosFinanceirosVisitas",
                column: "AtendimentoId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ResumosFinanceirosVisitas_VeterinarioId",
                schema: "financeiro",
                table: "ResumosFinanceirosVisitas",
                column: "VeterinarioId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LancamentosCustos",
                schema: "financeiro");

            migrationBuilder.DropTable(
                name: "ResumosFinanceirosVisitas",
                schema: "financeiro");
        }
    }
}
