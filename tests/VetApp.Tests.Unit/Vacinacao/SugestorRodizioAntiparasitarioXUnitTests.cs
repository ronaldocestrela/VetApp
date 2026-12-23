using VetApp.Modules.Vacinacao.Services;
using VetApp.Shared.Contracts.Vacinacao;
using Xunit;

namespace VetApp.Tests.Unit.Vacinacao;

/// <summary>
/// Testes unitários em xUnit para <see cref="SugestorRodizioAntiparasitario"/>.
/// </summary>
public sealed class SugestorRodizioAntiparasitarioXUnitTests
{
    private readonly SugestorRodizioAntiparasitario _sugestor = new();

    /// <summary>
    /// Garante que o uso consecutivo repetido do mesmo grupo químico dispara alerta de resistência
    /// e exclui o grupo repetido das sugestões de rotação.
    /// </summary>
    [Fact]
    public void Analisar_ComUsoConsecutivoDoMesmoGrupoQuimico_DeveDispararAlertaESugerirAlternativas()
    {
        var animalId = Guid.NewGuid();
        var historico = new List<HistoricoAntiparasitarioItemDto>
        {
            new("VacinaVermifugo", Guid.NewGuid(), "Ivermectina 1%", "Ivermectina", GrupoQuimicoAntiparasitario.Avermectinas, new DateOnly(2026, 12, 10)),
            new("VacinaVermifugo", Guid.NewGuid(), "Doramectina 1%", "Doramectina", GrupoQuimicoAntiparasitario.Avermectinas, new DateOnly(2026, 9, 10)),
            new("VacinaVermifugo", Guid.NewGuid(), "Albendazol 10%", "Albendazol", GrupoQuimicoAntiparasitario.Benzimidazois, new DateOnly(2026, 6, 10))
        };

        var resultado = _sugestor.Analisar(animalId, historico);

        Assert.True(resultado.AlertaResistencia);
        Assert.Equal(GrupoQuimicoAntiparasitario.Avermectinas, resultado.GrupoQuimicoRepetido);
        Assert.Equal(2, resultado.AplicacoesConsecutivasMesmoGrupo);
        Assert.DoesNotContain(GrupoQuimicoAntiparasitario.Avermectinas, resultado.GruposSugeridos);
        Assert.NotEmpty(resultado.GruposSugeridos);
        // Grupos nunca usados na janela recente devem ter prioridade sobre Benzimidazóis (já usado em junho).
        Assert.NotEqual(GrupoQuimicoAntiparasitario.Benzimidazois, resultado.GruposSugeridos[0]);
    }

    /// <summary>
    /// Garante que a alternância correta de grupos químicos não dispara alerta de resistência.
    /// </summary>
    [Fact]
    public void Analisar_ComAlternanciaDeGruposQuimicos_NaoDeveDispararAlerta()
    {
        var animalId = Guid.NewGuid();
        var historico = new List<HistoricoAntiparasitarioItemDto>
        {
            new("VacinaVermifugo", Guid.NewGuid(), "Levamisol", "Levamisol", GrupoQuimicoAntiparasitario.Imidazotiazois, new DateOnly(2026, 12, 1)),
            new("VacinaVermifugo", Guid.NewGuid(), "Ivermectina 1%", "Ivermectina", GrupoQuimicoAntiparasitario.Avermectinas, new DateOnly(2026, 9, 1))
        };

        var resultado = _sugestor.Analisar(animalId, historico);

        Assert.False(resultado.AlertaResistencia);
        Assert.Null(resultado.GrupoQuimicoRepetido);
        Assert.Equal(1, resultado.AplicacoesConsecutivasMesmoGrupo);
        Assert.DoesNotContain(GrupoQuimicoAntiparasitario.Imidazotiazois, resultado.GruposSugeridos);
    }

    /// <summary>
    /// Garante que os novos grupos de carrapaticidas (Formamidinas, Fenilpirazóis e Benzoilfenilureias)
    /// disparam alerta quando repetidos consecutivamente e aparecem como sugestões alternativas.
    /// </summary>
    [Fact]
    public void Analisar_ComUsoConsecutivoDeFormamidinas_DeveDispararAlertaESugerirNovosGrupos()
    {
        var animalId = Guid.NewGuid();
        var historico = new List<HistoricoAntiparasitarioItemDto>
        {
            new("VacinaVermifugo", Guid.NewGuid(), "Triatox", "Amitraz", GrupoQuimicoAntiparasitario.Formamidinas, new DateOnly(2026, 12, 15)),
            new("VacinaVermifugo", Guid.NewGuid(), "Amitraz 12,5%", "Amitraz", GrupoQuimicoAntiparasitario.Formamidinas, new DateOnly(2026, 11, 15))
        };

        var resultado = _sugestor.Analisar(animalId, historico);

        Assert.True(resultado.AlertaResistencia);
        Assert.Equal(GrupoQuimicoAntiparasitario.Formamidinas, resultado.GrupoQuimicoRepetido);
        Assert.Contains("Formamidinas", resultado.MensagemAlerta);
        Assert.DoesNotContain(GrupoQuimicoAntiparasitario.Formamidinas, resultado.GruposSugeridos);
        Assert.Contains(GrupoQuimicoAntiparasitario.Fenilpirazois, resultado.GruposSugeridos);
        Assert.Contains(GrupoQuimicoAntiparasitario.Benzoilfenilureias, resultado.GruposSugeridos);
    }

    /// <summary>
    /// Garante comportamento seguro quando não há histórico antiparasitário registrado.
    /// </summary>
    [Fact]
    public void Analisar_SemHistorico_DeveRetornarSemAlertaEComGruposPadrao()
    {
        var animalId = Guid.NewGuid();
        var resultado = _sugestor.Analisar(animalId, []);

        Assert.False(resultado.AlertaResistencia);
        Assert.Equal(0, resultado.AplicacoesConsecutivasMesmoGrupo);
        Assert.Empty(resultado.UltimasAplicacoes);
        Assert.Equal(9, resultado.GruposSugeridos.Count);
    }
}
