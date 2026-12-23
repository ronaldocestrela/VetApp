using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VetApp.Modules.Animais.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddFase4RastreabilidadeDocumentosGenealogia : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "DataDesmama",
                schema: "animais",
                table: "Animais",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "DataNascimento",
                schema: "animais",
                table: "Animais",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LinhagemGenetica",
                schema: "animais",
                table: "Animais",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MaeId",
                schema: "animais",
                table: "Animais",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NomeMaeExterno",
                schema: "animais",
                table: "Animais",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NomePaiExterno",
                schema: "animais",
                table: "Animais",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PaiId",
                schema: "animais",
                table: "Animais",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PesoDesmamaKg",
                schema: "animais",
                table: "Animais",
                type: "decimal(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PesoNascimentoKg",
                schema: "animais",
                table: "Animais",
                type: "decimal(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DocumentosSanitariosOficiais",
                schema: "animais",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnimalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Tipo = table.Column<int>(type: "int", nullable: false),
                    NumeroDocumento = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    LaboratorioOrgaoEmissor = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    DataEmissao = table.Column<DateOnly>(type: "date", nullable: false),
                    DataValidade = table.Column<DateOnly>(type: "date", nullable: true),
                    Resultado = table.Column<int>(type: "int", nullable: false),
                    ArquivoStorageKey = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    NomeArquivoOriginal = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    RegistradoPorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DataCriacaoUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentosSanitariosOficiais", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DocumentosSanitariosOficiais_Animais_AnimalId",
                        column: x => x.AnimalId,
                        principalSchema: "animais",
                        principalTable: "Animais",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "IdentificadoresAnimais",
                schema: "animais",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnimalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProprietarioId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Tipo = table.Column<int>(type: "int", nullable: false),
                    Codigo = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    CodigoNormalizado = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Ativo = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    DataVinculoUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IdentificadoresAnimais", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IdentificadoresAnimais_Animais_AnimalId",
                        column: x => x.AnimalId,
                        principalSchema: "animais",
                        principalTable: "Animais",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Animais_MaeId",
                schema: "animais",
                table: "Animais",
                column: "MaeId");

            migrationBuilder.CreateIndex(
                name: "IX_Animais_PaiId",
                schema: "animais",
                table: "Animais",
                column: "PaiId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentosSanitariosOficiais_AnimalId_Tipo",
                schema: "animais",
                table: "DocumentosSanitariosOficiais",
                columns: new[] { "AnimalId", "Tipo" });

            migrationBuilder.CreateIndex(
                name: "IX_IdentificadoresAnimais_AnimalId_Ativo",
                schema: "animais",
                table: "IdentificadoresAnimais",
                columns: new[] { "AnimalId", "Ativo" });

            migrationBuilder.CreateIndex(
                name: "IX_IdentificadoresAnimais_CodigoNormalizado",
                schema: "animais",
                table: "IdentificadoresAnimais",
                column: "CodigoNormalizado");

            migrationBuilder.CreateIndex(
                name: "UX_IdentificadoresAnimais_Proprietario_Tipo_Codigo_Ativo",
                schema: "animais",
                table: "IdentificadoresAnimais",
                columns: new[] { "ProprietarioId", "Tipo", "CodigoNormalizado" },
                unique: true,
                filter: "[Ativo] = 1");

            migrationBuilder.AddForeignKey(
                name: "FK_Animais_Animais_MaeId",
                schema: "animais",
                table: "Animais",
                column: "MaeId",
                principalSchema: "animais",
                principalTable: "Animais",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Animais_Animais_PaiId",
                schema: "animais",
                table: "Animais",
                column: "PaiId",
                principalSchema: "animais",
                principalTable: "Animais",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Animais_Animais_MaeId",
                schema: "animais",
                table: "Animais");

            migrationBuilder.DropForeignKey(
                name: "FK_Animais_Animais_PaiId",
                schema: "animais",
                table: "Animais");

            migrationBuilder.DropTable(
                name: "DocumentosSanitariosOficiais",
                schema: "animais");

            migrationBuilder.DropTable(
                name: "IdentificadoresAnimais",
                schema: "animais");

            migrationBuilder.DropIndex(
                name: "IX_Animais_MaeId",
                schema: "animais",
                table: "Animais");

            migrationBuilder.DropIndex(
                name: "IX_Animais_PaiId",
                schema: "animais",
                table: "Animais");

            migrationBuilder.DropColumn(
                name: "DataDesmama",
                schema: "animais",
                table: "Animais");

            migrationBuilder.DropColumn(
                name: "DataNascimento",
                schema: "animais",
                table: "Animais");

            migrationBuilder.DropColumn(
                name: "LinhagemGenetica",
                schema: "animais",
                table: "Animais");

            migrationBuilder.DropColumn(
                name: "MaeId",
                schema: "animais",
                table: "Animais");

            migrationBuilder.DropColumn(
                name: "NomeMaeExterno",
                schema: "animais",
                table: "Animais");

            migrationBuilder.DropColumn(
                name: "NomePaiExterno",
                schema: "animais",
                table: "Animais");

            migrationBuilder.DropColumn(
                name: "PaiId",
                schema: "animais",
                table: "Animais");

            migrationBuilder.DropColumn(
                name: "PesoDesmamaKg",
                schema: "animais",
                table: "Animais");

            migrationBuilder.DropColumn(
                name: "PesoNascimentoKg",
                schema: "animais",
                table: "Animais");
        }
    }
}
