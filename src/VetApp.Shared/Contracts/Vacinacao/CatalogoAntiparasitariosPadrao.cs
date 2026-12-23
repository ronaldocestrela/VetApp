using System.Globalization;
using System.Text;

namespace VetApp.Shared.Contracts.Vacinacao;

/// <summary>
/// Catálogo padrão de princípios ativos antiparasitários e rótulos de grupos químicos compartilhado entre
/// backend (seed do banco de dados e inferência) e frontend PWA (fallback 100% offline).
/// </summary>
public static class CatalogoAntiparasitariosPadrao
{
    private static readonly IReadOnlyList<GrupoQuimicoOpcaoDto> OpcoesGrupos =
    [
        new(GrupoQuimicoAntiparasitario.Avermectinas, ObterRotuloGrupo(GrupoQuimicoAntiparasitario.Avermectinas)),
        new(GrupoQuimicoAntiparasitario.Benzimidazois, ObterRotuloGrupo(GrupoQuimicoAntiparasitario.Benzimidazois)),
        new(GrupoQuimicoAntiparasitario.Imidazotiazois, ObterRotuloGrupo(GrupoQuimicoAntiparasitario.Imidazotiazois)),
        new(GrupoQuimicoAntiparasitario.Organofosforados, ObterRotuloGrupo(GrupoQuimicoAntiparasitario.Organofosforados)),
        new(GrupoQuimicoAntiparasitario.Piretroides, ObterRotuloGrupo(GrupoQuimicoAntiparasitario.Piretroides)),
        new(GrupoQuimicoAntiparasitario.Salicilanilidas, ObterRotuloGrupo(GrupoQuimicoAntiparasitario.Salicilanilidas)),
        new(GrupoQuimicoAntiparasitario.Formamidinas, ObterRotuloGrupo(GrupoQuimicoAntiparasitario.Formamidinas)),
        new(GrupoQuimicoAntiparasitario.Fenilpirazois, ObterRotuloGrupo(GrupoQuimicoAntiparasitario.Fenilpirazois)),
        new(GrupoQuimicoAntiparasitario.Benzoilfenilureias, ObterRotuloGrupo(GrupoQuimicoAntiparasitario.Benzoilfenilureias)),
        new(GrupoQuimicoAntiparasitario.Outro, ObterRotuloGrupo(GrupoQuimicoAntiparasitario.Outro))
    ];

