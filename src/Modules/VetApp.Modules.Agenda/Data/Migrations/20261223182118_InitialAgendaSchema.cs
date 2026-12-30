using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VetApp.Modules.Agenda.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialAgendaSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "agenda");

            migrationBuilder.CreateTable(
                name: "AgendamentosVisitas",
                schema: "agenda",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VeterinarioId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProprietarioId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnimalId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Titulo = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Descricao = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    LocalPropriedade = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    InicioUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    FimUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    GoogleEventId = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    DataCriacaoUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AgendamentosVisitas", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "IntegracoesGoogleCalendar",
                schema: "agenda",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccessTokenCriptografado = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    RefreshTokenCriptografado = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    ExpiraEmUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CalendarId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    SincronizacaoAtiva = table.Column<bool>(type: "bit", nullable: false),
                    DataAtualizacaoUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IntegracoesGoogleCalendar", x => x.UserId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AgendamentosVisitas_ProprietarioId_InicioUtc",
                schema: "agenda",
                table: "AgendamentosVisitas",
                columns: new[] { "ProprietarioId", "InicioUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AgendamentosVisitas_VeterinarioId_InicioUtc",
                schema: "agenda",
                table: "AgendamentosVisitas",
                columns: new[] { "VeterinarioId", "InicioUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AgendamentosVisitas",
                schema: "agenda");

            migrationBuilder.DropTable(
                name: "IntegracoesGoogleCalendar",
                schema: "agenda");
        }
    }
}
