using VetApp.Modules.Vacinacao.Data.Entities;
using VetApp.Shared.Contracts.Vacinacao;

namespace VetApp.Modules.Vacinacao.Data.Seed;

/// <summary>
/// Semeadura determinística inicial do catálogo de princípios ativos antiparasitários do módulo <c>Vacinacao</c>,
/// derivada diretamente de <see cref="CatalogoAntiparasitariosPadrao"/> para manter paridade com o fallback offline.
/// </summary>
public static class PrincipiosAtivosSeed
{
    /// <summary>
    /// Retorna os princípios ativos antiparasitários iniciais para semeadura via EF Core <c>HasData</c>.
    /// </summary>
    /// <returns>Coleção somente leitura de <see cref="PrincipioAtivoAntiparasitario"/>.</returns>
    public static IReadOnlyList<PrincipioAtivoAntiparasitario> ObterIniciais() =>
        CatalogoAntiparasitariosPadrao.ObterCatalogoPadrao()
            .Select(item => new PrincipioAtivoAntiparasitario
            {
                Id = item.Id,
                Nome = item.Nome,
                NomeNormalizado = CatalogoAntiparasitariosPadrao.NormalizarNome(item.Nome),
                GrupoQuimico = item.GrupoQuimico,
                TipoPrincipal = item.TipoPrincipal,
                Descricao = item.Descricao,
                Ativo = true
            })
            .ToList();
}
