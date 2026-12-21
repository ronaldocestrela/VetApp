using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VetApp.Modules.Identidade.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddProprietarioPendenteSupport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CadastradoPorVeterinarioId",
                schema: "identity",
                table: "AspNetUsers",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "CadastroPendente",
                schema: "identity",
                table: "AspNetUsers",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "TelefoneNormalizado",
                schema: "identity",
                table: "AspNetUsers",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_CadastradoPorVeterinarioId",
                schema: "identity",
                table: "AspNetUsers",
                column: "CadastradoPorVeterinarioId");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_TelefoneNormalizado",
                schema: "identity",
                table: "AspNetUsers",
                column: "TelefoneNormalizado");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AspNetUsers_CadastradoPorVeterinarioId",
                schema: "identity",
                table: "AspNetUsers");

            migrationBuilder.DropIndex(
                name: "IX_AspNetUsers_TelefoneNormalizado",
                schema: "identity",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "CadastradoPorVeterinarioId",
                schema: "identity",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "CadastroPendente",
                schema: "identity",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "TelefoneNormalizado",
                schema: "identity",
                table: "AspNetUsers");
        }
    }
}
