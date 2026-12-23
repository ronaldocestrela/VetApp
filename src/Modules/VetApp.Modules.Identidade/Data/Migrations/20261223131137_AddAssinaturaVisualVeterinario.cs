using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VetApp.Modules.Identidade.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAssinaturaVisualVeterinario : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AssinaturaStorageKey",
                schema: "identity",
                table: "VeterinariosPerfis",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AssinaturaStorageKey",
                schema: "identity",
                table: "VeterinariosPerfis");
        }
    }
}