    private static readonly IReadOnlyList<PrincipioAtivoCatalogoDto> Catalogo =
    [
        // Avermectinas e milbemicinas (lactonas macrocíclicas)
        CriarItem("22222222-2222-4222-8222-000000000001", "Ivermectina", GrupoQuimicoAntiparasitario.Avermectinas, null, "Endectocida de amplo espectro contra nematódeos gastrointestinais, bernes e carrapatos."),
        CriarItem("22222222-2222-4222-8222-000000000002", "Doramectina", GrupoQuimicoAntiparasitario.Avermectinas, null, "Lactona macrocíclica de ação prolongada para controle de endo e ectoparasitas."),
        CriarItem("22222222-2222-4222-8222-000000000003", "Abamectina", GrupoQuimicoAntiparasitario.Avermectinas, null, "Endectocida indicado no controle de verminoses gastrointestinais e ectoparasitas."),
        CriarItem("22222222-2222-4222-8222-000000000004", "Moxidectina", GrupoQuimicoAntiparasitario.Avermectinas, null, "Milbemicina de amplo espectro e baixa toxicidade, utilizada em bovinos, equinos e caprinos."),
        CriarItem("22222222-2222-4222-8222-000000000005", "Eprinomectina", GrupoQuimicoAntiparasitario.Avermectinas, null, "Endectocida pour-on com carência reduzida/zero para leite em vacas em lactação."),

        // Benzimidazóis
        CriarItem("22222222-2222-4222-8222-000000000006", "Albendazol", GrupoQuimicoAntiparasitario.Benzimidazois, TipoAplicacaoSanitaria.Vermifugo, "Anti-helmíntico de amplo espectro contra nematódeos, cestódeos e trematódeos adultos."),
        CriarItem("22222222-2222-4222-8222-000000000007", "Fenbendazol", GrupoQuimicoAntiparasitario.Benzimidazois, TipoAplicacaoSanitaria.Vermifugo, "Anti-helmíntico oral seguro para bovinos, equinos e caprinos, inclusive fêmeas gestantes."),
        CriarItem("22222222-2222-4222-8222-000000000008", "Oxfendazol", GrupoQuimicoAntiparasitario.Benzimidazois, TipoAplicacaoSanitaria.Vermifugo, "Benzimidazol com ação contra formas adultas e larvais de nematódeos gastrointestinais e pulmonares."),
        CriarItem("22222222-2222-4222-8222-000000000009", "Ricobendazol", GrupoQuimicoAntiparasitario.Benzimidazois, TipoAplicacaoSanitaria.Vermifugo, "Sulfóxido de albendazol injetável de amplo espectro para controle de verminoses."),

        // Imidazotiazóis
        CriarItem("22222222-2222-4222-8222-000000000010", "Levamisol", GrupoQuimicoAntiparasitario.Imidazotiazois, TipoAplicacaoSanitaria.Vermifugo, "Anti-helmíntico nematocida de ação rápida, importante alternativa no rodízio de vermífugos."),

        // Organofosforados
        CriarItem("22222222-2222-4222-8222-000000000011", "Triclorfon", GrupoQuimicoAntiparasitario.Organofosforados, null, "Organofosforado utilizado no controle de bernes, bicheiras, piolhos e alguns helmintos."),
        CriarItem("22222222-2222-4222-8222-000000000012", "Clorpirifós", GrupoQuimicoAntiparasitario.Organofosforados, TipoAplicacaoSanitaria.Carrapaticida, "Ectoparasiticida organofosforado utilizado em banhos e formulações carrapaticidas/mosquicidas."),
        CriarItem("22222222-2222-4222-8222-000000000013", "Diclorvós", GrupoQuimicoAntiparasitario.Organofosforados, TipoAplicacaoSanitaria.Carrapaticida, "Organofosforado de ação rápida para controle de carrapatos, moscas e bicheiras."),
        CriarItem("22222222-2222-4222-8222-000000000014", "Coumafós", GrupoQuimicoAntiparasitario.Organofosforados, TipoAplicacaoSanitaria.Carrapaticida, "Ectoparasiticida indicado no controle de carrapatos e piolhos em grandes animais."),

        // Piretroides sintéticos
        CriarItem("22222222-2222-4222-8222-000000000015", "Cipermetrina", GrupoQuimicoAntiparasitario.Piretroides, TipoAplicacaoSanitaria.Carrapaticida, "Piretroide sintético para controle de carrapatos e mosca-dos-chifres."),
        CriarItem("22222222-2222-4222-8222-000000000016", "Deltametrina", GrupoQuimicoAntiparasitario.Piretroides, TipoAplicacaoSanitaria.Carrapaticida, "Piretroide de amplo uso no controle de carrapatos, moscas e piolhos."),
        CriarItem("22222222-2222-4222-8222-000000000017", "Flumetrina", GrupoQuimicoAntiparasitario.Piretroides, TipoAplicacaoSanitaria.Carrapaticida, "Piretroide pour-on com ação específica sobre carrapatos em bovinos."),
        CriarItem("22222222-2222-4222-8222-000000000018", "Alfacipermetrina", GrupoQuimicoAntiparasitario.Piretroides, TipoAplicacaoSanitaria.Carrapaticida, "Piretroide sintético utilizado em pulverizações e formulações carrapaticidas."),

        // Salicilanilidas e fenóis substituídos
        CriarItem("22222222-2222-4222-8222-000000000019", "Closantel", GrupoQuimicoAntiparasitario.Salicilanilidas, TipoAplicacaoSanitaria.Vermifugo, "Salicilanilida com ação prolongada contra Haemonchus contortus, Fasciola hepatica e berne."),
        CriarItem("22222222-2222-4222-8222-000000000020", "Nitroxinil", GrupoQuimicoAntiparasitario.Salicilanilidas, TipoAplicacaoSanitaria.Vermifugo, "Fasciolicida e anti-helmíntico injetável indicado contra Haemonchus e Fasciola."),

        // Formamidinas
        CriarItem("22222222-2222-4222-8222-000000000021", "Amitraz", GrupoQuimicoAntiparasitario.Formamidinas, TipoAplicacaoSanitaria.Carrapaticida, "Carrapaticida e sarnicida da classe das formamidinas, amplamente usado em pulverização e imersão."),

        // Fenilpirazóis
        CriarItem("22222222-2222-4222-8222-000000000022", "Fipronil", GrupoQuimicoAntiparasitario.Fenilpirazois, TipoAplicacaoSanitaria.Carrapaticida, "Ectoparasiticida pour-on de ação prolongada contra carrapatos, bernes e mosca-dos-chifres."),

        // Benzoilfenilureias
        CriarItem("22222222-2222-4222-8222-000000000023", "Fluazuron", GrupoQuimicoAntiparasitario.Benzoilfenilureias, TipoAplicacaoSanitaria.Carrapaticida, "Inibidor do desenvolvimento de carrapatos (síntese de quitina) aplicado em formulação pour-on.")
    ];

