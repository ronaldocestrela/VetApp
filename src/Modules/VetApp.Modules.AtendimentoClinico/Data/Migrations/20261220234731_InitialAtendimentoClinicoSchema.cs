using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VetApp.Modules.AtendimentoClinico.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialAtendimentoClinicoSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "clinico");

            migrationBuilder.CreateTable(
                name: "AtendimentosClinicos",
                schema: "clinico",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnimalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VeterinarioId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DataAtendimentoUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DataCadastroUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    QueixaPrincipal = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    HistoricoMedicoPregresso = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    FormaContencao = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Temperamento = table.Column<int>(type: "int", nullable: true),
                    NivelConsciencia = table.Column<int>(type: "int", nullable: true),
                    Postura = table.Column<int>(type: "int", nullable: true),
                    EstadoNutricional = table.Column<int>(type: "int", nullable: true),
                    FrequenciaCardiacaBpm = table.Column<int>(type: "int", nullable: true),
                    ClassificacaoFC = table.Column<int>(type: "int", nullable: true),
                    FrequenciaRespiratoriaMpm = table.Column<int>(type: "int", nullable: true),
                    ClassificacaoFR = table.Column<int>(type: "int", nullable: true),
                    TemperaturaCelsius = table.Column<decimal>(type: "decimal(4,1)", precision: 4, scale: 1, nullable: true),
                    ClassificacaoTemp = table.Column<int>(type: "int", nullable: true),
                    Hidratacao = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Mucosa = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    GloboOcular = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Comportamento = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    TempoPreenchimentoCapilar = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Pulso = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    SuspeitaClinica = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    ExamesComplementares = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Prognostico = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    PrescricaoTratamentos = table.Column<string>(type: "nvarchar(3000)", maxLength: 3000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AtendimentosClinicos", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ExamesSistemas",
                schema: "clinico",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AtendimentoClinicoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Sistema = table.Column<int>(type: "int", nullable: false),
                    Inspecao = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Ausculta = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Palpacao = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Percussao = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExamesSistemas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExamesSistemas_AtendimentosClinicos_AtendimentoClinicoId",
                        column: x => x.AtendimentoClinicoId,
                        principalSchema: "clinico",
                        principalTable: "AtendimentosClinicos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AtendimentosClinicos_AnimalId_DataAtendimentoUtc",
                schema: "clinico",
                table: "AtendimentosClinicos",
                columns: new[] { "AnimalId", "DataAtendimentoUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AtendimentosClinicos_VeterinarioId",
                schema: "clinico",
                table: "AtendimentosClinicos",
                column: "VeterinarioId");

            migrationBuilder.CreateIndex(
                name: "UX_ExamesSistemas_AtendimentoClinicoId_Sistema",
                schema: "clinico",
                table: "ExamesSistemas",
                columns: new[] { "AtendimentoClinicoId", "Sistema" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ExamesSistemas",
                schema: "clinico");

            migrationBuilder.DropTable(
                name: "AtendimentosClinicos",
                schema: "clinico");
        }
    }
}
