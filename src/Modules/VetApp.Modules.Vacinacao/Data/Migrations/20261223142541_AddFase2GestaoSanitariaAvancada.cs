using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace VetApp.Modules.Vacinacao.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddFase2GestaoSanitariaAvancada : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CampanhaProfilaticaId",
                schema: "vacinacao",
                table: "RegistrosVacinasVermifugos",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CarenciaCarneDias",
                schema: "vacinacao",
                table: "RegistrosVacinasVermifugos",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CarenciaLeiteDias",
                schema: "vacinacao",
                table: "RegistrosVacinasVermifugos",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "DataLiberacaoCarne",
                schema: "vacinacao",
                table: "RegistrosVacinasVermifugos",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "DataLiberacaoLeite",
                schema: "vacinacao",
                table: "RegistrosVacinasVermifugos",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "GrupoQuimico",
                schema: "vacinacao",
                table: "RegistrosVacinasVermifugos",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PrincipioAtivo",
                schema: "vacinacao",
                table: "RegistrosVacinasVermifugos",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CampanhasProfilaticasRegionais",
                schema: "vacinacao",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NomeCampanha = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    DoencaAlvo = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Uf = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: false),
                    EspecieAlvo = table.Column<int>(type: "int", nullable: false),
                    MesInicio = table.Column<int>(type: "int", nullable: false),
                    MesFim = table.Column<int>(type: "int", nullable: false),
                    FaixaEtariaMinMeses = table.Column<int>(type: "int", nullable: true),
                    FaixaEtariaMaxMeses = table.Column<int>(type: "int", nullable: true),
                    Obrigatoria = table.Column<bool>(type: "bit", nullable: false),
                    Observacoes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Ativa = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampanhasProfilaticasRegionais", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RegistrosAplicacoesMedicamentos",
                schema: "vacinacao",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnimalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NomeProduto = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    PrincipioAtivo = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    GrupoQuimico = table.Column<int>(type: "int", nullable: true),
                    DataAplicacao = table.Column<DateOnly>(type: "date", nullable: false),
                    DosagemAplicada = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CarenciaCarneDias = table.Column<int>(type: "int", nullable: true),
                    CarenciaLeiteDias = table.Column<int>(type: "int", nullable: true),
                    DataLiberacaoCarne = table.Column<DateOnly>(type: "date", nullable: true),
                    DataLiberacaoLeite = table.Column<DateOnly>(type: "date", nullable: true),
                    Observacoes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RegistradoPorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DataCadastroUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegistrosAplicacoesMedicamentos", x => x.Id);
                });

            migrationBuilder.InsertData(
                schema: "vacinacao",
                table: "CampanhasProfilaticasRegionais",
                columns: new[] { "Id", "Ativa", "DoencaAlvo", "EspecieAlvo", "FaixaEtariaMaxMeses", "FaixaEtariaMinMeses", "MesFim", "MesInicio", "NomeCampanha", "Obrigatoria", "Observacoes", "Uf" },
                values: new object[,]
                {
                    { new Guid("11111111-1111-4111-8111-000000000001"), true, "Brucelose", 1, 8, 3, 12, 1, "Vacinação Obrigatória contra Brucelose (PNCEBT)", true, "Dose única obrigatória em fêmeas bovinas entre 3 e 8 meses de idade (vacina B19 ou RB51) sob responsabilidade de médico veterinário cadastrado.", "BR" },
                    { new Guid("11111111-1111-4111-8111-000000000002"), true, "Raiva", 1, null, 3, 12, 1, "Campanha Preventiva contra Raiva dos Herbívoros (Bovinos)", false, "Reforço anual recomendado em todo o rebanho bovino a partir de 3 meses, obrigatório em áreas de foco conforme defesa sanitária estadual.", "BR" },
                    { new Guid("11111111-1111-4111-8111-000000000003"), true, "Clostridiose", 1, null, 3, 12, 1, "Imunização contra Clostridioses (Bovinos)", false, "Vacinação anual contra carbúnculo sintomático, botulismo e enterotoxemias, com reforço em 30 dias para primovacinados.", "BR" },
                    { new Guid("11111111-1111-4111-8111-000000000004"), true, "Aftosa", 1, null, 0, 5, 5, "Calendário Sanitário — Febre Aftosa (Etapa Maio - MG)", false, "Referência histórica/sanitária para acompanhamento em Minas Gerais (observar status vigente de zona livre sem vacinação do MAPA).", "MG" },
                    { new Guid("11111111-1111-4111-8111-000000000005"), true, "Aftosa", 1, null, 0, 5, 5, "Calendário Sanitário — Febre Aftosa (Etapa Maio - SP)", false, "Referência histórica/sanitária para acompanhamento em São Paulo (observar status vigente de zona livre sem vacinação do MAPA).", "SP" },
                    { new Guid("11111111-1111-4111-8111-000000000006"), true, "Aftosa", 1, 24, 0, 11, 11, "Calendário Sanitário — Febre Aftosa (Etapa Novembro - GO)", false, "Referência histórica/sanitária de bovinos até 24 meses em Goiás (observar status vigente de zona livre sem vacinação do MAPA).", "GO" },
                    { new Guid("11111111-1111-4111-8111-000000000007"), true, "Influenza", 2, null, 4, 12, 1, "Vacinação Preventiva contra Influenza Equina e Tétano", true, "Exigida para trânsito, provas e aglomerações equestres; reforço semestral/anual conforme regulamento estadual.", "BR" },
                    { new Guid("11111111-1111-4111-8111-000000000008"), true, "Encefalomielite", 2, null, 4, 11, 8, "Vacinação Preventiva contra Encefalomielite Equina", false, "Recomendada antes do período chuvoso devido à maior circulação de vetores.", "BR" },
                    { new Guid("11111111-1111-4111-8111-000000000009"), true, "Raiva", 2, null, 4, 12, 1, "Campanha Preventiva contra Raiva dos Herbívoros (Equinos)", false, "Reforço anual recomendado em todo o plantel equino.", "BR" },
                    { new Guid("11111111-1111-4111-8111-000000000010"), true, "Clostridiose", 3, null, 2, 12, 1, "Imunização contra Clostridioses e Linfadenite (Caprinos)", false, "Reforço anual em caprinos adultos e pré-parto em matrizes.", "BR" },
                    { new Guid("11111111-1111-4111-8111-000000000011"), true, "Raiva", 3, null, 3, 12, 1, "Campanha Preventiva contra Raiva dos Herbívoros (Caprinos)", false, "Reforço anual em regiões endêmicas para raiva dos herbívoros.", "BR" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_CampanhasProfilaticasRegionais_Uf_EspecieAlvo",
                schema: "vacinacao",
                table: "CampanhasProfilaticasRegionais",
                columns: new[] { "Uf", "EspecieAlvo" });

            migrationBuilder.CreateIndex(
                name: "IX_RegistrosAplicacoesMedicamentos_AnimalId",
                schema: "vacinacao",
                table: "RegistrosAplicacoesMedicamentos",
                column: "AnimalId");

            migrationBuilder.CreateIndex(
                name: "IX_RegistrosAplicacoesMedicamentos_AnimalId_DataAplicacao",
                schema: "vacinacao",
                table: "RegistrosAplicacoesMedicamentos",
                columns: new[] { "AnimalId", "DataAplicacao" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CampanhasProfilaticasRegionais",
                schema: "vacinacao");

            migrationBuilder.DropTable(
                name: "RegistrosAplicacoesMedicamentos",
                schema: "vacinacao");

            migrationBuilder.DropColumn(
                name: "CampanhaProfilaticaId",
                schema: "vacinacao",
                table: "RegistrosVacinasVermifugos");

            migrationBuilder.DropColumn(
                name: "CarenciaCarneDias",
                schema: "vacinacao",
                table: "RegistrosVacinasVermifugos");

            migrationBuilder.DropColumn(
                name: "CarenciaLeiteDias",
                schema: "vacinacao",
                table: "RegistrosVacinasVermifugos");

            migrationBuilder.DropColumn(
                name: "DataLiberacaoCarne",
                schema: "vacinacao",
                table: "RegistrosVacinasVermifugos");

            migrationBuilder.DropColumn(
                name: "DataLiberacaoLeite",
                schema: "vacinacao",
                table: "RegistrosVacinasVermifugos");

            migrationBuilder.DropColumn(
                name: "GrupoQuimico",
                schema: "vacinacao",
                table: "RegistrosVacinasVermifugos");

            migrationBuilder.DropColumn(
                name: "PrincipioAtivo",
                schema: "vacinacao",
                table: "RegistrosVacinasVermifugos");
        }
    }
}
