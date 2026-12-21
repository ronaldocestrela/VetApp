using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VetApp.Modules.Animais.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCadastradoPorVeterinarioId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CadastradoPorVeterinarioId",
                schema: "animais",
                table: "Animais",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Animais_CadastradoPorVeterinarioId",
                schema: "animais",
                table: "Animais",
                column: "CadastradoPorVeterinarioId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Animais_CadastradoPorVeterinarioId",
                schema: "animais",
                table: "Animais");

            migrationBuilder.DropColumn(
                name: "CadastradoPorVeterinarioId",
                schema: "animais",
                table: "Animais");
        }
    }
}
