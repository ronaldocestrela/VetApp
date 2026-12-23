using VetApp.Shared.Contracts.Vacinacao;

namespace VetApp.Modules.Vacinacao.Services;

/// <summary>
/// Implementação do motor de sugestão de rodízio de antiparasitários para prevenção de resistência parasitária.
/// </summary>
public sealed class SugestorRodizioAntiparasitario : ISugestorRodizioAntiparasitario
{
    private static readonly GrupoQuimicoAntiparasitario[] GruposRotacaoPadrao =
    [
        GrupoQuimicoAntiparasitario.Avermectinas,
        GrupoQuimicoAntiparasitario.Benzimidazois,
        GrupoQuimicoAntiparasitario.Imidazotiazois,
        GrupoQuimicoAntiparasitario.Organofosforados,
        GrupoQuimicoAntiparasitario.Piretroides,
        GrupoQuimicoAntiparasitario.Salicilanilidas
    ];

    /// <inheritdoc />
    public RodizioAntiparasitarioDto Analisar(
        Guid animalId,
        IReadOnlyList<HistoricoAntiparasitarioItemDto> historico,
        int limiteAnalise = 5)
    {
        var limite = limiteAnalise <= 0 ? 5 : limiteAnalise;

        var ultimas = historico
            .OrderByDescending(h => h.DataAplicacao)
            .Take(limite)
            .ToList();

        if (ultimas.Count == 0)
        {
            return new RodizioAntiparasitarioDto(
                AnimalId: animalId,
                AlertaResistencia: false,
                GrupoQuimicoRepetido: null,
                AplicacoesConsecutivasMesmoGrupo: 0,
                MensagemAlerta: "Nenhuma aplicação antiparasitária com grupo químico registrada até o momento.",
                GruposSugeridos: GruposRotacaoPadrao,
                UltimasAplicacoes: []);
        }

        var grupoMaisRecente = ultimas[0].GrupoQuimico;
        var consecutivas = 0;

        foreach (var item in ultimas)
        {
            if (item.GrupoQuimico == grupoMaisRecente)
            {
                consecutivas++;
            }
            else
            {
                break;
            }
        }

        // Prioriza grupos químicos que não foram usados na janela recente; em seguida, os usados há mais tempo.
        var gruposSugeridos = GruposRotacaoPadrao
            .Where(g => g != grupoMaisRecente)
            .OrderBy(g =>
            {
                var indice = ultimas.FindIndex(u => u.GrupoQuimico == g);
                return indice < 0 ? int.MinValue : -indice;
            })
            .ToList();

        var alertaResistencia = consecutivas >= 2;
        var mensagem = alertaResistencia
            ? $"Atenção: o grupo químico {ObterRotuloGrupo(grupoMaisRecente)} foi utilizado {consecutivas} vezes consecutivas. Recomenda-se alternar para outro grupo químico para reduzir o risco de resistência parasitária."
            : $"Rodízio em conformidade. Último grupo utilizado: {ObterRotuloGrupo(grupoMaisRecente)}. Para a próxima aplicação, considere alternar o grupo químico.";

        return new RodizioAntiparasitarioDto(
            AnimalId: animalId,
            AlertaResistencia: alertaResistencia,
            GrupoQuimicoRepetido: alertaResistencia ? grupoMaisRecente : null,
            AplicacoesConsecutivasMesmoGrupo: consecutivas,
            MensagemAlerta: mensagem,
            GruposSugeridos: gruposSugeridos,
            UltimasAplicacoes: ultimas);
    }

    private static string ObterRotuloGrupo(GrupoQuimicoAntiparasitario grupo) => grupo switch
    {
        GrupoQuimicoAntiparasitario.Avermectinas => "Avermectinas",
        GrupoQuimicoAntiparasitario.Benzimidazois => "Benzimidazóis",
        GrupoQuimicoAntiparasitario.Imidazotiazois => "Imidazotiazóis",
        GrupoQuimicoAntiparasitario.Organofosforados => "Organofosforados",
        GrupoQuimicoAntiparasitario.Piretroides => "Piretroides",
        GrupoQuimicoAntiparasitario.Salicilanilidas => "Salicilanilidas",
        _ => "Outro"
    };
}