    /// <summary>
    /// Retorna o rótulo amigável de exibição para o <see cref="GrupoQuimicoAntiparasitario"/> informado.
    /// </summary>
    /// <param name="grupo">Grupo químico antiparasitário.</param>
    /// <returns>Descrição textual amigável em português.</returns>
    public static string ObterRotuloGrupo(GrupoQuimicoAntiparasitario grupo) => grupo switch
    {
        GrupoQuimicoAntiparasitario.Avermectinas => "Avermectinas",
        GrupoQuimicoAntiparasitario.Benzimidazois => "Benzimidazóis",
        GrupoQuimicoAntiparasitario.Imidazotiazois => "Imidazotiazóis",
        GrupoQuimicoAntiparasitario.Organofosforados => "Organofosforados",
        GrupoQuimicoAntiparasitario.Piretroides => "Piretroides",
        GrupoQuimicoAntiparasitario.Salicilanilidas => "Salicilanilidas",
        GrupoQuimicoAntiparasitario.Formamidinas => "Formamidinas",
        GrupoQuimicoAntiparasitario.Fenilpirazois => "Fenilpirazóis",
        GrupoQuimicoAntiparasitario.Benzoilfenilureias => "Benzoilfenilureias",
        _ => "Outro"
    };

    /// <summary>
    /// Retorna todas as opções de <see cref="GrupoQuimicoAntiparasitario"/> com seus rótulos de exibição.
    /// </summary>
    /// <returns>Lista ordenada de <see cref="GrupoQuimicoOpcaoDto"/>.</returns>
    public static IReadOnlyList<GrupoQuimicoOpcaoDto> ObterOpcoesGruposQuimicos() => OpcoesGrupos;

    /// <summary>
    /// Retorna o catálogo padrão determinístico de princípios ativos antiparasitários de referência.
    /// </summary>
    /// <returns>Lista somente leitura de <see cref="PrincipioAtivoCatalogoDto"/>.</returns>
    public static IReadOnlyList<PrincipioAtivoCatalogoDto> ObterCatalogoPadrao() => Catalogo;

    /// <summary>
    /// Normaliza um nome de princípio ativo removendo diacríticos (acentos), espaços excedentes e convertendo para maiúsculas.
    /// </summary>
    /// <param name="texto">Texto original informado.</param>
    /// <returns>Texto normalizado para busca e indexação.</returns>
    public static string NormalizarNome(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return string.Empty;
        }

