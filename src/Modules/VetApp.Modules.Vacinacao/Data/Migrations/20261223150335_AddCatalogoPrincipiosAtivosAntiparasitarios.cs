using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace VetApp.Modules.Vacinacao.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCatalogoPrincipiosAtivosAntiparasitarios : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PrincipiosAtivosAntiparasitarios",
                schema: "vacinacao",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Nome = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    NomeNormalizado = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    GrupoQuimico = table.Column<int>(type: "int", nullable: false),
                    TipoPrincipal = table.Column<int>(type: "int", nullable: true),
                    Descricao = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Ativo = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PrincipiosAtivosAntiparasitarios", x => x.Id);
                });

            migrationBuilder.InsertData(
                schema: "vacinacao",
                table: "PrincipiosAtivosAntiparasitarios",
                columns: new[] { "Id", "Ativo", "Descricao", "GrupoQuimico", "Nome", "NomeNormalizado", "TipoPrincipal" },
                values: new object[,]
                {
                    { new Guid("22222222-2222-4222-8222-000000000001"), true, "Endectocida de amplo espectro contra nematódeos gastrointestinais, bernes e carrapatos.", 1, "Ivermectina", "IVERMECTINA", null },
                    { new Guid("22222222-2222-4222-8222-000000000002"), true, "Lactona macrocíclica de ação prolongada para controle de endo e ectoparasitas.", 1, "Doramectina", "DORAMECTINA", null },
                    { new Guid("22222222-2222-4222-8222-000000000003"), true, "Endectocida indicado no controle de verminoses gastrointestinais e ectoparasitas.", 1, "Abamectina", "ABAMECTINA", null },
                    { new Guid("22222222-2222-4222-8222-000000000004"), true, "Milbemicina de amplo espectro e baixa toxicidade, utilizada em bovinos, equinos e caprinos.", 1, "Moxidectina", "MOXIDECTINA", null },
                    { new Guid("22222222-2222-4222-8222-000000000005"), true, "Endectocida pour-on com carência reduzida/zero para leite em vacas em lactação.", 1, "Eprinomectina", "EPRINOMECTINA", null },
                    { new Guid("22222222-2222-4222-8222-000000000006"), true, "Anti-helmíntico de amplo espectro contra nematódeos, cestódeos e trematódeos adultos.", 2, "Albendazol", "ALBENDAZOL", 2 },
                    { new Guid("22222222-2222-4222-8222-000000000007"), true, "Anti-helmíntico oral seguro para bovinos, equinos e caprinos, inclusive fêmeas gestantes.", 2, "Fenbendazol", "FENBENDAZOL", 2 },
                    { new Guid("22222222-2222-4222-8222-000000000008"), true, "Benzimidazol com ação contra formas adultas e larvais de nematódeos gastrointestinais e pulmonares.", 2, "Oxfendazol", "OXFENDAZOL", 2 },
                    { new Guid("22222222-2222-4222-8222-000000000009"), true, "Sulfóxido de albendazol injetável de amplo espectro para controle de verminoses.", 2, "Ricobendazol", "RICOBENDAZOL", 2 },
                    { new Guid("22222222-2222-4222-8222-000000000010"), true, "Anti-helmíntico nematocida de ação rápida, importante alternativa no rodízio de vermífugos.", 3, "Levamisol", "LEVAMISOL", 2 },
                    { new Guid("22222222-2222-4222-8222-000000000011"), true, "Organofosforado utilizado no controle de bernes, bicheiras, piolhos e alguns helmintos.", 4, "Triclorfon", "TRICLORFON", null },
                    { new Guid("22222222-2222-4222-8222-000000000012"), true, "Ectoparasiticida organofosforado utilizado em banhos e formulações carrapaticidas/mosquicidas.", 4, "Clorpirifós", "CLORPIRIFOS", 3 },
                    { new Guid("22222222-2222-4222-8222-000000000013"), true, "Organofosforado de ação rápida para controle de carrapatos, moscas e bicheiras.", 4, "Diclorvós", "DICLORVOS", 3 },
                    { new Guid("22222222-2222-4222-8222-000000000014"), true, "Ectoparasiticida indicado no controle de carrapatos e piolhos em grandes animais.", 4, "Coumafós", "COUMAFOS", 3 },
                    { new Guid("22222222-2222-4222-8222-000000000015"), true, "Piretroide sintético para controle de carrapatos e mosca-dos-chifres.", 5, "Cipermetrina", "CIPERMETRINA", 3 },
                    { new Guid("22222222-2222-4222-8222-000000000016"), true, "Piretroide de amplo uso no controle de carrapatos, moscas e piolhos.", 5, "Deltametrina", "DELTAMETRINA", 3 },
                    { new Guid("22222222-2222-4222-8222-000000000017"), true, "Piretroide pour-on com ação específica sobre carrapatos em bovinos.", 5, "Flumetrina", "FLUMETRINA", 3 },
                    { new Guid("22222222-2222-4222-8222-000000000018"), true, "Piretroide sintético utilizado em pulverizações e formulações carrapaticidas.", 5, "Alfacipermetrina", "ALFACIPERMETRINA", 3 },
                    { new Guid("22222222-2222-4222-8222-000000000019"), true, "Salicilanilida com ação prolongada contra Haemonchus contortus, Fasciola hepatica e berne.", 6, "Closantel", "CLOSANTEL", 2 },
                    { new Guid("22222222-2222-4222-8222-000000000020"), true, "Fasciolicida e anti-helmíntico injetável indicado contra Haemonchus e Fasciola.", 6, "Nitroxinil", "NITROXINIL", 2 },
                    { new Guid("22222222-2222-4222-8222-000000000021"), true, "Carrapaticida e sarnicida da classe das formamidinas, amplamente usado em pulverização e imersão.", 7, "Amitraz", "AMITRAZ", 3 },
                    { new Guid("22222222-2222-4222-8222-000000000022"), true, "Ectoparasiticida pour-on de ação prolongada contra carrapatos, bernes e mosca-dos-chifres.", 8, "Fipronil", "FIPRONIL", 3 },
                    { new Guid("22222222-2222-4222-8222-000000000023"), true, "Inibidor do desenvolvimento de carrapatos (síntese de quitina) aplicado em formulação pour-on.", 9, "Fluazuron", "FLUAZURON", 3 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_PrincipiosAtivosAntiparasitarios_GrupoQuimico",
                schema: "vacinacao",
                table: "PrincipiosAtivosAntiparasitarios",
                column: "GrupoQuimico");

            migrationBuilder.CreateIndex(
                name: "UX_PrincipiosAtivosAntiparasitarios_NomeNormalizado",
                schema: "vacinacao",
                table: "PrincipiosAtivosAntiparasitarios",
                column: "NomeNormalizado",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PrincipiosAtivosAntiparasitarios",
                schema: "vacinacao");
        }
    }
}
