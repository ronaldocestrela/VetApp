using VetApp.Shared.Contracts.Vacinacao;
using Xunit;

namespace VetApp.Tests.Unit.Vacinacao;

/// <summary>
/// Testes unitários em xUnit para <see cref="CatalogoAntiparasitariosPadrao"/> e inferência de grupos químicos.
/// </summary>
public sealed class CatalogoAntiparasitariosXUnitTests
{
    /// <summary>
    /// Garante que o catálogo padrão possui IDs e nomes normalizados únicos e cobre todos os 9 grupos químicos principais.
    /// </summary>
    [Fact]
    public void ObterCatalogoPadrao_DevePossuirIdsENomesUnicosECobrirTodosOsGruposPrincipais()
    {
        var catalogo = CatalogoAntiparasitariosPadrao.ObterCatalogoPadrao();

        Assert.NotEmpty(catalogo);
        Assert.Equal(catalogo.Count, catalogo.Select(x => x.Id).Distinct().Count());
        Assert.Equal(
            catalogo.Count,
            catalogo.Select(x => CatalogoAntiparasitariosPadrao.NormalizarNome(x.Nome)).Distinct().Count());

        var gruposEsperados = new[]
        {
            GrupoQuimicoAntiparasitario.Avermectinas,
            GrupoQuimicoAntiparasitario.Benzimidazois,
            GrupoQuimicoAntiparasitario.Imidazotiazois,
            GrupoQuimicoAntiparasitario.Organofosforados,
            GrupoQuimicoAntiparasitario.Piretroides,
            GrupoQuimicoAntiparasitario.Salicilanilidas,
            GrupoQuimicoAntiparasitario.Formamidinas,
            GrupoQuimicoAntiparasitario.Fenilpirazois,
            GrupoQuimicoAntiparasitario.Benzoilfenilureias
        };

        foreach (var grupo in gruposEsperados)
        {
            Assert.Contains(catalogo, x => x.GrupoQuimico == grupo);
            Assert.False(string.IsNullOrWhiteSpace(CatalogoAntiparasitariosPadrao.ObterRotuloGrupo(grupo)));
        }
    }

    /// <summary>
    /// Garante inferência correta de grupo químico para nomes exatos, sem acento e acompanhados de concentração/apresentação.
    /// </summary>
    /// <param name="texto">Texto do princípio ativo informado.</param>
    /// <param name="esperado">Grupo químico esperado.</param>
    [Theory]
    [InlineData("Ivermectina", GrupoQuimicoAntiparasitario.Avermectinas)]
    [InlineData("ivermectina 1%", GrupoQuimicoAntiparasitario.Avermectinas)]
    [InlineData("clorpirifos", GrupoQuimicoAntiparasitario.Organofosforados)]
    [InlineData("Clorpirifós 50%", GrupoQuimicoAntiparasitario.Organofosforados)]
    [InlineData("Amitraz 12,5%", GrupoQuimicoAntiparasitario.Formamidinas)]
    [InlineData("Fipronil Pour-On", GrupoQuimicoAntiparasitario.Fenilpirazois)]
    [InlineData("Fluazuron 2,5%", GrupoQuimicoAntiparasitario.Benzoilfenilureias)]
    [InlineData("Albendazol 10%", GrupoQuimicoAntiparasitario.Benzimidazois)]
    [InlineData("Levamisol Injetável", GrupoQuimicoAntiparasitario.Imidazotiazois)]
    [InlineData("Alfacipermetrina", GrupoQuimicoAntiparasitario.Piretroides)]
    [InlineData("Closantel 10%", GrupoQuimicoAntiparasitario.Salicilanilidas)]
    public void InferirGrupoQuimico_ComPrincipioCatalogado_DeveRetornarGrupoCorrespondente(
        string texto,
        GrupoQuimicoAntiparasitario esperado)
    {
        var inferido = CatalogoAntiparasitariosPadrao.InferirGrupoQuimico(texto);

        Assert.Equal(esperado, inferido);
    }

    /// <summary>
    /// Garante que texto vazio ou princípio ativo desconhecido retorna nulo sem lançar exceção.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("PrincipioDesconhecidoXYZ")]
    public void InferirGrupoQuimico_ComTextoDesconhecidoOuVazio_DeveRetornarNull(string? texto)
    {
        var inferido = CatalogoAntiparasitariosPadrao.InferirGrupoQuimico(texto);

        Assert.Null(inferido);
    }

    /// <summary>
    /// Garante que o filtro offline do catálogo retorna correspondências por termo sem acento e por grupo químico.
    /// </summary>
    [Fact]
    public void FiltrarCatalogoPadrao_PorTermoEGrupo_DeveFiltrarCorretamente()
    {
        var porTermo = CatalogoAntiparasitariosPadrao.FiltrarCatalogoPadrao(termo: "clorpirifos");
        var item = Assert.Single(porTermo);
        Assert.Equal("Clorpirifós", item.Nome);

        var porGrupo = CatalogoAntiparasitariosPadrao.FiltrarCatalogoPadrao(grupoQuimico: GrupoQuimicoAntiparasitario.Formamidinas);
        var formamidina = Assert.Single(porGrupo);
        Assert.Equal("Amitraz", formamidina.Nome);
    }
}