        var decomposto = texto.Trim().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposto.Length);

        foreach (var ch in decomposto)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(char.ToUpperInvariant(ch));
            }
        }

        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    /// <summary>
    /// Infere o <see cref="GrupoQuimicoAntiparasitario"/> correspondente ao texto de <paramref name="principioAtivo"/>
    /// comparando contra o catálogo informado (ou o catálogo padrão offline).
    /// </summary>
    /// <param name="principioAtivo">Nome do princípio ativo digitado (ex.: <c>"Ivermectina"</c>, <c>"Amitraz 12,5%"</c>).</param>
    /// <param name="catalogo">Catálogo opcional carregado da API; quando omitido, usa <see cref="ObterCatalogoPadrao"/>.</param>
    /// <returns>Grupo químico correspondente ou <see langword="null"/> quando não identificado.</returns>
    public static GrupoQuimicoAntiparasitario? InferirGrupoQuimico(
        string? principioAtivo,
        IEnumerable<PrincipioAtivoCatalogoDto>? catalogo = null)
    {
        var normalizado = NormalizarNome(principioAtivo);
        if (string.IsNullOrEmpty(normalizado))
        {
            return null;
        }

        var itens = (catalogo ?? Catalogo).ToList();

        // 1. Correspondência exata pelo nome normalizado.
        foreach (var item in itens)
        {
            if (NormalizarNome(item.Nome) == normalizado)
            {
                return item.GrupoQuimico;
            }
        }

        // 2. Correspondência por nome catalogado contido no texto (ex.: "Ivermectina 1%", "Amitraz 12,5%").
        // Ordena do maior nome para o menor para evitar falso positivo por prefixo curto (ex.: "Alfacipermetrina" antes de "Cipermetrina").
        var melhorCorrespondencia = itens
            .Select(item => (Item: item, NomeNorm: NormalizarNome(item.Nome)))
            .Where(x => x.NomeNorm.Length >= 4 && normalizado.Contains(x.NomeNorm, StringComparison.Ordinal))
            .OrderByDescending(x => x.NomeNorm.Length)
            .FirstOrDefault();

        return melhorCorrespondencia.Item?.GrupoQuimico;
    }

    /// <summary>
    /// Filtra o catálogo padrão offline por termo de busca e/ou grupo químico.
    /// </summary>
    /// <param name="termo">Termo opcional para busca parcial no nome ou descrição.</param>
    /// <param name="grupoQuimico">Filtro opcional por grupo químico.</param>
    /// <returns>Lista filtrada e ordenada por nome.</returns>
    public static IReadOnlyList<PrincipioAtivoCatalogoDto> FiltrarCatalogoPadrao(
        string? termo = null,
        GrupoQuimicoAntiparasitario? grupoQuimico = null)
    {
        var termoNorm = NormalizarNome(termo);
        IEnumerable<PrincipioAtivoCatalogoDto> query = Catalogo;

        if (grupoQuimico.HasValue)
        {
            query = query.Where(x => x.GrupoQuimico == grupoQuimico.Value);
        }

        if (!string.IsNullOrEmpty(termoNorm))
        {
            query = query.Where(x =>
                NormalizarNome(x.Nome).Contains(termoNorm, StringComparison.Ordinal)
                || NormalizarNome(x.GrupoQuimicoRotulo).Contains(termoNorm, StringComparison.Ordinal)
                || NormalizarNome(x.Descricao).Contains(termoNorm, StringComparison.Ordinal));
        }

        return query.OrderBy(x => x.Nome, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static PrincipioAtivoCatalogoDto CriarItem(
        string id,
        string nome,
        GrupoQuimicoAntiparasitario grupo,
        TipoAplicacaoSanitaria? tipoPrincipal,
        string descricao) =>
        new(
            Id: Guid.Parse(id),
            Nome: nome,
            GrupoQuimico: grupo,
            GrupoQuimicoRotulo: ObterRotuloGrupo(grupo),
            TipoPrincipal: tipoPrincipal,
            Descricao: descricao);
}
