using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VetApp.Modules.AtendimentoClinico.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddDocumentosClinicos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DocumentosClinicos",
                schema: "clinico",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AtendimentoId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AnimalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VeterinarioId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Tipo = table.Column<int>(type: "int", nullable: false),
                    ConteudoEstruturadoJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CodigoVerificacao = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    DataEmissaoUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentosClinicos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DocumentosClinicos_AtendimentosClinicos_AtendimentoId",
                        column: x => x.AtendimentoId,
                        principalSchema: "clinico",
                        principalTable: "AtendimentosClinicos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentosClinicos_AnimalId_DataEmissaoUtc",
                schema: "clinico",
                table: "DocumentosClinicos",
                columns: new[] { "AnimalId", "DataEmissaoUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentosClinicos_AtendimentoId",
                schema: "clinico",
                table: "DocumentosClinicos",
                column: "AtendimentoId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentosClinicos_VeterinarioId",
                schema: "clinico",
                table: "DocumentosClinicos",
                column: "VeterinarioId");

            migrationBuilder.CreateIndex(
                name: "UX_DocumentosClinicos_CodigoVerificacao",
                schema: "clinico",
                table: "DocumentosClinicos",
                column: "CodigoVerificacao",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DocumentosClinicos",
                schema: "clinico");
        }
    }
}
